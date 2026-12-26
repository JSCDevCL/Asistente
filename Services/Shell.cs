using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AsistenteWindows.Services;

/// <summary>Registro de lo que hace la herramienta, útil para adjuntar a un ticket.</summary>
public static class ActivityLog
{
    private static readonly string LocalFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JSCDevAsistente");

    /// <summary>Carpeta «datos» junto al ejecutable: si existe, la app es portátil y guarda todo ahí.</summary>
    public static string PortableFolder { get; } = Path.Combine(AppContext.BaseDirectory, "datos");

    public static bool IsPortable { get; } = Directory.Exists(PortableFolder);

    public static string Folder { get; } = IsPortable ? PortableFolder : LocalFolder;

    /// <summary>
    /// Lo que pertenece a un solo equipo (registro, ajustes originales). En modo portátil cada PC tiene
    /// su subcarpeta, para no mezclar los datos de varios.
    /// </summary>
    public static string MachineFolder { get; } = IsPortable ? Path.Combine(PortableFolder, "equipos", MachineId) : LocalFolder;

    /// <summary>Identificador de esta instalación de Windows: no cambia al renombrar el equipo.</summary>
    public static string MachineId
    {
        get
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            return key?.GetValue("MachineGuid") as string ?? Environment.MachineName;
        }
    }

    public static string FilePath => Path.Combine(MachineFolder, "actividad.log");

    /// <summary>Crea la carpeta «datos» y copia lo que ya había. Vale desde el próximo inicio.</summary>
    public static void EnablePortable()
    {
        var machine = Path.Combine(PortableFolder, "equipos", MachineId);
        Directory.CreateDirectory(machine);
        if (!Directory.Exists(LocalFolder))
        {
            return;
        }
        foreach (var file in Directory.GetFiles(LocalFolder))
        {
            var name = Path.GetFileName(file);
            var own = name is "actividad.log" or "ignoradas.json" or "ajustes-originales.json";
            var target = Path.Combine(own ? machine : PortableFolder, name);
            if (!File.Exists(target))
            {
                File.Copy(file, target);
            }
        }
    }

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(MachineFolder);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // El registro nunca debe impedir la acción.
        }
    }
}

/// <summary>Ejecución de comandos y herramientas de Windows.</summary>
public static class Shell
{
    private static readonly string System32 = Environment.SystemDirectory;

    private static string PowerShellPath => Path.Combine(System32, @"WindowsPowerShell\v1.0\powershell.exe");

    public static async Task<(int Code, string Output)> RunAsync(string file, params string[] arguments)
    {
        var info = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        if (file == PowerShellPath)
        {
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
        }
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output + PlainError(await error));
    }

    /// <summary>
    /// PowerShell entrega sus errores como XML («#&lt; CLIXML») cuando se redirigen. Deja solo el texto,
    /// para que el mensaje que ve el usuario sea el error de verdad.
    /// </summary>
    public static string PlainError(string error)
    {
        var start = error.IndexOf("#< CLIXML", StringComparison.Ordinal);
        if (start < 0)
        {
            return error;
        }

        var text = string.Concat(Regex.Matches(error[start..], "<S S=\"Error\">(.*?)</S>", RegexOptions.Singleline)
            .Select(m => m.Groups[1].Value));
        text = Regex.Replace(text, "_x([0-9A-Fa-f]{4})_", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        return error[..start] + WebUtility.HtmlDecode(text);
    }

    /// <summary>
    /// Como PowerShellAsync, pero entrega una línea por la entrada estándar. Sirve para datos secretos,
    /// que así no aparecen en la línea de comandos ni en ningún archivo.
    /// </summary>
    public static async Task<string> PowerShellWithInputAsync(string script, string input)
    {
        var full = "$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.Encoding]::UTF8; " + script;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
        var info = new ProcessStartInfo(PowerShellPath, $"-NoProfile -NonInteractive -EncodedCommand {encoded}")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        await process.StandardInput.WriteLineAsync(input);
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        return await output;
    }

    /// <summary>Ejecuta un script de PowerShell y devuelve su código de salida y su texto.</summary>
    public static Task<(int Code, string Output)> PowerShellAsync(string script)
    {
        var full = "$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.Encoding]::UTF8; " + script;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
        return RunAsync(PowerShellPath, "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded);
    }

    /// <summary>Texto entre comillas simples de PowerShell, para pasar nombres de forma segura.</summary>
    public static string PsQuote(string text) => "'" + text.Replace("'", "''") + "'";

    /// <summary>Ejecuta un script de solo consulta y devuelve su resultado como JSON.</summary>
    public static async Task<JsonElement> QueryAsync(string script)
    {
        var full = "$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.Encoding]::UTF8; "
                 + "& {" + script + "\n} | ConvertTo-Json -Depth 5 -Compress";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
        var info = new ProcessStartInfo(PowerShellPath, $"-NoProfile -NonInteractive -EncodedCommand {encoded}")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var process = Process.Start(info)!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        using var document = JsonDocument.Parse(output);
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Abre una consola con permisos de administrador que muestra el avance del comando.
    /// Devuelve false si el usuario rechaza el aviso de Windows.
    /// </summary>
    /// <summary>¿Esta sesión ya tiene permisos de administrador? Entonces los instaladores no vuelven a pedirlos.</summary>
    public static bool IsElevated
    {
        get
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(identity)
                .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Abre otra copia de la app como administrador (Windows pide permiso una vez). False si se cancela.</summary>
    public static bool RestartAsAdmin(string startArgument)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, startArgument)
            {
                UseShellExecute = true,
                Verb = "runas",
            });
            ActivityLog.Write("Reinicio como administrador");
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    public static bool RunAsAdmin(string command)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Path.Combine(System32, "cmd.exe"), "/k " + command)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = System32,
            });
            ActivityLog.Write("Como administrador: " + command);
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    public static void Open(string target, string arguments = "")
        => Process.Start(new ProcessStartInfo(target, arguments) { UseShellExecute = true });
}
