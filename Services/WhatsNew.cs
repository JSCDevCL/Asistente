using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>
/// Qué herramientas son nuevas. La etiqueta «Nuevo» sale hasta que el usuario abre la herramienta.
/// Para cada versión nueva basta con añadir sus herramientas a <see cref="Since"/>.
/// </summary>
public static class WhatsNew
{
    /// <summary>Título de la herramienta → versión en la que apareció.</summary>
    public static readonly Dictionary<string, string> Since = new()
    {
        ["Apps preinstaladas"] = "1.0.1",
        ["Privacidad y ajustes"] = "1.0.1",
        ["Archivos grandes y duplicados"] = "1.1.0",
        ["Salud del equipo"] = "1.2.0",
        ["Diagnóstico de red"] = "1.2.0",
        ["Unir a un dominio"] = "1.3.0",
        ["Iconos para usuarios"] = "1.3.0",
        ["Configurar Java"] = "1.3.0",
        ["Edge en modo IE"] = "1.3.0",
        ["Preparar este equipo"] = "1.4.0",
        ["Impresoras y unidades"] = "1.4.0",
        ["Virus y amenazas"] = "1.5.0",
    };

    private static string FilePath => Path.Combine(ActivityLog.Folder, "novedades.json");

    private static readonly HashSet<string> Seen = Load();

    public static bool IsNew(string title) => Since.ContainsKey(title) && !Seen.Contains(title);

    public static void MarkSeen(string title)
    {
        if (!Since.ContainsKey(title) || !Seen.Add(title))
        {
            return;
        }
        Save();
    }

    private static HashSet<string> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(FilePath)) ?? [];
            }

            // Instalación nueva: todo es nuevo para el usuario, así que no se marca nada.
            var fresh = !Directory.Exists(ActivityLog.Folder) || !Directory.EnumerateFileSystemEntries(ActivityLog.Folder).Any();
            if (fresh)
            {
                var all = new HashSet<string>(Since.Keys);
                Directory.CreateDirectory(ActivityLog.Folder);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(all));
                return all;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Sin acceso al archivo, simplemente no se muestran etiquetas.
            return new HashSet<string>(Since.Keys);
        }
        return [];
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(ActivityLog.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Seen));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Si no se puede guardar, la etiqueta volverá a salir la próxima vez.
        }
    }
}
