using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Encuentra archivos grandes y copias idénticas, y los manda a la papelera si el usuario lo decide.</summary>
public sealed partial class BigFilesPage : ModulePage
{
    private sealed record Row(FoundFile File, CheckBox Box);

    private readonly ComboBox _place = new() { MinWidth = 230 };
    private readonly ComboBox _size = new() { MinWidth = 140 };
    private readonly TextBlock _status = Kit.Muted("Elige una carpeta y qué buscar. Nada se borra sin tu confirmación.");
    private readonly ProgressRing _ring = new() { IsActive = true, Width = 20, Height = 20, Visibility = Visibility.Collapsed };
    private readonly StackPanel _results = new() { Spacing = 6 };
    private readonly Button _clean;
    private readonly Button _cancel;
    private readonly List<Row> _rows = [];
    private readonly List<List<Row>> _groups = [];
    private readonly IReadOnlyList<(string Name, string Path)> _places = BigFiles.Places();
    private readonly long[] _sizes = [50L << 20, 100L << 20, 500L << 20, 1L << 30];
    private CancellationTokenSource? _cts;
    private bool _scanning;

    public BigFilesPage() : base("Archivos grandes y duplicados", "Encuentra lo que más espacio ocupa. Lo que borres va a la papelera.")
    {
        foreach (var (name, _) in _places)
        {
            _place.Items.Add(name);
        }
        _place.SelectedIndex = 0;
        foreach (var label in new[] { "Desde 50 MB", "Desde 100 MB", "Desde 500 MB", "Desde 1 GB" })
        {
            _size.Items.Add(label);
        }
        _size.SelectedIndex = 1;
        Kit.Tip(_size, "Tamaño mínimo para «Archivos grandes». Los duplicados se buscan desde 1 MB.");

        _clean = Kit.Button("Mover a la papelera", CleanAsync, accent: true);
        _cancel = Kit.Button("Cancelar búsqueda", () => _cts?.Cancel());
        _cancel.Visibility = Visibility.Collapsed;
        Actions.Children.Add(_cancel);
        Actions.Children.Add(_clean);

        Body.Children.Add(Kit.Row(_place, _size,
            Kit.Button("Archivos grandes", () => ScanAsync(duplicates: false)),
            Kit.Button("Buscar duplicados", () => ScanAsync(duplicates: true))));
        Body.Children.Add(Kit.Row(_ring, _status));
        Body.Children.Add(_results);
    }

