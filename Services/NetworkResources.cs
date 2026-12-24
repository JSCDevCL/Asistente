using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AsistenteWindows.Services;

/// <summary>Impresoras compartidas y unidades de red que se ponen en cada equipo. Sin contraseñas.</summary>
public sealed class ResourceProfile
{
    public List<string> Printers { get; set; } = [];
    public string DefaultPrinter { get; set; } = "";
    public List<MappedDrive> Drives { get; set; } = [];
}

/// <summary>Con <c>AskCredentials</c>, al iniciar sesión se piden usuario y contraseña, que no se guardan.</summary>
public sealed record MappedDrive(char Letter, string Path, bool AskCredentials = false);

/// <summary>
/// Impresoras para todos los usuarios (conexiones del equipo) y unidades de red con un guion en la carpeta
/// «Inicio» común, que las conecta a cada usuario al entrar. Se puede deshacer.
/// </summary>
public static partial class NetworkResources
{
    public static string StartupFolder { get; set; } =
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

    private static string Script => Path.Combine(StartupFolder, "jscdev-unidades.cmd");
    private static string ProfileFile => Path.Combine(ActivityLog.Folder, "recursos.json");
    private static string AddedFile => Path.Combine(ActivityLog.MachineFolder, "impresoras-agregadas.json");

    // Sin caracteres que un archivo .cmd interprete como órdenes.
    [GeneratedRegex("""^\\\\[\p{L}\p{N}._-]+\\[^\\"&|<>^%!*?:/\r\n][^"&|<>^%!*?:/\r\n]*$""")]
    private static partial Regex SharePath();

    public static bool IsSharePath(string path) => SharePath().IsMatch(path);

    /// <summary>Una impresora por línea, como \\servidor\impresora.</summary>
    public static List<string> ParsePrinters(string text, out List<string> invalid)
    {
        invalid = [];
        var printers = new List<string>();
        foreach (var line in Lines(text))
        {
            if (!IsSharePath(line))
            {
                invalid.Add(line);
            }
            else if (!printers.Contains(line, StringComparer.OrdinalIgnoreCase))
            {
                printers.Add(line);
            }
        }
        return printers;
    }

    /// <summary>
    /// Una unidad por línea, como «Z: \\servidor\carpeta»; con un «*» al final pide usuario y contraseña.
    /// Si se repite una letra, vale la última.
    /// </summary>
    public static List<MappedDrive> ParseDrives(string text, out List<string> invalid)
    {
        invalid = [];
        var drives = new SortedDictionary<char, MappedDrive>();
        foreach (var line in Lines(text))
        {
            var letter = char.ToUpperInvariant(line[0]);
            var path = line.Length > 2 ? line[2..].Trim() : "";
            var ask = path.EndsWith('*');
            path = path.TrimEnd('*').TrimEnd();
            if (letter is >= 'D' and <= 'Z' && line.Length > 2 && line[1] == ':' && IsSharePath(path))
            {
                drives[letter] = new MappedDrive(letter, path.TrimEnd('\\'), ask);
            }
            else
            {
                invalid.Add(line);
            }
        }
        return [.. drives.Values];
    }

