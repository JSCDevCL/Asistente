using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace AsistenteWindows.Pages;

/// <summary>Quitar las aplicaciones que vienen con Windows.</summary>
public sealed partial class PreinstalledPage : ModulePage
{
    private readonly List<(PreinstalledApp App, CheckBox Box)> _boxes = [];

    public PreinstalledPage() : base("Apps preinstaladas", "Quita lo que no uses. Se pueden volver a instalar desde Microsoft Store.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));
        Actions.Children.Add(Kit.Button("Quitar seleccionadas", RemoveAsync, accent: true));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy("Leyendo las aplicaciones instaladas…");
        _boxes.Clear();
        IReadOnlyList<PreinstalledApp> apps;
        try
        {
            apps = await Task.Run(Preinstalled.Installed);
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo leer la lista: " + ex.Message));
            return;
        }

        Body.Children.Clear();
        if (apps.Count == 0)
        {
            Body.Children.Add(Kit.Muted("No queda ninguna aplicación preinstalada de la lista."));
            return;
        }

        Section("Se pueden quitar", apps.Where(a => !a.Caution));
        Section("Con cuidado: revisa si las usas", apps.Where(a => a.Caution));
    }

    private void Section(string title, IEnumerable<PreinstalledApp> apps)
    {
        var list = apps.ToList();
        if (list.Count == 0)
        {
            return;
        }

        Body.Children.Add(Kit.Text(title, 18, bold: true));
        foreach (var app in list)
        {
            var box = new CheckBox { MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, app.Name);
            FrameworkElement icon = app.Logo is null
                ? new FontIcon { Glyph = "\uECAA", FontSize = 22, Width = 32 }
                : new Image { Source = new BitmapImage(app.Logo), Width = 32, Height = 32 };
            _boxes.Add((app, box));
            Body.Children.Add(Kit.ActionCard(Kit.Row(box, icon), app.Name, app.Detail));
        }
    }

    private async Task RemoveAsync()
    {
        var selected = _boxes.Where(b => b.Box.IsChecked == true).Select(b => b.App).ToList();
        if (selected.Count == 0)
        {
            Notify("Marca al menos una aplicación.", InfoBarSeverity.Warning);
            return;
        }

        var names = string.Join('\n', selected.Select(a => "• " + a.Name + (a.Caution ? "  (con cuidado)" : "")));
        if (!await Kit.ConfirmAsync(this, $"¿Quitar {selected.Count} aplicación(es)?",
                "Se quitan solo para tu usuario. Puedes reinstalarlas desde Microsoft Store.\n\n" + names, "Quitar")
            || !await Safety.EnsureRestorePointAsync(this, Notify))
        {
            return;
        }

        var errors = new List<string>();
        foreach (var app in selected)
        {
            Notify($"Quitando {app.Name}…", InfoBarSeverity.Informational);
            try
            {
                await Preinstalled.RemoveAsync(app);
            }
            catch (Exception ex)
            {
                errors.Add($"{app.Name}: {ex.Message}");
                ActivityLog.Write($"No se pudo quitar {app.Name}: {ex.Message}");
            }
        }

        await LoadAsync();
        var done = selected.Count - errors.Count;
        Notify(errors.Count == 0 ? $"Listo: {done} aplicación(es) quitadas." : $"{done} quitadas, {errors.Count} con error.",
            errors.Count == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
        if (errors.Count > 0)
        {
            await Kit.MessageAsync(this, "No se pudieron quitar", string.Join("\n\n", errors));
        }
    }
}
