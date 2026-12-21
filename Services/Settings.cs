using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Ajustes del usuario, guardados junto al registro de actividad.</summary>
public static class Settings
{
    private sealed class Data
    {
        public string Theme { get; set; } = "Sistema";
    }

    private static string FilePath => Path.Combine(ActivityLog.Folder, "ajustes.json");
    private static Data _data = Load();

    /// <summary>Se dispara al cambiar el tema, para que la ventana lo aplique.</summary>
    public static event Action? ThemeChanged;

    /// <summary>Claro si el usuario lo eligió, o si eligió «Sistema» y Windows está en modo claro.</summary>
    public static bool IsLight => _data.Theme switch
    {
        "Claro" => true,
        "Oscuro" => false,
        _ => WindowsUsesLightTheme(),
    };

    /// <summary>True si el usuario eligió seguir el tema de Windows.</summary>
    public static bool FollowsSystem => _data.Theme != "Claro" && _data.Theme != "Oscuro";

    private static bool WindowsUsesLightTheme()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static string Theme
    {
        get => _data.Theme;
        set
        {
            _data.Theme = value is "Claro" or "Oscuro" ? value : "Sistema";
            Save();
            ThemeChanged?.Invoke();
        }
    }

    /// <summary>Repositorio de GitHub donde se publican las versiones. El usuario no lo configura.</summary>
    public const string Repository = "JSCDevCL/Asistente";

    private static Data Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new() : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return new();
        }
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(ActivityLog.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_data));
        }
        catch (IOException)
        {
            // Sin poder guardar, el ajuste vale solo hasta cerrar la app.
        }
    }
}
