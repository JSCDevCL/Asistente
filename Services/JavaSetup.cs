using System.Text.Json;
using Microsoft.Win32;

namespace AsistenteWindows.Services;

/// <summary>Lo que se aplica en cada equipo. Viaja con la app en modo portátil.</summary>
public sealed class JavaProfile
{
    public bool DisableUpdates { get; set; } = true;
    public List<string> Sites { get; set; } = [];
}

/// <summary>
/// Configura Java 8 de Oracle para todos los usuarios del equipo, con los archivos «deployment»
/// de Windows\Sun\Java y las directivas de Java Update. Guarda lo que había para poder deshacerlo.
/// </summary>
public static class JavaSetup
{
    private const string PolicyKey = @"SOFTWARE\JavaSoft\Java Update\Policy";
    private static readonly string[] PolicyValues = ["EnableJavaUpdate", "EnableAutoUpdateCheck", "NotifyDownload"];

    /// <summary>Carpeta de configuración de Java para todo el equipo.</summary>
    public static string SystemFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sun", "Java", "Deployment");

    private static string ConfigFile => Path.Combine(SystemFolder, "deployment.config");
    private static string SitesFile => Path.Combine(SystemFolder, "exception.sites");
    private static string ProfileFile => Path.Combine(ActivityLog.Folder, "java.json");
    private static string BackupFile => Path.Combine(ActivityLog.MachineFolder, "java-original.json");

    private sealed class Backup
    {
        public Dictionary<string, string?> Files { get; set; } = [];
        public Dictionary<string, int?> Registry { get; set; } = [];
    }

