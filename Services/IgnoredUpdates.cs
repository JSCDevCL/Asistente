using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Una actualización oculta. Version null = ignorar el programa siempre.</summary>
public sealed record IgnoredUpdate(string Id, string Source, string Name, string? Version);

public static class IgnoredUpdates
{
    private static string FilePath => Path.Combine(ActivityLog.MachineFolder, "ignoradas.json");

    public static List<IgnoredUpdate> All { get; } = Load();

    public static bool IsHidden(AppUpdate update)
        => All.Any(i => i.Id == update.Id && i.Source == update.Source
                        && (i.Version is null || i.Version == update.AvailableVersion));

    /// <summary>
    /// Oculta la actualización. Si es para siempre, además fija el programa en winget, para que
    /// tampoco lo actualice la tarea programada. Devuelve false si winget no pudo fijarlo.
    /// </summary>
    public static async Task<bool> AddAsync(AppUpdate update, bool forever)
    {
        All.RemoveAll(i => i.Id == update.Id && i.Source == update.Source);
        All.Add(new(update.Id, update.Source, update.Name, forever ? null : update.AvailableVersion));
        Save();
        ActivityLog.Write($"Actualización ignorada: {update.Name} ({(forever ? "siempre" : update.AvailableVersion)})");
        return !forever || await PinAsync("add", update.Id, update.Source);
    }

    public static async Task RemoveAsync(IgnoredUpdate item)
    {
        All.Remove(item);
        Save();
        ActivityLog.Write("Actualización vuelta a mostrar: " + item.Name);
        if (item.Version is null)
        {
            await PinAsync("remove", item.Id, item.Source);
        }
    }

    private static async Task<bool> PinAsync(string action, string id, string source)
    {
        try
        {
            var (code, _) = await Shell.RunAsync("winget", "pin", action, "--id", id, "--exact", "--source", source,
                "--accept-source-agreements", "--disable-interactivity");
            ActivityLog.Write($"winget pin {action} {id} (código {code})");
            return code == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static List<IgnoredUpdate> Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<List<IgnoredUpdate>>(File.ReadAllText(FilePath)) ?? [] : [];
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return [];
        }
    }

    private static void Save()
    {
        Directory.CreateDirectory(ActivityLog.MachineFolder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(All));
    }
}
