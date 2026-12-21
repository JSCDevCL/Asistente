using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

public sealed partial class AppsPage : ModulePage
{
    private readonly PackageList _list = new();
    private readonly TextBox _query = new() { PlaceholderText = "Nombre del programa", Width = 320 };
    private readonly TextBlock _summary = Kit.Muted("");
    private readonly Button _action;
    private readonly Button _search;
    private readonly ComboBox _mode = new() { Width = 200 };
    private bool _busy;

    private bool Uninstalling => _mode.SelectedIndex == 1;

    public AppsPage() : base("Instalar y desinstalar", "Busca programas nuevos o quita los instalados.")
    {
        _mode.Items.Add("Instalar programas");
        _mode.Items.Add("Desinstalar programas");
        _search = Kit.Button("Buscar", SearchAsync);
        _action = Kit.Button("Instalar seleccionados", ApplyAsync, accent: true);

        _query.TextChanged += (_, _) =>
        {
            if (Uninstalling)
            {
                _list.Filter(_query.Text.Trim());
            }
        };
        _query.KeyDown += async (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter && !Uninstalling)
            {
                await SearchAsync();
            }
        };
        _mode.SelectionChanged += async (_, _) => await ChangeModeAsync();

        Actions.Children.Add(_action);
        Body.Children.Add(Kit.Row(_mode, _query, _search));
        Body.Children.Add(_summary);
        _list.Notify = (message, severity) => Notify(message, severity);
        Body.Children.Add(_list);
        _mode.SelectedIndex = 0;
    }

    private async Task ChangeModeAsync()
    {
        _list.Reset();
        _query.Text = "";
        _action.Content = Uninstalling ? "Desinstalar seleccionados" : "Instalar seleccionados";
        _search.Visibility = Uninstalling ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
        _query.PlaceholderText = Uninstalling ? "Filtrar instalados" : "Nombre del programa";
        _summary.Text = Uninstalling ? "" : "Escribe un nombre y pulsa Buscar.";
        if (Uninstalling)
        {
            await LoadInstalledAsync();
        }
    }

    private async Task LoadInstalledAsync()
    {
        await ShowAsync(WingetService.GetInstalledAsync, "instalados");
        _list.Filter(_query.Text.Trim());
    }

    private async Task SearchAsync()
    {
        var text = _query.Text.Trim();
        if (text.Length < 2)
        {
            _summary.Text = "Escribe al menos dos letras.";
            return;
        }
        await ShowAsync(() => WingetService.SearchAsync(text), "encontrados");
    }

    private async Task ShowAsync(Func<Task<IReadOnlyList<WingetApp>>> query, string what)
    {
        var mode = _mode.SelectedIndex;
        _list.Reset();
        _summary.Text = "Consultando winget…";
        try
        {
            var apps = await query();
            if (mode != _mode.SelectedIndex)
            {
                return;
            }
            _list.Reset();
            foreach (var app in apps)
            {
                // Al instalar, lo que ya está no se puede volver a marcar.
                var installedAlready = !Uninstalling && app.IsInstalled;
                _list.Add(app.Id, app.Name,
                    $"{app.Id}  ·  {app.Version}{(installedAlready ? "  ·  ya instalado" : "")}",
                    installedAlready ? null : app);
            }
            _summary.Text = $"{apps.Count} {what}";
        }
        catch (Exception ex)
        {
            _summary.Text = ex.Message;
        }
    }

    private async Task ApplyAsync()
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        _mode.IsEnabled = _search.IsEnabled = false;
        try
        {
            if (Uninstalling)
            {
                var removed = new List<string>();
                await _list.RunSelectedAsync("Desinstalar",
                    "Se quitarán del equipo. Revisa la lista: no se puede deshacer.", WingetService.UninstallAsync, removed);
                if (removed.Count > 0 && await LeftoversDialog.OfferAsync(this, removed) is { } summary)
                {
                    Notify(summary);
                }
            }
            else
            {
                await _list.RunSelectedAsync("Instalar",
                    "Al continuar aceptas sus acuerdos de licencia. Windows puede pedir permisos.", WingetService.InstallAsync);
            }
        }
        finally
        {
            _busy = false;
            _mode.IsEnabled = _search.IsEnabled = true;
        }
    }
}