    private static string[] Lines(string text)
        => text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static ResourceProfile Load()
    {
        try
        {
            return File.Exists(ProfileFile)
                ? JsonSerializer.Deserialize<ResourceProfile>(File.ReadAllText(ProfileFile)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public static void Save(ResourceProfile profile)
    {
        Directory.CreateDirectory(ActivityLog.Folder);
        File.WriteAllText(ProfileFile, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Unidades que ya pone el guion de este equipo.</summary>
    public static List<MappedDrive> ScriptDrives()
    {
        if (!File.Exists(Script))
        {
            return [];
        }
        return [.. File.ReadAllLines(Script)
            .Select(l => ScriptLine().Match(l))
            .Where(m => m.Success)
            .Select(m => new MappedDrive(m.Groups[2].Value[0], m.Groups[3].Value, m.Groups[1].Value != "net use"))];
    }

    [GeneratedRegex(@"^(net use|rem credenciales) ([A-Z]): ""([^""]+)""")]
    private static partial Regex ScriptLine();

    /// <summary>Lo que tiene ahora el usuario: impresoras de red y unidades conectadas.</summary>
    public static async Task<(List<string> Printers, List<MappedDrive> Drives)> CurrentAsync()
    {
        var data = await Shell.QueryAsync("""
            @{
              printers = @(Get-CimInstance Win32_Printer | Where-Object { $_.Name -like '\\*' } | ForEach-Object { $_.Name })
              drives = @(Get-ChildItem HKCU:\Network -ErrorAction SilentlyContinue | ForEach-Object { "$($_.PSChildName.ToUpper()): $((Get-ItemProperty $_.PSPath).RemotePath)" })
            }
            """);
        string Join(string name) => string.Join('\n', data.GetProperty(name).EnumerateArray().Select(v => v.GetString()));
        var script = ScriptDrives();
        var drives = ParseDrives(Join("drives"), out _)
            .Select(d => script.FirstOrDefault(s => s.AskCredentials && s.Letter == d.Letter && s.Path == d.Path) ?? d)
            .ToList();
        drives.AddRange(script.Where(s => drives.All(d => d.Letter != s.Letter)));
        return (ParsePrinters(Join("printers"), out _), drives);
    }

    public static void WriteScript(IReadOnlyList<MappedDrive> drives)
    {
        // Se conservan las letras que el guion ya ponía y que no se redefinen.
        var all = ScriptDrives().Where(s => drives.All(d => d.Letter != s.Letter)).Concat(drives)
            // Las que piden contraseña van al final: esperan a que la persona responda.
            .OrderBy(d => d.AskCredentials).ThenBy(d => d.Letter);
        var text = new StringBuilder("@echo off\r\nchcp 65001 >nul\r\n");
        foreach (var drive in all)
        {
            // «<nul» evita que quede una ventana esperando un usuario si la carpeta no admite su cuenta.
            text.Append(drive.AskCredentials
                ? $"rem credenciales {drive.Letter}: \"{drive.Path}\"\r\n{AskLine(drive)}\r\n"
                : $"net use {drive.Letter}: \"{drive.Path}\" /persistent:yes >nul 2>&1 <nul\r\n");
        }
        Directory.CreateDirectory(StartupFolder);
        File.WriteAllText(Script, text.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// Conecta con la cuenta de Windows y, si no basta, pide otra en una ventana propia
    /// (Get-Credential puede responder «Acceso denegado»). La contraseña solo
    /// pasa por memoria: la unidad no se recuerda y no se escribe en ningún archivo.
    /// </summary>
    private static string AskLine(MappedDrive drive)
    {
        // PowerShell también trata como comilla simple las tipográficas.
        var path = SingleQuotes().Replace(drive.Path, "$0$0");
        // Sin comillas dobles: todo va dentro de -Command "…". Los tres códigos son «no se encuentra la ruta».
        var script = """
            $l='LETRA';$p='RUTA';
            if(Test-Path ($l+'\')){exit};
            $n=New-Object -ComObject WScript.Network;
            $r=(Get-ItemProperty ('HKCU:\Network\'+$l[0]) -ErrorAction SilentlyContinue).RemotePath;
            if($r){if($r -ne $p){exit};try{$n.RemoveNetworkDrive($l,$true,$true)}catch{}};
            try{$n.MapNetworkDrive($l,$p,$false);exit}catch{if(@(-2147024843,-2147024829,-2147023693) -contains $_.Exception.GetBaseException().HResult){exit}};
            Add-Type -AssemblyName System.Windows.Forms;
            [Windows.Forms.Application]::EnableVisualStyles();
            $f=New-Object Windows.Forms.Form -Property @{Text='JSCDev - Unidad '+$l;ClientSize='430,210';StartPosition='CenterScreen';
            FormBorderStyle='FixedDialog';MaximizeBox=$false;MinimizeBox=$false;TopMost=$true};
            function a($t,$y,$s){$c=New-Object ('Windows.Forms.'+$t);$c.SetBounds(15,$y,400,34);$c.Text=$s;$f.Controls.Add($c);$c};
            $i=a Label 12 ('Escribe tu cuenta para conectar '+$p);
            $null=a Label 52 'Usuario (por ejemplo DOMINIO\usuario)';
            $u=a TextBox 86 '';
            $null=a Label 118 'Contraseña';
            $k=a TextBox 146 '';$k.UseSystemPasswordChar=$true;
            $o=a Button 176 'Conectar';$o.SetBounds(225,176,90,27);$o.DialogResult='OK';$f.AcceptButton=$o;
            $x=a Button 176 'Cancelar';$x.SetBounds(325,176,90,27);$x.DialogResult='Cancel';$f.CancelButton=$x;
            foreach($v in 1..3){
            $f.ActiveControl=$u;
            if($f.ShowDialog() -ne 'OK'){exit};
            try{$n.MapNetworkDrive($l,$p,$false,$u.Text,$k.Text);exit}
            catch{$i.Text='No se pudo conectar '+$p+'. Revisa la cuenta.';$k.Text=''}}
            """;
        script = string.Concat(script.Split('\n').Select(l => l.Trim()))
            .Replace("LETRA", drive.Letter + ":").Replace("RUTA", path);
        return $"powershell -NoProfile -WindowStyle Hidden -Command \"{script}\"";
    }

    [GeneratedRegex("['\u2018\u2019\u201A\u201B]")]
    private static partial Regex SingleQuotes();

    private static List<string> Added()
        => File.Exists(AddedFile) ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(AddedFile)) ?? [] : [];

    private static Task<(int Code, string Output)> PrintUi(string arguments)
        => Shell.PowerShellAsync($"$p = Start-Process rundll32.exe -ArgumentList {Shell.PsQuote("printui.dll,PrintUIEntry " + arguments)} -Wait -PassThru; exit $p.ExitCode");

    /// <summary>Devuelve los problemas encontrados; vacío si todo salió bien.</summary>
    public static async Task<List<string>> ApplyAsync(ResourceProfile profile)
    {
        var errors = new List<string>();
        var added = Added();
        foreach (var printer in profile.Printers)
        {
            // Primero para quien usa la app: así se sabe si el servidor responde y se instala el controlador.
            var (code, output) = await Shell.PowerShellAsync($"$ErrorActionPreference='Stop'; Add-Printer -ConnectionName {Shell.PsQuote(printer)}");
            if (code != 0)
            {
                errors.Add($"{printer}: {output.Trim().Split('\n')[0].Trim()}");
                continue;
            }
            await PrintUi($"/ga /q /n\"{printer}\"");
            if (!added.Contains(printer, StringComparer.OrdinalIgnoreCase))
            {
                added.Add(printer);
                Directory.CreateDirectory(ActivityLog.MachineFolder);
                File.WriteAllText(AddedFile, JsonSerializer.Serialize(added));
            }
        }
        if (profile.DefaultPrinter.Length > 0)
        {
            var (code, _) = await PrintUi($"/y /q /n\"{profile.DefaultPrinter}\"");
            if (code != 0)
            {
                errors.Add("No se pudo dejar como predeterminada " + profile.DefaultPrinter);
            }
        }
        if (profile.Drives.Count > 0)
        {
            WriteScript(profile.Drives);
        }
        ActivityLog.Write($"Recursos de red: {profile.Printers.Count} impresoras, {profile.Drives.Count} unidades, {errors.Count} errores");
        return errors;
    }

    public static bool CanRestore => File.Exists(Script) || File.Exists(AddedFile);

    /// <summary>Quita las impresoras que puso la app y el guion de unidades. Las ya conectadas siguen hasta quitarlas.</summary>
    public static async Task RestoreAsync()
    {
        foreach (var printer in Added().Where(IsSharePath))
        {
            await PrintUi($"/gd /q /n\"{printer}\"");
            await Shell.PowerShellAsync($"Remove-Printer -Name {Shell.PsQuote(printer)} -ErrorAction SilentlyContinue");
        }
        File.Delete(AddedFile);
        File.Delete(Script);
        ActivityLog.Write("Recursos de red quitados");
    }
}
