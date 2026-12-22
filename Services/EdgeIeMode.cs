using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Win32;

namespace AsistenteWindows.Services;

/// <summary>Lo que se aplica en cada equipo. Viaja con la app en modo portátil.</summary>
public sealed class EdgeProfile
{
    public bool AllowReload { get; set; } = true;
    public List<string> Sites { get; set; } = [];
}

/// <summary>
/// Modo Internet Explorer de Edge para todo el equipo: directivas en el registro y una lista de sitios
/// (formato «Enterprise Mode»). Guarda lo que había para poder deshacerlo.
/// </summary>
public static class EdgeIeMode
{
    private const string Level = "InternetExplorerIntegrationLevel";
    private const string Reload = "InternetExplorerIntegrationReloadInIEModeAllowed";
    private const string SiteList = "InternetExplorerIntegrationSiteList";

    // Se pueden cambiar para probar sin tocar el equipo.
    public static RegistryKey Hive { get; set; } = Registry.LocalMachine;
    public static string PolicyKey { get; set; } = @"SOFTWARE\Policies\Microsoft\Edge";

    /// <summary>En «Archivos de programa»: todos pueden leerla y solo un administrador cambiarla.</summary>
    public static string ListFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "JSCDevAsistente");

    public static string UsersFolder { get; set; } =
        Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!;

    private static string OwnList => Path.Combine(ListFolder, "edge-sitios-ie.xml");
    private static string ProfileFile => Path.Combine(ActivityLog.Folder, "edge.json");
    private static string BackupFile => Path.Combine(ActivityLog.MachineFolder, "edge-original.json");

    private sealed class Backup
    {
        public Dictionary<string, string?> Values { get; set; } = [];
        public Dictionary<string, string?> Files { get; set; } = [];
    }

    public static EdgeProfile Load()
    {
        try
        {
            return File.Exists(ProfileFile)
                ? JsonSerializer.Deserialize<EdgeProfile>(File.ReadAllText(ProfileFile)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public static void Save(EdgeProfile profile)
    {
        Directory.CreateDirectory(ActivityLog.Folder);
        File.WriteAllText(ProfileFile, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>La lista de Edge no lleva «http://»: solo dominio, puerto y ruta. Null si no es válida.</summary>
    public static string? Normalize(string text)
    {
        var value = text.Trim();
        var scheme = value.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            value = value[(scheme + 3)..];
        }
        value = value.TrimEnd('/');
        if (value.Length == 0 || value.Contains(' ') || !Uri.TryCreate("http://" + value, UriKind.Absolute, out var uri)
            || uri.Host.Length == 0 || uri.UserInfo.Length > 0)
        {
            return null;
        }
        var slash = value.IndexOf('/');
        return slash < 0 ? value.ToLowerInvariant() : value[..slash].ToLowerInvariant() + value[slash..];
    }

    /// <summary>Normaliza y quita repetidas. Las que no sirven van a «invalid».</summary>
    public static List<string> ParseSites(string text, out List<string> invalid)
    {
        invalid = [];
        var sites = new List<string>();
        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Normalize(line) is { } site)
            {
                if (!sites.Contains(site, StringComparer.OrdinalIgnoreCase))
                {
                    sites.Add(site);
                }
            }
            else
            {
                invalid.Add(line);
            }
        }
        return sites;
    }

    private static object? ReadValue(string name)
    {
        using var key = Hive.OpenSubKey(PolicyKey);
        return key?.GetValue(name);
    }

    // La lista que ya esté configurada, si es un archivo de este equipo. Si está en la red no se toca.
    private static string ListPath()
    {
        if (ReadValue(SiteList) is not string { Length: > 0 } value)
        {
            return OwnList;
        }
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsFile && !uri.IsUnc)
        {
            return uri.LocalPath;
        }
        throw new InvalidOperationException(
            $"Este equipo ya usa una lista central ({value}), probablemente por una directiva de la empresa. Agrega los sitios ahí.");
    }

    /// <summary>Sitios que el equipo ya tiene: los de la lista configurada y los que cada usuario agregó en Edge.</summary>
    public static List<string> CurrentSites()
    {
        var found = new List<string>();
        try
        {
            var path = ListPath();
            if (File.Exists(path))
            {
                found.AddRange(XDocument.Load(path).Descendants("site")
                    .Select(s => (string?)s.Attribute("url")).OfType<string>());
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Xml.XmlException)
        {
            ActivityLog.Write("No se pudo leer la lista de sitios de Edge: " + ex.Message);
        }

        try
        {
            foreach (var user in Directory.GetDirectories(UsersFolder))
            {
                AddUserPages(Path.Combine(user, "AppData", "Local", "Microsoft", "Edge", "User Data"), found);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ActivityLog.Write("No se pudieron revisar los perfiles de Edge: " + ex.Message);
        }
        return ParseSites(string.Join('\n', found), out _);
    }

    // Las «Páginas del modo Internet Explorer» de Ajustes, guardadas en cada perfil de Edge.
    private static void AddUserPages(string userData, List<string> found)
    {
        if (!Directory.Exists(userData))
        {
            return;
        }
        foreach (var profile in Directory.GetDirectories(userData))
        {
            var preferences = Path.Combine(profile, "Preferences");
            if (!File.Exists(preferences))
            {
                continue;
            }
            try
            {
                using var stream = new FileStream(preferences, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var document = JsonDocument.Parse(stream);
                if (document.RootElement.TryGetProperty("dual_engine", out var engine)
                    && engine.ValueKind == JsonValueKind.Object
                    && engine.TryGetProperty("user_list_data_1", out var pages)
                    && pages.ValueKind == JsonValueKind.Object)
                {
                    found.AddRange(pages.EnumerateObject().Select(p => p.Name));
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                // Un perfil ilegible no impide revisar los demás.
            }
        }
    }

    private static Backup LoadBackup()
        => File.Exists(BackupFile) ? JsonSerializer.Deserialize<Backup>(File.ReadAllText(BackupFile)) ?? new() : new();

    public static bool CanRestore => File.Exists(BackupFile);

    public static void Apply(EdgeProfile profile)
    {
        var path = ListPath();
        var sites = ParseSites(string.Join('\n', CurrentSites().Concat(profile.Sites)), out _);

        // Solo se guarda el estado anterior a la primera vez. «d:» es número y «s:», texto.
        var backup = LoadBackup();
        foreach (var name in new[] { Level, Reload, SiteList })
        {
            backup.Values.TryAdd(name, ReadValue(name) switch { int number => "d:" + number, string text => "s:" + text, _ => null });
        }
        backup.Files.TryAdd(path, File.Exists(path) ? File.ReadAllText(path) : null);
        Directory.CreateDirectory(ActivityLog.MachineFolder);
        File.WriteAllText(BackupFile, JsonSerializer.Serialize(backup));

        using var key = Hive.CreateSubKey(PolicyKey);
        key.SetValue(Level, 1, RegistryValueKind.DWord);
        if (profile.AllowReload)
        {
            key.SetValue(Reload, 1, RegistryValueKind.DWord);
        }
        if (sites.Count > 0)
        {
            WriteList(path, sites);
            key.SetValue(SiteList, new Uri(path).AbsoluteUri, RegistryValueKind.String);
        }
    }

    // Conserva las entradas que ya estaban, con sus opciones, y agrega las que falten.
    private static void WriteList(string path, List<string> sites)
    {
        var document = File.Exists(path) ? XDocument.Load(path) : new XDocument(new XElement("site-list",
            new XElement("created-by", new XElement("tool", "JSCDev Asistente"), new XElement("version", "1.0"),
                new XElement("date-created", DateTime.Now.ToString("MM/dd/yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)))));
        var root = document.Root!;
        // Edge solo vuelve a leer la lista si el número de versión sube.
        root.SetAttributeValue("version", ((int?)root.Attribute("version") ?? 0) + 1);

        var existing = root.Elements("site").Select(s => Normalize((string?)s.Attribute("url") ?? ""))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var site in sites.Where(s => !existing.Contains(s)))
        {
            root.Add(new XElement("site", new XAttribute("url", site),
                new XElement("compat-mode", "Default"), new XElement("open-in", "IE11")));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        document.Save(path);
    }

    public static void Restore()
    {
        var backup = LoadBackup();
        using (var key = Hive.CreateSubKey(PolicyKey))
        {
            foreach (var (name, value) in backup.Values)
            {
                if (value is null)
                {
                    key.DeleteValue(name, throwOnMissingValue: false);
                }
                else if (value.StartsWith("d:", StringComparison.Ordinal))
                {
                    key.SetValue(name, int.Parse(value[2..]), RegistryValueKind.DWord);
                }
                else
                {
                    key.SetValue(name, value[2..], RegistryValueKind.String);
                }
            }
        }
        foreach (var (file, content) in backup.Files)
        {
            if (content is not null)
            {
                File.WriteAllText(file, content);
            }
            else if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
        File.Delete(BackupFile);
        ActivityLog.Write("Configuración de Edge restaurada");
    }
}
