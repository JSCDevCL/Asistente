using System.Text.Json;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

public sealed partial class HealthPage : ModulePage
{
    // Cada comprobación devuelve: nombre, estado (ok, aviso o info) y detalle.
    private const string Script = """
        $r = New-Object System.Collections.ArrayList
        function Add-Check($n, $s, $d) { [void]$r.Add(@{ name = $n; state = $s; detail = "$d" }) }
        try { Get-PhysicalDisk -ErrorAction Stop | ForEach-Object { Add-Check "Disco: $($_.FriendlyName)" $(if ($_.HealthStatus -eq 'Healthy') {'ok'} else {'aviso'}) "$($_.MediaType), estado $($_.HealthStatus)" } }
        catch { Add-Check 'Estado físico de los discos' 'info' 'Windows no lo entrega sin permisos de administrador.' }
        Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object { $p = 100 * $_.FreeSpace / $_.Size; Add-Check "Espacio en $($_.DeviceID)" $(if ($p -ge 15) {'ok'} else {'aviso'}) ("{0:N0} GB libres ({1:N0} %)" -f ($_.FreeSpace/1GB), $p) }
        $b = Get-CimInstance Win32_Battery | Select-Object -First 1
        if ($b) {
          $full = (Get-CimInstance -Namespace root\wmi -ClassName BatteryFullChargedCapacity -ErrorAction SilentlyContinue | Select-Object -First 1).FullChargedCapacity
          $design = (Get-CimInstance -Namespace root\wmi -ClassName BatteryStaticData -ErrorAction SilentlyContinue | Select-Object -First 1).DesignedCapacity
          if ($full -and $design) { $h = 100 * $full / $design; Add-Check 'Batería' $(if ($h -ge 60) {'ok'} else {'aviso'}) ("Carga {0} %, conserva el {1:N0} % de su capacidad original" -f $b.EstimatedChargeRemaining, $h) }
          else { Add-Check 'Batería' 'info' "Carga $($b.EstimatedChargeRemaining) %" }
        } else { Add-Check 'Batería' 'info' 'Este equipo no tiene batería.' }
        $av = Get-CimInstance -Namespace root\SecurityCenter2 -ClassName AntiVirusProduct -ErrorAction SilentlyContinue
        if ($av) { $av | ForEach-Object { $on = (($_.productState -shr 12) -band 0xF) -eq 1; Add-Check "Antivirus: $($_.displayName)" $(if ($on) {'ok'} else {'info'}) $(if ($on) {'Activo'} else {'Inactivo'}) } }
        else { Add-Check 'Antivirus' 'aviso' 'No se detectó ninguno.' }
        $pend = (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending') -or (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired')
        Add-Check 'Reinicio pendiente' $(if ($pend) {'aviso'} else {'ok'}) $(if ($pend) {'Windows necesita reiniciar.'} else {'No hay reinicios pendientes.'})
        $up = (Get-Date) - (Get-CimInstance Win32_OperatingSystem).LastBootUpTime
        Add-Check 'Tiempo encendido' $(if ($up.TotalDays -lt 7) {'ok'} else {'aviso'}) ("{0} días y {1} horas" -f $up.Days, $up.Hours)
        $ev = @(Get-WinEvent -FilterHashtable @{ LogName='System'; Level=1,2; StartTime=(Get-Date).AddDays(-7) } -ErrorAction SilentlyContinue | Select-Object -First 60)
        $reciente = @($ev | Where-Object { $_.TimeCreated -gt (Get-Date).AddDays(-1) })
        Add-Check 'Errores del sistema (24 h)' $(if ($reciente.Count -eq 0) {'ok'} else {'aviso'}) $(if ($reciente.Count -eq 0) { 'Sin errores en las últimas 24 horas.' } else { "$($reciente.Count) errores en las últimas 24 horas. Despliega para ver el detalle." })
        $eventos = $ev | ForEach-Object {
          $m = "$($_.Message)"; if ($m.Length -gt 700) { $m = $m.Substring(0, 700) + '…' }
          @{ time = $_.TimeCreated.ToString('dd-MM-yyyy HH:mm'); level = $(if ($_.Level -eq 1) {'Crítico'} else {'Error'}); source = "$($_.ProviderName)"; id = [int]$_.Id; message = $m.Trim() }
        }
        @{ checks = @($r); events = @($eventos) }
        """;

    private const string Prompt =
        "Eres un técnico experto en Windows. Analiza el informe de mi equipo que aparece abajo. " +
        "Explícame en lenguaje sencillo qué significa cada error, cuáles son graves y cuáles puedo ignorar, " +
        "su causa probable y los pasos concretos para solucionarlo, de lo más simple a lo más complejo. " +
        "Si te falta información, dime qué dato o comando necesitas.";

    private string _report = "";
    private readonly Button _copyReport;

    public HealthPage() : base("Salud del equipo", "Revisión rápida. No modifica nada.")
    {
        Actions.Children.Add(Kit.Button("Revisar de nuevo", LoadAsync, accent: true));
        _copyReport = new Button { Content = "Copiar informe para IA", IsEnabled = false };
        _copyReport.Click += (_, _) => Copy(_copyReport, Prompt + "\n\n" + _report, "Copiar informe para IA");
        Actions.Children.Add(_copyReport);
        _ = LoadAsync();
    }

