using System.Text.Json;
using Microsoft.Win32;

namespace AsistenteWindows.Services;

/// <summary>Un valor del registro: cómo queda con el ajuste puesto y cómo lo trae Windows (null = no existe).</summary>
public sealed record RegValue(bool Machine, string Path, string Name, object On, object? Default);

public sealed record Tweak(
    string Key, string Group, string Title, string Description, RegValue[] Values,
    bool NeedsExplorer = false, string? RemoveKeyOnRevert = null);

/// <summary>Ajustes de privacidad y del Explorador. Todos se pueden deshacer.</summary>
public static class Tweaks
{
    private const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string Delivery = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private const string ClassicMenu = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";

    public static IReadOnlyList<Tweak> All { get; } =
    [
        new("publicidad", "Privacidad", "Desactivar el identificador de publicidad",
            "Las aplicaciones dejan de usar un identificador tuyo para mostrar anuncios.",
            [new(false, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0, 1)]),
        new("diagnostico", "Privacidad", "Reducir los datos de diagnóstico",
            "Envía a Microsoft solo lo obligatorio. Es el mínimo en Windows Home y Pro.",
            [new(true, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1, null)]),
        new("personalizadas", "Privacidad", "Sin experiencias personalizadas",
            "Microsoft no usa tus datos de diagnóstico para sugerencias y anuncios.",
            [new(false, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, 1)]),
        new("sugerencias", "Privacidad", "Quitar sugerencias y anuncios de Inicio",
            "Sin aplicaciones recomendadas ni instalaciones silenciosas.",
            [
                new(false, Delivery, "SystemPaneSuggestionsEnabled", 0, 1),
                new(false, Delivery, "SubscribedContent-338388Enabled", 0, 1),
                new(false, Delivery, "SilentInstalledAppsEnabled", 0, 1),
            ]),
        new("consejos", "Privacidad", "Quitar los consejos de Windows",
            "Sin notificaciones con trucos y sugerencias mientras usas el equipo.",
            [new(false, Delivery, "SubscribedContent-338389Enabled", 0, 1)]),
        new("busquedaweb", "Privacidad", "Buscar en Inicio sin resultados de internet",
            "El menú Inicio solo busca en tu equipo.",
            [new(false, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, null)],
            NeedsExplorer: true),
        new("extensiones", "Explorador", "Mostrar las extensiones de archivo",
            "Ayuda a reconocer archivos peligrosos como «factura.pdf.exe».",
            [new(false, Explorer, "HideFileExt", 0, 1)], NeedsExplorer: true),
        new("ocultos", "Explorador", "Mostrar archivos ocultos",
            "Útil para soporte: se ven carpetas como AppData.",
            [new(false, Explorer, "Hidden", 1, 2)], NeedsExplorer: true),
        new("menuclasico", "Explorador", "Menú contextual clásico",
            "Al hacer clic derecho salen todas las opciones, como en Windows 10. Solo Windows 11.",
            [new(false, ClassicMenu + @"\InprocServer32", "", "", null)],
            NeedsExplorer: true, RemoveKeyOnRevert: ClassicMenu),
    ];

    private static string BackupPath => Path.Combine(ActivityLog.MachineFolder, "ajustes-originales.json");

    private static RegistryKey Root(RegValue value) => value.Machine ? Registry.LocalMachine : Registry.CurrentUser;

    private static object? Read(RegValue value)
    {
        using var key = Root(value).OpenSubKey(value.Path);
        return key?.GetValue(value.Name);
    }

    public static bool IsOn(Tweak tweak)
        => tweak.Values.All(v => Read(v)?.ToString() == v.On.ToString());

    public static void Apply(Tweak tweak)
    {
        var backup = LoadBackup();
        for (var i = 0; i < tweak.Values.Length; i++)
        {
            // Se guarda cómo estaba antes, para que deshacer deje exactamente lo que había.
            backup.TryAdd($"{tweak.Key}|{i}", Read(tweak.Values[i])?.ToString());
        }
        SaveBackup(backup);

        foreach (var value in tweak.Values)
        {
            using var key = Root(value).CreateSubKey(value.Path);
            key.SetValue(value.Name, value.On);
        }
        ActivityLog.Write("Ajuste aplicado: " + tweak.Title);
    }

    public static void Revert(Tweak tweak)
    {
        var backup = LoadBackup();
        for (var i = 0; i < tweak.Values.Length; i++)
        {
            var value = tweak.Values[i];
            var original = value.Default;
            if (backup.Remove($"{tweak.Key}|{i}", out var saved) && saved != value.On.ToString())
            {
                original = saved is null ? null : value.On is int ? int.Parse(saved) : saved;
            }

            if (original is null && tweak.RemoveKeyOnRevert is { } tree)
            {
                Root(value).DeleteSubKeyTree(tree, throwOnMissingSubKey: false);
                continue;
            }

            using var key = Root(value).CreateSubKey(value.Path);
            if (original is null)
            {
                key.DeleteValue(value.Name, throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(value.Name, original);
            }
        }
        SaveBackup(backup);
        ActivityLog.Write("Ajuste deshecho: " + tweak.Title);
    }

    private static Dictionary<string, string?> LoadBackup()
    {
        try
        {
            return File.Exists(BackupPath)
                ? JsonSerializer.Deserialize<Dictionary<string, string?>>(File.ReadAllText(BackupPath)) ?? []
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void SaveBackup(Dictionary<string, string?> backup)
    {
        Directory.CreateDirectory(ActivityLog.MachineFolder);
        File.WriteAllText(BackupPath, JsonSerializer.Serialize(backup));
    }
}
