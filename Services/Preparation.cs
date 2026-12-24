namespace AsistenteWindows.Services;

public sealed record StepResult(string Step, bool Ok, string Detail);

/// <summary>Pasos de «Preparar este equipo». Cada uno usa lo guardado en su propia pantalla.</summary>
public static class Preparation
{
    public static async Task<StepResult> ResourcesAsync()
    {
        var profile = NetworkResources.Load();
        var errors = await NetworkResources.ApplyAsync(profile);
        return new("Impresoras y unidades", errors.Count == 0,
            errors.Count == 0 ? $"{profile.Printers.Count} impresoras, {profile.Drives.Count} unidades" : string.Join("; ", errors));
    }

    public static async Task<List<SavedShortcut>> SelectedIconsAsync()
    {
        var skipped = UserShortcuts.LoadUnchecked();
        return [.. (await UserShortcuts.ListAsync())
            .Where(s => !s.Broken && !skipped.Contains(Path.GetFileName(s.Path)) && !skipped.Contains(s.Name))];
    }

    public static async Task<StepResult> IconsAsync()
    {
        var icons = await SelectedIconsAsync();
        var errors = UserShortcuts.CopyTo(UserShortcuts.Desktops()[0], icons);
        return new("Iconos", errors.Count == 0, errors.Count == 0 ? $"{icons.Count} accesos para todos los usuarios" : string.Join("; ", errors));
    }

    public static StepResult Java()
    {
        var profile = JavaSetup.Load();
        JavaSetup.ApplyFiles(profile);
        if (profile.DisableUpdates)
        {
            JavaSetup.DisableUpdates();
        }
        return new("Java", true, $"{profile.Sites.Count} sitios");
    }

    public static StepResult Edge()
    {
        var profile = EdgeIeMode.Load();
        EdgeIeMode.Apply(profile);
        return new("Edge en modo IE", true, $"{profile.Sites.Count} sitios");
    }

    public static async Task<StepResult> KitAsync(IReadOnlyList<string> ids, Action<string> progress)
    {
        var apps = await WingetService.GetByIdsAsync(ids);
        var missing = ids.Where(id => apps.All(a => !a.Id.Equals(id, StringComparison.OrdinalIgnoreCase))).ToList();
        var failed = new List<string>(missing);
        var pending = apps.Where(a => !a.IsInstalled).ToList();
        for (var i = 0; i < pending.Count; i++)
        {
            progress($"Instalando {pending[i].Name} ({i + 1} de {pending.Count})…");
            var (success, _) = await WingetService.InstallAsync(pending[i]);
            if (!success)
            {
                failed.Add(pending[i].Name);
            }
        }
        return new("Kit de programas", failed.Count == 0,
            failed.Count == 0 ? $"{pending.Count} instalados, {apps.Count - pending.Count} ya estaban" : "Fallaron: " + string.Join(", ", failed));
    }
}