    /// <summary>Versiones de Java 8 instaladas (la única con lista de sitios y actualizador).</summary>
    public static List<string> Installed()
    {
        var found = new List<string>();
        foreach (var (view, bits) in new[] { (RegistryView.Registry64, "64 bits"), (RegistryView.Registry32, "32 bits") })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = root.OpenSubKey(@"SOFTWARE\JavaSoft\Java Runtime Environment");
            found.AddRange((key?.GetSubKeyNames() ?? [])
                .Where(n => n.StartsWith("1.8.", StringComparison.Ordinal))
                .Select(n => $"{n} ({bits})"));
        }
        return found;
    }

    public static bool HasProfile => File.Exists(ProfileFile);

    public static JavaProfile Load()
    {
        try
        {
            return File.Exists(ProfileFile)
                ? JsonSerializer.Deserialize<JavaProfile>(File.ReadAllText(ProfileFile)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public static void Save(JavaProfile profile)
    {
        Directory.CreateDirectory(ActivityLog.Folder);
        File.WriteAllText(ProfileFile, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Carpeta de los perfiles de usuario del equipo.</summary>
    public static string UsersFolder { get; set; } =
        Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!;

    /// <summary>Una dirección por línea, sin repetidas ni líneas vacías. La barra final no la hace distinta.</summary>
    public static List<string> ParseSites(string text)
        => text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .DistinctBy(s => s.TrimEnd('/'), StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>La primera dirección que Java no aceptaría, o null si todas sirven.</summary>
    public static string? InvalidSite(IEnumerable<string> sites)
        => sites.FirstOrDefault(s => !Uri.TryCreate(s, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https" or "file")
            || s.Contains(' '));

    private static string UserSitesFile(string profileFolder)
        => Path.Combine(profileFolder, "AppData", "LocalLow", "Sun", "Java", "Deployment", "security", "exception.sites");

    /// <summary>
    /// Las direcciones que ya tiene este equipo: las de cada usuario y las de la lista común, o la que
    /// indique una configuración central. Así, al unificarlas, nadie pierde las suyas.
    /// </summary>
    public static List<string> CurrentSites()
    {
        var files = new List<string> { SitesFile };
        try
        {
            files.AddRange(Directory.GetDirectories(UsersFolder).Select(UserSitesFile));
            const string key = "deployment.user.security.exception.sites=";
            var properties = PropertiesFile();
            if (File.Exists(properties)
                && File.ReadAllLines(properties).FirstOrDefault(l => l.TrimStart().StartsWith(key, StringComparison.Ordinal)) is { } line)
            {
                files.Add(line.TrimStart()[key.Length..].Trim().Replace(@"\:", ":").Replace(@"\\", @"\"));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Sin acceso o con una configuración en la red, quedan las que sí se pudieron ubicar.
        }

        var text = new System.Text.StringBuilder();
        foreach (var file in files.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (File.Exists(file))
                {
                    text.AppendLine(File.ReadAllText(file));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ActivityLog.Write($"No se pudo leer {file}: {ex.Message}");
            }
        }
        return ParseSites(text.ToString());
    }

    // Deja las demás líneas como estaban y cambia solo las claves indicadas.
    private static void SetProperties(string path, Dictionary<string, string> values)
    {
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : [];
        lines.RemoveAll(l => values.Keys.Any(k => l.TrimStart().StartsWith(k + "=", StringComparison.Ordinal)));
        lines.AddRange(values.Select(v => $"{v.Key}={v.Value}"));
        File.WriteAllLines(path, lines);
    }

    // Si ya hay una configuración central, se respeta: se escribe en el archivo al que apunta.
    private static string PropertiesFile()
    {
        var fallback = Path.Combine(SystemFolder, "deployment.properties");
        var line = File.Exists(ConfigFile)
            ? File.ReadAllLines(ConfigFile).FirstOrDefault(l => l.TrimStart().StartsWith("deployment.system.config=", StringComparison.Ordinal))
            : null;
        if (line is null)
        {
            return fallback;
        }
        var value = line[(line.IndexOf('=') + 1)..].Trim().Replace(@"\:", ":").Replace(@"\\", @"\");
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsFile && !uri.IsUnc)
        {
            return uri.LocalPath;
        }
        throw new InvalidOperationException(
            $"Este equipo ya tiene una configuración central de Java ({value}). No se modifica: cámbiala ahí.");
    }

    private static Backup LoadBackup()
        => File.Exists(BackupFile) ? JsonSerializer.Deserialize<Backup>(File.ReadAllText(BackupFile)) ?? new() : new();

    private static void SaveBackup(Backup backup)
    {
        Directory.CreateDirectory(ActivityLog.MachineFolder);
        File.WriteAllText(BackupFile, JsonSerializer.Serialize(backup));
    }

    public static bool CanRestore => File.Exists(BackupFile);

    /// <summary>Escribe los archivos de configuración. Los sitios se suman a los que ya hubiera.</summary>
    public static void ApplyFiles(JavaProfile profile)
    {
        Directory.CreateDirectory(SystemFolder);
        var properties = PropertiesFile();

        // Solo se guarda el estado anterior a la primera vez.
        var backup = LoadBackup();
        foreach (var file in new[] { ConfigFile, properties, SitesFile })
        {
            backup.Files.TryAdd(file, File.Exists(file) ? File.ReadAllText(file) : null);
        }
        SaveBackup(backup);

        var sites = ParseSites(string.Join('\n', CurrentSites().Concat(profile.Sites)));
        var values = new Dictionary<string, string>();
        if (profile.DisableUpdates)
        {
            values["deployment.expiration.check.enabled"] = "false";
        }
        if (profile.Sites.Count > 0)
        {
            File.WriteAllLines(SitesFile, sites);
            values["deployment.user.security.exception.sites"] = SitesFile.Replace('\\', '/').Replace(":", @"\:");
        }
        SetProperties(properties, values);

        if (!File.Exists(ConfigFile) || !File.ReadAllText(ConfigFile).Contains("deployment.system.config="))
        {
            SetProperties(ConfigFile, new()
            {
                ["deployment.system.config"] = new Uri(properties).AbsoluteUri,
                ["deployment.system.config.mandatory"] = "false",
            });
        }
    }

    /// <summary>Apaga Java Update para todo el equipo, en las ramas de 64 y 32 bits.</summary>
    public static void DisableUpdates()
    {
        var backup = LoadBackup();
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = root.CreateSubKey(PolicyKey);
            foreach (var name in PolicyValues)
            {
                backup.Registry.TryAdd($"{view}|{name}", key.GetValue(name) as int?);
                SaveBackup(backup);
                key.SetValue(name, 0, RegistryValueKind.DWord);
            }
        }
    }

    public static void Restore()
    {
        var backup = LoadBackup();
        foreach (var (file, content) in backup.Files)
        {
            if (content is null)
            {
                File.Delete(file);
            }
            else
            {
                File.WriteAllText(file, content);
            }
        }
        foreach (var (id, value) in backup.Registry)
        {
            var parts = id.Split('|');
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Enum.Parse<RegistryView>(parts[0]));
            using var key = root.CreateSubKey(PolicyKey);
            if (value is { } previous)
            {
                key.SetValue(parts[1], previous, RegistryValueKind.DWord);
            }
            else
            {
                key.DeleteValue(parts[1], throwOnMissingValue: false);
            }
        }
        File.Delete(BackupFile);
        ActivityLog.Write("Configuración de Java restaurada");
    }
}
