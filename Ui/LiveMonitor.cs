using AsistenteWindows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Ui;

/// <summary>Cuatro indicadores que se actualizan cada segundo mientras están en pantalla.</summary>
public sealed partial class LiveMonitor : UserControl
{
    private sealed record Tile(TextBlock Value, TextBlock Detail, ProgressBar? Bar);

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private LiveStats? _stats;
    private bool _reading;

    private readonly Tile _cpu, _memory, _network, _disk;

    public LiveMonitor()
    {
        var grid = new Grid { ColumnSpacing = 12 };
        _cpu = Add(grid, "Procesador", bar: true);
        _memory = Add(grid, "Memoria", bar: true);
        _network = Add(grid, "Red", bar: false);
        _disk = Add(grid, "Disco", bar: true);
        Content = grid;

        _timer.Tick += async (_, _) => await UpdateAsync();
        // Fuera de la pantalla de inicio no se mide nada.
        Loaded += (_, _) =>
        {
            _stats ??= new LiveStats();
            _timer.Start();
            _ = UpdateAsync();
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    private static Tile Add(Grid grid, string title, bool bar)
    {
        var value = Kit.Text("…", 20, bold: true);
        var detail = Kit.Muted(" ");
        var progress = bar ? new ProgressBar { Maximum = 100 } : null;
        var stack = Kit.Stack(4, Kit.Muted(title), value, detail);
        if (progress is not null)
        {
            stack.Children.Add(progress);
        }

        var card = Kit.Card(stack);
        Grid.SetColumn(card, grid.ColumnDefinitions.Count);
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(card);
        return new Tile(value, detail, progress);
    }

    private async Task UpdateAsync()
    {
        if (_reading || _stats is not { } stats)
        {
            return;
        }

        _reading = true;
        try
        {
            // Consultar los adaptadores de red puede tardar: fuera del hilo de la interfaz.
            var now = await Task.Run(stats.Read);
            Show(_cpu, now.Cpu is { } cpu ? $"{cpu:N0} %" : "Sin datos", $"{Environment.ProcessorCount} hilos", now.Cpu);

            const double gigabyte = 1024 * 1024 * 1024;
            var percent = now.MemoryTotal == 0 ? 0 : 100.0 * now.MemoryUsed / now.MemoryTotal;
            Show(_memory, $"{percent:N0} %", $"{now.MemoryUsed / gigabyte:N1} de {now.MemoryTotal / gigabyte:N1} GB", percent);

            Show(_network, "↓ " + Speed(now.Download), "↑ " + Speed(now.Upload), null);

            Show(_disk, now.DiskBusy is { } busy ? $"{busy:N0} %" : "Sin datos",
                $"L {Speed(now.DiskRead)} · E {Speed(now.DiskWrite)}", now.DiskBusy);
        }
        finally
        {
            _reading = false;
        }
    }

    private static void Show(Tile tile, string value, string detail, double? percent)
    {
        tile.Value.Text = value;
        tile.Detail.Text = detail;
        if (tile.Bar is not null)
        {
            tile.Bar.Value = percent ?? 0;
        }
    }

    private static string Speed(double bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{bytes / (1024 * 1024):N1} MB/s",
        >= 1024 => $"{bytes / 1024:N0} KB/s",
        _ => $"{bytes:N0} B/s",
    };
}
