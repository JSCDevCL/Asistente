using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Un acceso directo guardado. Broken: apunta a un archivo que no está en este equipo.</summary>
public sealed record SavedShortcut(string Path, string Name, string Target, bool Broken);

/// <summary>Un escritorio donde se pueden copiar accesos.</summary>
public sealed record Desktop(string Label, string Path);

/// <summary>Accesos directos para repartir: desde la carpeta «iconos» junto al programa o una carpeta compartida.</summary>
public static class UserShortcuts
{
    public static string LocalFolder { get; } = Path.Combine(AppContext.BaseDirectory, "iconos");

    private static string SourceFile => Path.Combine(ActivityLog.Folder, "iconos-origen.txt");

    // Fuera de la carpeta de origen: la compartida puede ser de solo lectura.
    private static string UncheckedFile => Path.Combine(ActivityLog.Folder, "iconos-sin-marcar.json");

    /// <summary>De dónde se leen los accesos. Vacío al guardar: la carpeta del programa.</summary>
    public static string Folder
    {
        get
        {
            try
            {
                return File.Exists(SourceFile) && File.ReadAllText(SourceFile).Trim() is { Length: > 0 } custom
                    ? custom
                    : LocalFolder;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return LocalFolder;
            }
        }
    }

    public static void SetFolder(string path)
    {
        Directory.CreateDirectory(ActivityLog.Folder);
        File.WriteAllText(SourceFile, path.Trim().Trim('"'));
    }

    /// <summary>Crea la carpeta del programa; una compartida tiene que existir ya.</summary>
    public static void EnsureFolder()
    {
        if (Folder == LocalFolder)
        {
            Directory.CreateDirectory(Folder);
        }
    }

    private static bool IsShortcut(string path)
        => Path.GetExtension(path).ToLowerInvariant() is ".lnk" or ".url" or ".rdp";

    public static async Task<List<SavedShortcut>> ListAsync()
    {
        // En segundo plano: un servidor que no responde tarda en dar error.
        var files = await Task.Run(() =>
        {
            EnsureFolder();
            return Directory.GetFiles(Folder).Where(IsShortcut).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
        });
        var targets = await TargetsAsync();
        return files.Select(file =>
        {
            var target = targets.GetValueOrDefault(System.IO.Path.GetFileName(file), "");
            // Las rutas de red no se comprueban: pueden no estar accesibles todavía.
            var broken = target.Length > 1 && target[1] == ':' && !File.Exists(target) && !Directory.Exists(target);
            return new SavedShortcut(file, System.IO.Path.GetFileNameWithoutExtension(file), target, broken);
        }).ToList();
    }

    // A dónde apunta cada .lnk, según Windows.
    private static async Task<Dictionary<string, string>> TargetsAsync()
    {
        var data = await Shell.QueryAsync($$"""
            $shell = New-Object -ComObject WScript.Shell
            $r = @{}
            Get-ChildItem -LiteralPath {{Shell.PsQuote(Folder)}} -Filter *.lnk -File | ForEach-Object {
              try { $r[$_.Name] = "$($shell.CreateShortcut($_.FullName).TargetPath)" } catch {}
            }
            $r
            """);
        return data.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Guarda en la colección los accesos de este escritorio y del público. No reemplaza los que ya están.</summary>
    public static int ImportFromDesktop()
    {
        EnsureFolder();
        var added = 0;
        foreach (var source in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
        {
            foreach (var file in Directory.GetFiles(Environment.GetFolderPath(source)).Where(IsShortcut))
            {
                var target = System.IO.Path.Combine(Folder, System.IO.Path.GetFileName(file));
                if (!File.Exists(target))
                {
                    File.Copy(file, target);
                    added++;
                }
            }
        }
        ActivityLog.Write($"Accesos tomados del escritorio: {added}");
        return added;
    }

    /// <summary>El escritorio de todos, el propio y el de cada cuenta que ya existe en el equipo.</summary>
    public static List<Desktop> Desktops()
    {
        var mine = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var list = new List<Desktop>
        {
            new("Todos los usuarios (actuales y nuevos)", Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)),
            new($"Solo mi usuario ({Environment.UserName})", mine),
        };
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var users = System.IO.Path.GetDirectoryName(profile)!;
        foreach (var folder in Directory.GetDirectories(users))
        {
            var name = System.IO.Path.GetFileName(folder);
            var desktop = System.IO.Path.Combine(folder, "Desktop");
            if (!folder.Equals(profile, StringComparison.OrdinalIgnoreCase)
                && name is not ("Public" or "Default" or "Default User" or "All Users")
                && Directory.Exists(desktop))
            {
                list.Add(new($"Usuario {name}", desktop));
            }
        }
        return list;
    }

    public static HashSet<string> LoadUnchecked()
    {
        try
        {
            return File.Exists(UncheckedFile)
                ? new(JsonSerializer.Deserialize<List<string>>(File.ReadAllText(UncheckedFile)) ?? [], StringComparer.OrdinalIgnoreCase)
                : new(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static void SaveUnchecked(IEnumerable<string> names)
    {
        try
        {
            Directory.CreateDirectory(ActivityLog.Folder);
            File.WriteAllText(UncheckedFile, JsonSerializer.Serialize(names.ToList()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Pendrive protegido contra escritura: la selección vale solo esta vez.
        }
    }

    /// <summary>Copia los accesos a un escritorio. Devuelve los que fallaron, con el motivo.</summary>
    public static List<string> CopyTo(Desktop desktop, IReadOnlyList<SavedShortcut> shortcuts)
    {
        var errors = new List<string>();
        foreach (var shortcut in shortcuts)
        {
            try
            {
                File.Copy(shortcut.Path, System.IO.Path.Combine(desktop.Path, System.IO.Path.GetFileName(shortcut.Path)), overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{shortcut.Name}: {ex.Message}");
            }
        }
        ActivityLog.Write($"Accesos copiados a {desktop.Path}: {shortcuts.Count - errors.Count} de {shortcuts.Count}");
        return errors;
    }
}
