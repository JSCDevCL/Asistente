using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.Management.Deployment;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

public sealed partial class UpdatesPage : UserControl
{
    private IReadOnlyList<AppUpdate> _updates = [];
    private List<AppUpdate> _visible = [];
    private bool _isUpdating;
    private bool _stopRequested;

    public UpdatesPage()
    {
        InitializeComponent();
        AdminBar.IsOpen = !Shell.IsElevated;
        _ = LoadAsync();
    }

    private int _noticeId;

    /// <summary>Aviso breve arriba de la lista, sin ventana: se cierra solo a los 5 segundos.</summary>
    private async void Notify(string message, InfoBarSeverity severity = InfoBarSeverity.Success)
    {
        NoticeBar.Message = message;
        NoticeBar.Severity = severity;
        NoticeBar.IsOpen = true;
        var id = ++_noticeId;
        await Task.Delay(severity == InfoBarSeverity.Success ? 5000 : 9000);
        if (id == _noticeId)
        {
            NoticeBar.IsOpen = false;
        }
    }

    private async void AdminButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUpdating)
        {
            Notify("Hay una actualización en curso: espera a que termine antes de reiniciar.", InfoBarSeverity.Warning);
            return;
        }

        // La copia nueva se abre directamente en esta pantalla.
        if (Shell.RestartAsAdmin(App.UpdatesArgument))
        {
            Application.Current.Exit();
        }
    }

    private async Task LoadAsync()
    {
        RefreshButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        ErrorBar.IsOpen = false;
        SummaryText.Text = "Buscando actualizaciones…";
        _updates = [];
        ApplyFilter();

        try
        {
            // La consulta tarda unos segundos: se hace fuera del hilo de la interfaz.
            _updates = await Task.Run(WingetService.GetUpdatesAsync);
            foreach (var update in _updates)
            {
                update.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(AppUpdate.IsSelected))
                    {
                        RefreshSelection();
                    }
                };
            }

            SummaryText.Text = _updates.Count switch
            {
                0 => "Todo está al día",
                1 => "1 actualización disponible",
                var n => $"{n} actualizaciones disponibles",
            };
        }
        catch (Exception ex)
        {
            SummaryText.Text = "";
            ErrorBar.Message = ex.Message;
            ErrorBar.IsOpen = true;
        }
        finally
        {
            ApplyFilter();
            Progress.Visibility = Visibility.Collapsed;
            RefreshButton.IsEnabled = true;
        }

        // Los iconos se cargan después, para no retrasar la lista.
        foreach (var update in _updates)
        {
            if (update.IconPath is not null)
            {
                update.Icon = await AppIconFinder.LoadAsync(update.IconPath);
            }
        }
    }

    private void ApplyFilter()
    {
        var text = SearchBox.Text.Trim();
        _visible = _updates
            .Where(u => u.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                     || u.Id.Contains(text, StringComparison.OrdinalIgnoreCase))
            .ToList();
        UpdatesList.ItemsSource = _visible;
        RefreshSelection();
    }

    /// <summary>Actualiza el contador, el botón y la casilla "Seleccionar todas".</summary>
    private void RefreshSelection()
    {
        // La selección se conserva aunque la búsqueda oculte el programa.
        var selected = _updates.Count(u => u.IsSelected);
        SelectionText.Text = selected switch
        {
            0 => "Ningún programa seleccionado",
            1 => "1 programa seleccionado",
            _ => $"{selected} programas seleccionados",
        };
        UpdateButton.IsEnabled = selected > 0 && !_isUpdating;

        var selectable = _visible.Where(u => !u.IsDone).ToList();
        var checkedCount = selectable.Count(u => u.IsSelected);
        SelectAllBox.IsChecked = checkedCount == 0 ? false
            : checkedCount == selectable.Count ? true
            : null;
        SelectAllBox.IsEnabled = selectable.Count > 0 && !_isUpdating;
    }

    private void SelectAllBox_Click(object sender, RoutedEventArgs e)
    {
        var selectable = _visible.Where(u => !u.IsDone).ToList();
        var select = !selectable.All(u => u.IsSelected);
        foreach (var update in selectable)
        {
            update.IsSelected = select;
        }
        RefreshSelection();
    }

    private void UpdatesList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is AppUpdate { CanSelect: true } update)
        {
            update.IsSelected = !update.IsSelected;
        }
    }

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        var queue = _updates.Where(u => u.IsSelected).ToList();
        if (queue.Count == 0 || !await ConfirmAsync(queue))
        {
            return;
        }

        SetUpdating(true);
        foreach (var update in queue)
        {
            update.Status = "En espera";
        }

        var succeeded = 0;
        var failed = 0;
        // De uno en uno: varios instaladores a la vez suelen fallar.
        foreach (var update in queue)
        {
            if (_stopRequested)
            {
                update.Status = "";
                continue;
            }

            if (await UpgradeOneAsync(update))
            {
                succeeded++;
            }
            else
            {
                failed++;
            }
        }

        SetUpdating(false);
        await ReloadAfterUpdateAsync(queue);

        var done = succeeded == 1 ? "1 actualizado" : $"{succeeded} actualizados";
        SummaryText.Text = $"Terminado: {done}, {failed} con error. Pendientes: {_updates.Count}";
        if (failed == 0)
        {
            Notify(succeeded == 1 ? "Listo: 1 programa actualizado." : $"Listo: {succeeded} programas actualizados.");
        }
        else
        {
            Notify($"{done}, {failed} con error. Mira el estado de cada programa en la lista.",
                succeeded > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Error);
        }
    }

    /// <summary>
    /// Vuelve a consultar winget: lo actualizado desaparece de la lista, y lo que sigue
    /// pendiente conserva su mensaje y su casilla.
    /// </summary>
    private async Task ReloadAfterUpdateAsync(IReadOnlyList<AppUpdate> processed)
    {
        var previous = processed.ToDictionary(u => (u.Id, u.Source), u => (u.Status, u.IsSelected));

        await LoadAsync();

        foreach (var update in _updates)
        {
            if (previous.TryGetValue((update.Id, update.Source), out var state))
            {
                update.Status = state.Status;
                update.IsSelected = state.IsSelected;
            }
        }
    }

    private async Task<bool> UpgradeOneAsync(AppUpdate update)
    {
        UpdatesList.ScrollIntoView(update);
        update.Status = "Preparando…";
        update.IsIndeterminate = true;
        update.IsBusy = true;

        var finished = false;
        var progress = new Progress<InstallProgress>(p =>
        {
            // Puede llegar algún aviso cuando ya se escribió el resultado.
            if (finished)
            {
                return;
            }

            var downloading = p.State == PackageInstallProgressState.Downloading;
            update.IsIndeterminate = !downloading;
            update.DownloadFraction = downloading ? p.DownloadProgress : 0;
            update.Status = p.State switch
            {
                PackageInstallProgressState.Queued => "En cola de winget",
                PackageInstallProgressState.Downloading => $"Descargando {p.DownloadProgress:P0}",
                PackageInstallProgressState.Installing => "Instalando…",
                _ => "Terminando…",
            };
        });

        try
        {
            var (success, message) = await Task.Run(() => WingetService.UpgradeAsync(update, progress));
            update.Status = message;
            ActivityLog.Write($"Actualizar {update.Name} a {update.AvailableVersion}: {message}");
            if (success)
            {
                update.IsDone = true;
                update.IsSelected = false;
            }
            return success;
        }
        catch (Exception ex)
        {
            update.Status = ex.Message;
            return false;
        }
        finally
        {
            finished = true;
            update.IsBusy = false;
        }
    }

    private async Task<bool> ConfirmAsync(IReadOnlyList<AppUpdate> queue)
    {
        var names = string.Join(Environment.NewLine, queue.Select(u => $"• {u.Name} → {u.AvailableVersion}"));
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = queue.Count == 1 ? "¿Actualizar 1 programa?" : $"¿Actualizar {queue.Count} programas?",
            Content = new ScrollViewer
            {
                MaxHeight = 320,
                Content = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    Text = "Cierra antes los programas que vayas a actualizar. "
                         + (Shell.IsElevated ? "" : "Windows puede pedir permisos de administrador. ")
                         + "Al continuar aceptas sus acuerdos de licencia."
                         + Environment.NewLine + Environment.NewLine + names,
                },
            },
            PrimaryButtonText = "Actualizar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private void SetUpdating(bool updating)
    {
        _isUpdating = updating;
        _stopRequested = false;
        foreach (var update in _updates)
        {
            update.IsLocked = updating;
        }

        RefreshButton.IsEnabled = !updating;
        StopButton.IsEnabled = true;
        StopButton.Visibility = updating ? Visibility.Visible : Visibility.Collapsed;
        RefreshSelection();
    }

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        _stopRequested = true;
        StopButton.IsEnabled = false;
    }

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        => ApplyFilter();

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await LoadAsync();
}
