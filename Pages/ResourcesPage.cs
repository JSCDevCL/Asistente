using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Impresoras compartidas y unidades de red para todos los usuarios del equipo.</summary>
public sealed partial class ResourcesPage : ModulePage
{
    private readonly TextBox _printers = Box("Impresoras compartidas (una por línea)", "\\\\servidor\\impresora");
    private readonly TextBox _default = new() { Header = "Impresora predeterminada (opcional, solo para tu usuario)", PlaceholderText = "\\\\servidor\\impresora" };
    private readonly TextBox _drives = Box("Unidades de red (letra y carpeta, una por línea)", "Z: \\\\servidor\\compartido");
    private readonly Button _restore;

    private static TextBox Box(string header, string example)
        => new() { Header = header, PlaceholderText = example, AcceptsReturn = true, Height = 130 };

    public ResourcesPage() : base("Impresoras y unidades", "Lo que cada usuario debe encontrar conectado en este equipo.")
    {
        Actions.Children.Add(Kit.Button("Aplicar en este equipo", ApplyAsync, accent: true));
        _restore = Kit.Button("Deshacer cambios", RestoreAsync);
        _restore.IsEnabled = NetworkResources.CanRestore;
        Actions.Children.Add(_restore);

        var profile = NetworkResources.Load();
        _default.Text = profile.DefaultPrinter;
        Show(profile.Printers, profile.Drives);

        Body.Children.Add(Kit.Card(Kit.Stack(10, _printers, _default, _drives,
            Kit.Muted("Si una carpeta pide otra cuenta, añade * al final de su línea: al iniciar sesión, se preguntarán usuario y contraseña, que no se guardan."),
            Kit.Muted("Se muestran juntas la lista guardada y las que este equipo ya tiene."),
            Kit.Row(Kit.Button("Guardar lista", SaveList)))));
        Body.Children.Add(Kit.Muted("Las impresoras quedan para todos los usuarios; las unidades se conectan cuando cada uno inicia sesión."));
        _ = LoadCurrentAsync();
    }

    private void Show(IEnumerable<string> printers, IEnumerable<MappedDrive> drives)
    {
        _printers.Text = string.Join('\r', printers);
        _drives.Text = string.Join('\r', drives.Select(Line));
    }

    private static string Line(MappedDrive drive) => $"{drive.Letter}: {drive.Path}{(drive.AskCredentials ? " *" : "")}";

    // Lo que el equipo ya tiene se suma a lo guardado; ante la misma letra manda lo guardado.
    private async Task LoadCurrentAsync()
    {
        try
        {
            var (printers, drives) = await NetworkResources.CurrentAsync();
            var allPrinters = NetworkResources.ParsePrinters(_printers.Text + "\n" + string.Join('\n', printers), out var badPrinters);
            var mine = NetworkResources.ParseDrives(_drives.Text, out var badDrives);
            if (badPrinters.Count + badDrives.Count == 0)
            {
                Show(allPrinters, mine.Concat(drives.Where(d => mine.All(m => m.Letter != d.Letter))).OrderBy(d => d.Letter));
            }
        }
        catch (Exception ex)
        {
            ActivityLog.Write("No se pudieron leer los recursos actuales: " + ex.Message);
        }
    }

    private ResourceProfile? Collect()
    {
        var printers = NetworkResources.ParsePrinters(_printers.Text, out var badPrinters);
        var drives = NetworkResources.ParseDrives(_drives.Text, out var badDrives);
        var preferred = _default.Text.Trim();
        var bad = badPrinters.Concat(badDrives).FirstOrDefault()
                  ?? (preferred.Length > 0 && !NetworkResources.IsSharePath(preferred) ? preferred : null);
        if (bad is not null)
        {
            Notify($"Línea no válida: «{bad}».", InfoBarSeverity.Warning);
            return null;
        }
        return new ResourceProfile { Printers = printers, Drives = drives, DefaultPrinter = preferred };
    }

    private void SaveList()
    {
        if (Collect() is { } profile)
        {
            NetworkResources.Save(profile);
            Notify($"Guardado: {profile.Printers.Count} impresoras y {profile.Drives.Count} unidades.");
        }
    }

    private async Task ApplyAsync()
    {
        if (Collect() is not { } profile)
        {
            return;
        }
        if (!Shell.IsElevated)
        {
            Notify("Se necesita abrir la app como administrador.", InfoBarSeverity.Warning);
            return;
        }
        if (profile.Printers.Count + profile.Drives.Count == 0)
        {
            Notify("No hay nada que aplicar.", InfoBarSeverity.Warning);
            return;
        }
        var lines = profile.Printers.Concat(profile.Drives.Select(d => $"{d.Letter}: {d.Path}{(d.AskCredentials ? " (pide usuario y contraseña)" : "")}"));
        if (!await Kit.ConfirmAsync(this, "¿Conectar estos recursos?", string.Join(Environment.NewLine, lines), "Aplicar"))
        {
            return;
        }
        NetworkResources.Save(profile);
        var errors = await NetworkResources.ApplyAsync(profile);
        _restore.IsEnabled = NetworkResources.CanRestore;
        if (errors.Count > 0)
        {
            await Kit.MessageAsync(this, "Algunas impresoras fallaron", string.Join(Environment.NewLine, errors));
        }
        else
        {
            Notify("Listo. Las unidades aparecen al iniciar sesión de nuevo.");
        }
    }

    private async Task RestoreAsync()
    {
        if (!await Kit.ConfirmAsync(this, "¿Quitar lo que puso la app?",
                "Se quitan las impresoras que agregó y el guion de unidades. Las unidades ya conectadas siguen hasta que cada usuario las desconecte.", "Quitar"))
        {
            return;
        }
        await NetworkResources.RestoreAsync();
        _restore.IsEnabled = false;
        Notify("Se quitaron.");
    }
}
