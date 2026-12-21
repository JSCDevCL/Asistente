using System.Diagnostics;

namespace AsistenteWindows.Services;

public sealed record Browser(string Name, string ProcessName, string[] Folders);

/// <summary>Caché de los navegadores. Nunca toca contraseñas, cookies, historial ni favoritos.</summary>
public static class BrowserCache
{
    private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    private static readonly (string Name, string Process, string UserData)[] Chromium =
    [
        ("Google Chrome", "chrome", @"Google\Chrome\User Data"),
        ("Microsoft Edge", "msedge", @"Microsoft\Edge\User Data"),
        ("Brave", "brave", @"BraveSoftware\Brave-Browser\User Data"),
        ("Vivaldi", "vivaldi", @"Vivaldi\User Data"),
    ];

    private static readonly string[] CacheNames = ["Cache", "Code Cache", "GPUCache"];

    /// <summary>Los navegadores instalados que tienen caché que limpiar.</summary>
    public static IReadOnlyList<Browser> Installed()
    {
        var found = new List<Browser>();
        foreach (var (name, process, userData) in Chromium)
        {
            var root = Path.Combine(Local, userData);
            if (!Directory.Exists(root))
            {
                continue;
            }

            var folders = new List<string>();
            foreach (var profile in Directory.EnumerateDirectories(root))
            {
                var profileName = Path.GetFileName(profile);
                if (profileName != "Default" && !profileName.StartsWith("Profile ", StringComparison.Ordinal))
                {
                    continue;
                }
                folders.AddRange(CacheNames.Select(c => Path.Combine(profile, c)).Where(Directory.Exists));
            }
            if (folders.Count > 0)
            {
                found.Add(new Browser(name, process, [.. folders]));
            }
        }

        var firefox = Path.Combine(Local, @"Mozilla\Firefox\Profiles");
        if (Directory.Exists(firefox))
        {
            var folders = Directory.EnumerateDirectories(firefox).Select(p => Path.Combine(p, "cache2")).Where(Directory.Exists).ToArray();
            if (folders.Length > 0)
            {
                found.Add(new Browser("Mozilla Firefox", "firefox", folders));
            }
        }
        return found;
    }

    public static bool IsRunning(Browser browser) => Process.GetProcessesByName(browser.ProcessName).Length > 0;

    private static IEnumerable<FileInfo> Files(Browser browser)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        return browser.Folders.SelectMany(f => new DirectoryInfo(f).EnumerateFiles("*", options));
    }

    public static long Size(Browser browser) => Files(browser).Sum(f => f.Length);

    /// <summary>Borra la caché. Lo que el navegador tenga en uso se deja. Devuelve los bytes liberados.</summary>
    public static long Clear(Browser browser)
    {
        long freed = 0;
        foreach (var file in Files(browser).ToList())
        {
            try
            {
                var length = file.Length;
                file.Delete();
                freed += length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // En uso: se deja.
            }
        }
        ActivityLog.Write($"Caché de {browser.Name} borrada");
        return freed;
    }
}