    private static string Size(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):N1} GB"
        : $"{bytes / (double)(1L << 20):N0} MB";

    private async Task ScanAsync(bool duplicates)
    {
        if (_scanning || _place.SelectedIndex < 0)
        {
            return;
        }

        _scanning = true;
        _cts = new CancellationTokenSource();
        _results.Children.Clear();
        _rows.Clear();
        _groups.Clear();
        _ring.Visibility = _cancel.Visibility = Visibility.Visible;
        _clean.IsEnabled = false;
        _status.Text = "Buscando…";
        var progress = new Progress<string>(text => _status.Text = text);
        var root = _places[_place.SelectedIndex].Path;
        try
        {
            if (duplicates)
            {
                var groups = await BigFiles.DuplicatesAsync(root, 1L << 20, progress, _cts.Token);
                ShowDuplicates(groups);
            }
            else
            {
                var files = await BigFiles.LargestAsync(root, _sizes[_size.SelectedIndex], 100, progress, _cts.Token);
                ShowLarge(files);
            }
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Búsqueda cancelada.";
        }
        catch (Exception ex)
        {
            _status.Text = "No se pudo buscar: " + ex.Message;
        }
        finally
        {
            _ring.Visibility = _cancel.Visibility = Visibility.Collapsed;
            _clean.IsEnabled = true;
            _scanning = false;
        }
    }

    private void ShowLarge(List<FoundFile> files)
    {
        if (files.Count == 0)
        {
            _status.Text = "No hay archivos de ese tamaño en esa carpeta.";
            return;
        }

        foreach (var file in files)
        {
            _results.Children.Add(FileCard(file, false, boxed: true));
        }
        UpdateSummary($"{files.Count} archivos grandes, los más pesados primero.");
    }

    private void ShowDuplicates(List<DuplicateGroup> groups)
    {
        if (groups.Count == 0)
        {
            _status.Text = "No se encontraron archivos duplicados.";
            return;
        }

        foreach (var group in groups)
        {
            var rows = new List<Row>();
            var name = Path.GetFileName(group.Files[0].Path);
            var stack = Kit.Stack(4, Kit.Text($"{group.Files.Count} copias de «{name}»  ·  {Size(group.Size)} cada una", 14, bold: true));
            for (var i = 0; i < group.Files.Count; i++)
            {
                // Se propone conservar la más antigua (normalmente el original) y quitar las demás.
                var card = FileCard(group.Files[i], i > 0, boxed: false);
                rows.Add(_rows[^1]);
                stack.Children.Add(card);
            }
            _groups.Add(rows);
            _results.Children.Add(Kit.Card(stack));
        }
        var waste = groups.Sum(g => g.Size * (g.Files.Count - 1));
        UpdateSummary($"{groups.Count} grupos de archivos repetidos. Repetidos en total: {Size(waste)}. Se propone conservar la copia más antigua de cada grupo.");
    }

    private UIElement FileCard(FoundFile file, bool selected, bool boxed)
    {
        var box = new CheckBox { MinWidth = 0, IsChecked = selected, VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, Path.GetFileName(file.Path));
        box.Checked += (_, _) => UpdateSummary();
        box.Unchecked += (_, _) => UpdateSummary();
        _rows.Add(new Row(file, box));

        var grid = new Grid { ColumnSpacing = 12, Padding = new Thickness(4, 4, 4, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = Kit.Stack(1, Kit.Text(Path.GetFileName(file.Path), 14, bold: true),
            Kit.Muted(Path.GetDirectoryName(file.Path) + $"  ·  modificado {file.Modified:dd/MM/yyyy}"));
        var size = Kit.Text(Size(file.Size));
        size.VerticalAlignment = VerticalAlignment.Center;
        var show = Kit.Tip(Kit.Button("Mostrar", () => Shell.Open("explorer.exe", $"/select,\"{file.Path}\"")), "Abre la carpeta con el archivo marcado.");
        Grid.SetColumn(text, 1);
        Grid.SetColumn(size, 2);
        Grid.SetColumn(show, 3);
        grid.Children.Add(box);
        grid.Children.Add(text);
        grid.Children.Add(size);
        grid.Children.Add(show);
        return boxed ? Kit.Card(grid) : grid;
    }

    private string _summaryBase = "";

    private void UpdateSummary(string? baseText = null)
    {
        if (baseText is not null)
        {
            _summaryBase = baseText;
        }

        var selected = _rows.Where(r => r.Box.IsChecked == true).ToList();
        _status.Text = _summaryBase + (selected.Count == 0 ? "" : $"  Marcado: {selected.Count} archivo(s), {Size(selected.Sum(r => r.File.Size))}.");
    }

    private async Task CleanAsync()
    {
        var selected = _rows.Where(r => r.Box.IsChecked == true).ToList();
        if (selected.Count == 0)
        {
            Notify("Marca al menos un archivo.", InfoBarSeverity.Warning);
            return;
        }

        // En un grupo de duplicados siempre debe quedar al menos una copia.
        if (_groups.FirstOrDefault(g => g.All(r => r.Box.IsChecked == true)) is { } all)
        {
            Notify("En cada grupo de duplicados debe quedar al menos una copia sin marcar.", InfoBarSeverity.Warning);
            all[0].Box.Focus(FocusState.Programmatic);
            return;
        }

        var total = selected.Sum(r => r.File.Size);
        var list = string.Join('\n', selected.Take(12).Select(r => "• " + r.File.Path));
        if (selected.Count > 12)
        {
            list += $"\n… y {selected.Count - 12} más";
        }

        if (!await Kit.ConfirmAsync(this, $"¿Mover {selected.Count} archivo(s) a la papelera?",
                $"Son {Size(total)}. Puedes recuperarlos desde la papelera mientras no la vacíes.\n\n{list}", "Mover a la papelera"))
        {
            return;
        }

        var moved = 0;
        long freed = 0;
        var failed = new List<string>();
        await Task.Run(() =>
        {
            foreach (var row in selected)
            {
                try
                {
                    Trash.Recycle(row.File.Path);
                    moved++;
                    freed += row.File.Size;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
                {
                    failed.Add($"{Path.GetFileName(row.File.Path)}: {ex.Message}");
                }
            }
        });

        ActivityLog.Write($"Archivos a la papelera: {moved} ({Size(freed)}), errores {failed.Count}");
        foreach (var row in selected.Where(r => !File.Exists(r.File.Path)))
        {
            row.Box.IsChecked = false;
            row.Box.IsEnabled = false;
            if (row.Box.Parent is Grid { } grid)
            {
                grid.Opacity = 0.4;
            }
        }

        UpdateSummary(_summaryBase);
        Notify(failed.Count == 0 ? $"Listo: {moved} archivo(s) a la papelera, {Size(freed)}." : $"{moved} movidos, {failed.Count} con error.",
            failed.Count == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
        if (failed.Count > 0)
        {
            await Kit.MessageAsync(this, "No se pudieron mover", string.Join("\n", failed));
        }
    }
}
