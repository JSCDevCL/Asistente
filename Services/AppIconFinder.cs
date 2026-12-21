using Microsoft.Management.Deployment;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Win32;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace AsistenteWindows.Services;

/// <summary>Busca en el propio PC el icono de un programa instalado.</summary>
public static class AppIconFinder
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private sealed record Entry(string Key, string Name, string? DisplayIcon, string? InstallLocation);

    private static List<Entry> ReadUninstallEntries()
    {
        var entries = new List<Entry>();
        foreach (var (hive, view) in new[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64),
            (RegistryHive.LocalMachine, RegistryView.Registry32),
            (RegistryHive.CurrentUser, RegistryView.Registry64),
        })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var uninstall = root.OpenSubKey(UninstallKey);
            foreach (var key in uninstall?.GetSubKeyNames() ?? [])
            {
                using var app = uninstall!.OpenSubKey(key);
                if (app?.GetValue("DisplayName") is string name)
                {
                    entries.Add(new Entry(key, name,
                        app.GetValue("DisplayIcon") as string,
                        app.GetValue("InstallLocation") as string));
                }
            }
        }
        return entries;
    }

    /// <summary>
    /// Devuelve una función que localiza el icono de cada paquete: la ruta de un archivo
    /// (.exe, .ico o imagen) o null si no se encuentra ninguno.
    /// </summary>
    internal static Func<CatalogPackage, string?> CreateLocator()
    {
        var entries = ReadUninstallEntries();
        var store = new Windows.Management.Deployment.PackageManager();

        return package =>
        {
            try
            {
                return FindStoreLogo(store, package)
                    ?? FindDesktopIcon(entries, package)
                    ?? FindStartMenuShortcut(package.Name);
            }
            catch (Exception)
            {
                // Sin icono no se pierde nada: se muestran las iniciales.
                return null;
            }
        };
    }

    // Apps de la Microsoft Store (MSIX): Windows ya conoce su logotipo.
    private static string? FindStoreLogo(
        Windows.Management.Deployment.PackageManager store, CatalogPackage package)
    {
        var families = package.InstalledVersion.PackageFamilyNames;
        for (var i = 0; i < families.Count; i++)
        {
            var logo = store.FindPackagesForUser("", families[i]).FirstOrDefault()?.Logo;
            if (logo is { IsFile: true } && File.Exists(logo.LocalPath))
            {
                return logo.LocalPath;
            }
        }
        return null;
    }

    // Programas de escritorio: el icono que aparece en "Aplicaciones instaladas".
    private static string? FindDesktopIcon(List<Entry> entries, CatalogPackage package)
    {
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var productCodes = package.InstalledVersion.ProductCodes;
        for (var i = 0; i < productCodes.Count; i++)
        {
            codes.Add(productCodes[i]);
        }

        // Primero por el identificador exacto; si no, por el nombre.
        var matches = entries.Where(e => codes.Contains(e.Key))
            .Concat(entries.Where(e => e.Name.StartsWith(package.Name, StringComparison.OrdinalIgnoreCase)));

        foreach (var entry in matches)
        {
            // DisplayIcon suele venir como "C:\ruta\app.exe,0".
            var icon = entry.DisplayIcon?.Split(',')[0].Trim().Trim('"');
            if (!string.IsNullOrEmpty(icon) && File.Exists(icon))
            {
                return Environment.ExpandEnvironmentVariables(icon);
            }

            var folder = entry.InstallLocation?.Trim().Trim('"');
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                // El ejecutable cuyo nombre se parece al del programa, sin desinstaladores.
                var compactName = package.Name.Replace(" ", "");
                var exe = Directory.EnumerateFiles(folder, "*.exe")
                    .FirstOrDefault(f => compactName.Contains(
                        Path.GetFileNameWithoutExtension(f).Replace(" ", ""),
                        StringComparison.OrdinalIgnoreCase));
                if (exe is not null)
                {
                    return exe;
                }
            }
        }
        return null;
    }

    // Último recurso (instaladores MSI sin icono registrado): el acceso directo del menú Inicio.
    private static string? FindStartMenuShortcut(string name)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var shortcut = new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs }
            .SelectMany(folder => Directory.EnumerateFiles(Environment.GetFolderPath(folder), "*.lnk", options))
            .FirstOrDefault(link => Path.GetFileNameWithoutExtension(link)
                .Equals(name, StringComparison.OrdinalIgnoreCase));
        return shortcut is null ? null : ShortcutTarget(shortcut);
    }

    /// <summary>Programa al que apunta un acceso directo. Windows no deja abrir un .lnk como archivo.</summary>
    internal static string? ShortcutTarget(string shortcut)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        string target = shell.CreateShortcut(shortcut).TargetPath;
        return File.Exists(target) ? target : null;
    }

    // Windows rechaza muchas miniaturas pedidas a la vez: se piden de una en una.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Convierte la ruta en una imagen. Debe llamarse desde el hilo de la interfaz.</summary>
    public static async Task<ImageSource?> LoadAsync(string path)
    {
        await Gate.WaitAsync();
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return await ReadAsync(path);
                }
                catch (Exception ex) when (ex.HResult == unchecked((int)0x8000000A) && attempt < 10)
                {
                    // E_PENDING: la miniatura aún se está generando.
                    await Task.Delay(150);
                }
            }
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static async Task<ImageSource> ReadAsync(string path)
    {
        var file = await StorageFile.GetFileFromPathAsync(path);
        var isImage = file.FileType.ToLowerInvariant() is ".png" or ".jpg";
        using var stream = isImage
            ? await file.OpenReadAsync()
            : (Windows.Storage.Streams.IRandomAccessStream)await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 64);

        var image = new BitmapImage { DecodePixelWidth = 64 };
        await image.SetSourceAsync(stream);
        return image;
    }
}
