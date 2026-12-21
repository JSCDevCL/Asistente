using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Impresoras: estado, trabajos atascados, página de prueba y reinicio de la cola.</summary>
public sealed partial class PrintersPage : ModulePage
{
    private const string Script = """
        $def = (Get-CimInstance Win32_Printer | Where-Object { $_.Default }).Name
        $imp = @(Get-Printer -ErrorAction SilentlyContinue | ForEach-Object {
          $n = $_.Name
          @{ name = $n; driver = "$($_.DriverName)"; port = "$($_.PortName)"; status = "$($_.PrinterStatus)"; isDefault = ($n -eq $def)
             jobs = @(Get-PrintJob -PrinterName $n -ErrorAction SilentlyContinue).Count }
        })
        @{ printers = @($imp); spooler = "$((Get-Service Spooler).Status)" }
        """;

    public PrintersPage() : base("Impresoras", "Cola de impresión, trabajos atascados y página de prueba.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy("Buscando impresoras…");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();

            var running = data.Str("spooler") == "Running";
            Body.Children.Add(Kit.ActionCard(
                running ? "Cola de impresión en marcha" : "La cola de impresión está detenida",
                "Si todo se queda «imprimiendo», reiníciala: se cancelan los trabajos pendientes de todas las impresoras.",
                Kit.Button("Reiniciar cola", RestartSpoolerAsync, accent: !running),
                Kit.Button("Impresoras de Windows", () => Shell.Open("ms-settings:printers"))));

            var printers = data.List("printers").ToList();
            if (printers.Count == 0)
            {
                Body.Children.Add(Kit.Muted("No hay impresoras instaladas."));
            }

            foreach (var p in printers)
            {
                var name = p.Str("name");
                var jobs = p.Int("jobs");
                var detail = $"{p.Str("status")}  ·  {p.Str("driver")}  ·  puerto {p.Str("port")}  ·  "
                             + (jobs == 0 ? "sin trabajos en cola" : $"{jobs} trabajo(s) en cola");
                var title = p.Flag("isDefault") ? name + "  (predeterminada)" : name;
                Body.Children.Add(Kit.ActionCard(
                    new FontIcon { Glyph = "\uE749", FontSize = 22, Width = 32, Foreground = Kit.Brush(jobs > 0 ? "WarnBrush" : "BrandBrush") },
                    title, detail,
                    Kit.Button("Prueba", () => TestAsync(name)),
                    Kit.Button("Vaciar cola", () => ClearAsync(name)),
                    Kit.Button("Predeterminada", () => DefaultAsync(name))));
            }
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo leer: " + ex.Message));
        }
    }

    private async Task RestartSpoolerAsync()
    {
        if (!await Kit.ConfirmAsync(this, "¿Reiniciar la cola de impresión?",
                "Se cancelarán todos los trabajos pendientes.", "Reiniciar"))
        {
            return;
        }

        var (code, output) = await Shell.PowerShellAsync(
            "Stop-Service Spooler -Force; Remove-Item \"$env:SystemRoot\\System32\\spool\\PRINTERS\\*\" -Force -ErrorAction SilentlyContinue; Start-Service Spooler");
        ActivityLog.Write($"Cola de impresión reiniciada (código {code})");
        Notify(code == 0 ? "Cola de impresión reiniciada." : "No se pudo reiniciar: " + output.Trim(), code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        await LoadAsync();
    }

    private async Task TestAsync(string name)
    {
        var (code, output) = await Shell.PowerShellAsync(
            $"$p = Get-CimInstance Win32_Printer | Where-Object {{ $_.Name -eq {Shell.PsQuote(name)} }}; Invoke-CimMethod -InputObject $p -MethodName PrintTestPage | Out-Null");
        ActivityLog.Write($"Página de prueba en {name} (código {code})");
        Notify(code == 0 ? $"Página de prueba enviada a {name}." : "No se pudo enviar: " + output.Trim(), code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private async Task ClearAsync(string name)
    {
        var (code, output) = await Shell.PowerShellAsync(
            $"Get-PrintJob -PrinterName {Shell.PsQuote(name)} | Remove-PrintJob");
        ActivityLog.Write($"Cola vaciada en {name} (código {code})");
        Notify(code == 0 ? $"Se quitaron los trabajos pendientes de {name}." : "No se pudo vaciar: " + output.Trim(), code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        await LoadAsync();
    }

    private async Task DefaultAsync(string name)
    {
        var (code, output) = await Shell.PowerShellAsync(
            $"$p = Get-CimInstance Win32_Printer | Where-Object {{ $_.Name -eq {Shell.PsQuote(name)} }}; Invoke-CimMethod -InputObject $p -MethodName SetDefaultPrinter | Out-Null");
        ActivityLog.Write($"Impresora predeterminada: {name} (código {code})");
        Notify(code == 0 ? $"{name} es ahora la impresora predeterminada." : "No se pudo cambiar: " + output.Trim(),
            code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);

        await LoadAsync();
    }
}