    private static async void Copy(Button button, string text, string original)
    {
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
        button.Content = "Copiado";
        await Task.Delay(2000);
        button.Content = original;
    }

    private UIElement EventsList(JsonElement events)
    {
        var list = Kit.Stack(10);
        foreach (var e in events.EnumerateArray())
        {
            string Get(string key) => e.GetProperty(key).GetString() ?? "";
            var header = $"{Get("time")}  ·  {Get("level")}  ·  {Get("source")}  (id {e.GetProperty("id").GetInt32()})";
            var message = Get("message");
            var body = Kit.Text(message.Length > 0 ? message : "Sin descripción disponible.", 13);
            body.IsTextSelectionEnabled = true;
            var title = Kit.Text(header, 13, bold: true);
            title.IsTextSelectionEnabled = true;
            var copy = new Button { Content = "Copiar", Padding = new Thickness(10, 2, 10, 3), FontSize = 12 };
            var one = $"{Prompt}\n\nEvento del registro del sistema de Windows:\n{header}\n{message}";
            copy.Click += (_, _) => Copy(copy, one, "Copiar");
            var item = Kit.Card(Kit.Stack(6, title, body, copy));
            item.Background = Kit.Brush("NightBrush");
            list.Children.Add(item);
        }

        return list;
    }

    private string BuildReport(JsonElement data)
    {
        var text = new System.Text.StringBuilder();
        text.AppendLine($"Windows {Environment.OSVersion.Version}, equipo {Vendor.Model} / placa {Vendor.Board}, BIOS {Vendor.BiosVersion}");
        text.AppendLine().AppendLine("Comprobaciones:");
        foreach (var c in data.GetProperty("checks").EnumerateArray())
        {
            text.AppendLine($"- {c.GetProperty("name").GetString()}: {c.GetProperty("detail").GetString()?.Trim()}");
        }

        text.AppendLine().AppendLine("Errores del registro del sistema (últimos 7 días):");
        foreach (var e in data.GetProperty("events").EnumerateArray())
        {
            text.AppendLine($"[{e.GetProperty("time").GetString()}] {e.GetProperty("level").GetString()} · {e.GetProperty("source").GetString()} (id {e.GetProperty("id").GetInt32()}): {e.GetProperty("message").GetString()}");
        }

        return text.ToString();
    }

    // Se leen solo al pedirlo: consultar los sensores tarda unos segundos.
    private static Border TemperaturesCard()
    {
        var results = Kit.Stack(6);
        var read = Kit.Button("Leer temperaturas", async () =>
        {
            results.Children.Clear();
            results.Children.Add(Kit.Muted("Leyendo sensores…"));
            var items = await Temperatures.ReadAsync();
            results.Children.Clear();
            foreach (var item in items)
            {
                // Umbrales orientativos: los discos aguantan menos calor que los chips.
                var limit = item.Name.StartsWith("Disco") ? 60 : 85;
                var line = Kit.Text($"{item.Name}: {item.Celsius:N0} °C{(item.Celsius >= limit ? " (alta)" : "")}");
                if (item.Celsius >= limit)
                {
                    line.Foreground = Kit.Brush("WarnBrush");
                }
                results.Children.Add(line);
            }

            results.Children.Add(Kit.Muted(items.Count == 0
                ? "Windows no entrega ningún sensor en este equipo."
                : "El sensor del procesador casi nunca se puede leer sin un programa especializado."));
            results.Children.Add(Kit.Muted("Para ver todos los sensores puedes instalar LibreHardwareMonitor desde «Instalar y desinstalar»."));
        });
        return Kit.Card(Kit.Stack(10, Kit.Text("Temperaturas", 15, bold: true), Kit.Row(read), results));
    }

    private async Task LoadAsync()
    {
        Busy("Revisando el equipo…");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();
            foreach (var check in data.GetProperty("checks").EnumerateArray())
            {
                string Get(string key) => check.GetProperty(key).GetString() ?? "";
                var (glyph, brush) = Get("state") switch
                {
                    "ok" => ("\uE73E", "OkBrush"),
                    "aviso" => ("\uE7BA", "WarnBrush"),
                    _ => ("\uE946", "MutedBrush"),
                };
                var icon = new FontIcon { Glyph = glyph, FontSize = 20, Foreground = Kit.Brush(brush) };
                var row = Kit.Row(icon, Kit.Stack(2, Kit.Text(Get("name"), 15, bold: true), Kit.Muted(Get("detail").Trim())));
                row.Spacing = 16;
                var events = data.GetProperty("events");
                if (Get("name").StartsWith("Errores del sistema") && events.GetArrayLength() > 0)
                {
                    var expander = new Expander
                    {
                        Header = row,
                        Content = Kit.Stack(8,
                            Kit.Muted($"Últimos 7 días ({events.GetArrayLength()} eventos, de más reciente a más antiguo)."),
                            EventsList(events)),
                        HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch,
                        HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch,
                    };
                    Body.Children.Add(expander);
                    continue;
                }

                Body.Children.Add(Kit.Card(row));
            }

            Body.Children.Add(TemperaturesCard());

            _report = BuildReport(data);
            _copyReport.IsEnabled = true;
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo completar la revisión: " + ex.Message));
        }
    }
}
