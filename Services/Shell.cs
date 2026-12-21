using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Registro de lo que hace la herramienta, útil para adjuntar a un ticket.</summary>
public static class ActivityLog
{
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JSCDevAsistente");

    public static string FilePath => Path.Combine(Folder, "actividad.log");

    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
        }
        catch (IOException)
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
        }
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output + await error);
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
