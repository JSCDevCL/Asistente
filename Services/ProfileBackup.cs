using System.Diagnostics;
using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Favoritos, firmas de correo, unidades de red e impresoras del usuario, para pasarlos a otro PC.</summary>
public static class ProfileBackup
{
    // Se pueden cambiar para probar sin tocar el perfil real.
    public static string LocalData { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static string RoamingData { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    private static readonly (string Name, string Process, string Path)[] Browsers =
    [
        ("Chrome", "chrome", @"Google\Chrome\User Data\Default\Bookmarks"),
        ("Edge", "msedge", @"Microsoft\Edge\User Data\Default\Bookmarks"),
    ];

    // Outlook en español usa «Firmas».
    private static readonly string[] SignatureFolders = ["Signatures", "Firmas"];

    private const string ResourcesFile = "recursos-de-red.json";

    public static int BackupSignatures(string destination)
    {
        var count = 0;
        foreach (var name in SignatureFolders)
        {
            var source = Path.Combine(RoamingData, "Microsoft", name);
            if (Directory.Exists(source))
            {
                count += CopyTree(source, Path.Combine(destination, "Firmas", name), overwrite: true);
            }
        }
        return count;
    }

    private static int CopyTree(string source, string target, bool overwrite)
    {
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            if (overwrite || !File.Exists(copy))
            {
                File.Copy(file, copy, overwrite);
                count++;
            }
        }
        return count;
    }

    public static async Task<(int Printers, int Drives)> BackupResourcesAsync(string destination)
    {
        var (printers, drives) = await NetworkResources.CurrentAsync();
        Directory.CreateDirectory(destination);
        File.WriteAllText(Path.Combine(destination, ResourcesFile),
            JsonSerializer.Serialize(new ResourceProfile { Printers = printers, Drives = drives }));
        return (printers.Count, drives.Count);
    }

    /// <summary>Carpetas de respaldo que hay en la raíz de los discos.</summary>
    public static List<string> Find(IEnumerable<string> roots)
    {
        var found = new List<string>();
        foreach (var root in roots)
        {
            try
            {
                found.AddRange(Directory.GetDirectories(root, "Respaldo-*"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Un disco ilegible no impide revisar los demás.
            }
        }
        return [.. found.OrderByDescending(Directory.GetCreationTime)];
    }

    public static string RestoreBookmarks(string backup)
    {
        var results = new List<string>();
        foreach (var (name, process, path) in Browsers)
        {
            var source = Path.Combine(backup, "Favoritos", $"Bookmarks-{name}");
            if (!File.Exists(source))
            {
                continue;
            }
            // Con el navegador abierto, al cerrarse volvería a escribir sus favoritos.
            if (LocalData == Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                && Process.GetProcessesByName(process).Length > 0)
            {
                results.Add($"{name}: ciérralo y vuelve a intentar");
                continue;
            }
            var target = Path.Combine(LocalData, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            // La copia de lo que había se hace una vez: repetir la restauración no la pisa.
            if (File.Exists(target) && !File.Exists(target + ".antes-de-restaurar"))
            {
                File.Copy(target, target + ".antes-de-restaurar");
            }
            File.Copy(source, target, overwrite: true);
            results.Add($"{name}: restaurados");
        }
        return results.Count == 0 ? "no hay favoritos en el respaldo" : string.Join(", ", results);
    }

    /// <summary>Solo agrega las firmas que falten.</summary>
    public static string RestoreSignatures(string backup)
    {
        var count = 0;
        foreach (var name in SignatureFolders)
        {
            var source = Path.Combine(backup, "Firmas", name);
            if (Directory.Exists(source))
            {
                count += CopyTree(source, Path.Combine(RoamingData, "Microsoft", name), overwrite: false);
            }
        }
        return $"{count} archivo(s) de firma agregados";
    }

    public static async Task<string> RestoreResourcesAsync(string backup)
    {
        var file = Path.Combine(backup, ResourcesFile);
        if (!File.Exists(file) || JsonSerializer.Deserialize<ResourceProfile>(File.ReadAllText(file)) is not { } saved)
        {
            return "el respaldo no tiene unidades ni impresoras";
        }

        var printers = 0;
        foreach (var printer in saved.Printers.Where(NetworkResources.IsSharePath))
        {
            var (code, _) = await Shell.PowerShellAsync($"$ErrorActionPreference='Stop'; Add-Printer -ConnectionName {Shell.PsQuote(printer)}");
            printers += code == 0 ? 1 : 0;
        }

        // Se anotan como unidades persistentes del usuario: Windows las conecta al volver a iniciar sesión.
        var drives = 0;
        foreach (var drive in saved.Drives.Where(d => d.Letter is >= 'D' and <= 'Z' && NetworkResources.IsSharePath(d.Path)))
        {
            using var existing = Microsoft.Win32.Registry.CurrentUser.OpenSubKey($@"Network\{drive.Letter}");
            if (existing is not null)
            {
                continue;
            }
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey($@"Network\{drive.Letter}");
            key.SetValue("RemotePath", drive.Path);
            key.SetValue("UserName", "");
            key.SetValue("ProviderName", "Microsoft Windows Network");
            key.SetValue("ProviderType", 0x20000, Microsoft.Win32.RegistryValueKind.DWord);
            key.SetValue("ConnectionType", 1, Microsoft.Win32.RegistryValueKind.DWord);
            key.SetValue("DeferFlags", 4, Microsoft.Win32.RegistryValueKind.DWord);
            drives++;
        }
        return $"{printers} de {saved.Printers.Count} impresoras, {drives} unidades nuevas (aparecen al iniciar sesión de nuevo)";
    }
}
