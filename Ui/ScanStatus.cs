using System.Diagnostics;
using AsistenteWindows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Ui;

/// <summary>
/// Panel de una operación larga de Defender: qué está haciendo, cuánto lleva y si el motor sigue
/// trabajando. Defender no informa de un porcentaje, así que la barra solo indica actividad.
/// </summary>
public sealed partial class ScanStatus : UserControl
{
    private const string ActivityScript = """
        $p = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "Name='MsMpEng'"
        @{ cpu = [long]$p.PercentProcessorTime; read = [long]$p.IOReadBytesPersec }
        """;

    private readonly TextBlock _title = Kit.Text("", 15, bold: true);
    private readonly TextBlock _elapsed = Kit.Muted("");
    private readonly TextBlock _activity = Kit.Muted("");
    private readonly TextBlock _reference = Kit.Muted("");
    private readonly ProgressBar _bar = new();
    private readonly Button _cancel;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Stopwatch _watch = new();
    private (long Cpu, long Read, TimeSpan At)? _previous;
    private bool _sampling;
    private int _ticks;

    public ScanStatus(Func<Task> cancel)
    {
        _cancel = Kit.Button("Cancelar análisis", cancel);
        Content = Kit.Card(Kit.Stack(8, _title, _bar, _elapsed, _activity, _reference, _cancel));
        Visibility = Visibility.Collapsed;
        _timer.Tick += (_, _) => Tick();
    }

    public TimeSpan Elapsed => _watch.Elapsed;

    public void Start(string title, bool canCancel)
    {
        _title.Text = title;
        _activity.Text = "";
        _reference.Text = "";
        _previous = null;
        _ticks = 0;
        _watch.Restart();
        _bar.IsIndeterminate = true;
        _bar.Visibility = _elapsed.Visibility = _activity.Visibility = Visibility.Visible;
        _cancel.Visibility = canCancel ? Visibility.Visible : Visibility.Collapsed;
        Visibility = Visibility.Visible;
        Tick();
        _timer.Start();
    }

    /// <summary>Dato orientativo que se muestra mientras dura la operación.</summary>
    public void Reference(string text) => _reference.Text = text;

    /// <summary>Deja a la vista cómo terminó, hasta la siguiente operación.</summary>
    public void Finish(string result, string detail = "")
    {
        _timer.Stop();
        _watch.Stop();
        _title.Text = result;
        _reference.Text = $"Terminó a las {DateTime.Now:HH:mm} · duró {Duration(_watch.Elapsed)}.";
        if (detail.Length > 0)
        {
            _reference.Text = detail + Environment.NewLine + _reference.Text;
        }
        _reference.IsTextSelectionEnabled = true;
        _bar.IsIndeterminate = false;
        _bar.Visibility = _elapsed.Visibility = _activity.Visibility = _cancel.Visibility = Visibility.Collapsed;
    }

    public static string Duration(TimeSpan time)
        => time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min"
         : time.TotalMinutes >= 1 ? $"{time.Minutes} min {time.Seconds} s"
         : $"{time.Seconds} s";

    private async void Tick()
    {
        _elapsed.Text = $"Tiempo transcurrido: {Duration(_watch.Elapsed)}";
        if (_ticks++ % 5 != 0 || _sampling)
        {
            return;
        }

        _sampling = true;
        try
        {
            var data = await Shell.QueryAsync(ActivityScript);
            var sample = (Cpu: data.Int64("cpu"), Read: data.Int64("read"), At: _watch.Elapsed);
            if (_previous is { } last && sample.At > last.At && sample.Cpu > 0)
            {
                var seconds = (sample.At - last.At).TotalSeconds;
                // El contador de procesador viene en unidades de 100 ns y suma todos los núcleos.
                var cpu = (sample.Cpu - last.Cpu) / (seconds * 1e7 * Environment.ProcessorCount) * 100;
                var megabytes = (sample.Read - last.Read) / seconds / (1024 * 1024);
                _activity.Text = $"Motor de Defender: {Math.Clamp(cpu, 0, 100):0} % del procesador · leyendo {Math.Max(megabytes, 0):0.0} MB/s";
            }
            else if (_previous is null)
            {
                _activity.Text = "Midiendo la actividad de Defender…";
            }
            _previous = sample;
        }
        catch (Exception)
        {
            // Sin contadores de rendimiento solo se muestra el tiempo.
            _activity.Text = "";
        }
        finally
        {
            _sampling = false;
        }
    }
}
