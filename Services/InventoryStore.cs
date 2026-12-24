using System.Text;
using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Un inventario guardado.</summary>
public sealed record Snapshot(DateTime Taken, List<ComputerInfo> Computers);

/// <summary>Un programa encontrado en un equipo, con la fecha del inventario donde se vio.</summary>
public sealed record ProgramHit(string Computer, string Name, string Version, DateTime Taken);

/// <summary>Lee los inventarios guardados para buscar programas y ver qué cambió.</summary>
public static class InventoryStore
{
    public static string Folder => Path.Combine(ActivityLog.Folder, "inventarios");
    private const string FileName = "inventario.json";

    public static void Save(string folder, IReadOnlyList<ComputerInfo> computers)
        => File.WriteAllText(Path.Combine(folder, FileName), JsonSerializer.Serialize(new Snapshot(DateTime.Now, [.. computers])));

    /// <summary>Del más antiguo al más reciente.</summary>
    public static List<Snapshot> Load()
    {
        var found = new List<Snapshot>();
        if (!Directory.Exists(Folder))
        {
            return found;
        }
        foreach (var folder in Directory.GetDirectories(Folder))
        {
            var file = Path.Combine(folder, FileName);
            if (!File.Exists(file))
            {
                continue;
            }
            try
            {
                if (JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(file)) is { } snapshot)
                {
                    found.Add(snapshot);
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                ActivityLog.Write("Inventario ilegible: " + ex.Message);
            }
        }
        return [.. found.OrderBy(s => s.Taken)];
    }

    /// <summary>Lo último que se sabe de cada equipo que respondió alguna vez.</summary>
    public static Dictionary<string, (ComputerInfo Info, DateTime Taken)> Latest()
    {
        var latest = new Dictionary<string, (ComputerInfo, DateTime)>(StringComparer.OrdinalIgnoreCase);
        foreach (var snapshot in Load())
        {
            foreach (var computer in snapshot.Computers.Where(c => c.Error.Length == 0))
            {
                latest[computer.Name] = (computer, snapshot.Taken);
            }
        }
        return latest;
    }

    public static List<ProgramHit> FindProgram(string text)
        => [.. Latest().Values
            .SelectMany(e => e.Info.Programs
                .Where(p => p.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Select(p => new ProgramHit(e.Info.Name, p.Name, p.Version, e.Taken)))
            .OrderBy(h => h.Computer, StringComparer.OrdinalIgnoreCase).ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)];

    /// <summary>Compara el último inventario de cada equipo con el anterior. Cada línea: equipo y cambio.</summary>
    public static List<(string Computer, string Change)> Changes()
    {
        var history = new Dictionary<string, List<ComputerInfo>>(StringComparer.OrdinalIgnoreCase);
        foreach (var computer in Load().SelectMany(s => s.Computers).Where(c => c.Error.Length == 0))
        {
            if (!history.TryGetValue(computer.Name, out var list))
            {
                history[computer.Name] = list = [];
            }
            list.Add(computer);
        }

        var changes = new List<(string, string)>();
        foreach (var (name, list) in history.Where(h => h.Value.Count > 1).OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase))
        {
            changes.AddRange(Compare(list[^2], list[^1]).Select(change => (name, change)));
        }
        return changes;
    }

    private static IEnumerable<string> Compare(ComputerInfo before, ComputerInfo after)
    {
        (string Label, string Old, string New)[] fields =
        [
            ("Windows", before.System + " " + before.Version, after.System + " " + after.Version),
            ("Modelo", before.Model, after.Model),
            ("Serie", before.Serial, after.Serial),
            ("RAM (GB)", before.Ram, after.Ram),
            ("Disco (GB)", before.SizeC, after.SizeC),
            ("IP", before.Ip, after.Ip),
            ("Usuario", before.User, after.User),
            ("Activación", before.Activation, after.Activation),
            ("BitLocker", before.BitLocker, after.BitLocker),
            ("Antivirus", before.Antivirus, after.Antivirus),
        ];
        foreach (var (label, old, now) in fields)
        {
            // Un dato que no se pudo leer no es un cambio.
            if (old != now && old.Length > 0 && now.Length > 0)
            {
                yield return $"{label}: {old} → {now}";
            }
        }

        static Dictionary<string, string> ByName(ComputerInfo info) => info.Programs
            .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(p => p.Version).Order()), StringComparer.OrdinalIgnoreCase);
        var previous = ByName(before);
        var current = ByName(after);
        foreach (var (program, version) in current.OrderBy(p => p.Key))
        {
            if (!previous.TryGetValue(program, out var old))
            {
                yield return $"Instalado: {program} {version}";
            }
            else if (old != version)
            {
                yield return $"Actualizado: {program} {old} → {version}";
            }
        }
        foreach (var (program, version) in previous.OrderBy(p => p.Key).Where(p => !current.ContainsKey(p.Key)))
        {
            yield return $"Quitado: {program} {version}";
        }
    }

    public static string ExportChanges(IReadOnlyList<(string Computer, string Change)> changes)
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, $"cambios-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.csv");
        var lines = new List<string> { "equipo;cambio" };
        lines.AddRange(changes.Select(c => RemoteInventory.Line(c.Computer, c.Change)));
        File.WriteAllLines(path, lines, new UTF8Encoding(true));
        return path;
    }
}
