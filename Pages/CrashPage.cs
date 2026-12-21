using System.Text;
using System.Text.RegularExpressions;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Apagados inesperados y pantallazos azules de los últimos 90 días.</summary>
public sealed partial class CrashPage : ModulePage
{
    private const string Script = """
        $ev = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; Id = 41, 1001, 6008; StartTime = (Get-Date).AddDays(-90) } -ErrorAction SilentlyContinue |
          Where-Object { $_.Id -ne 1001 -or $_.ProviderName -match 'WER-SystemErrorReporting|BugCheck' } | Select-Object -First 40 | ForEach-Object {
            $bug = ''
            if ($_.Id -eq 41) { try { $b = [int64]$_.Properties[0].Value; if ($b -ne 0) { $bug = ('0x{0:X8}' -f $b) } } catch { } }
            $m = ("$($_.Message)" -replace '\s+', ' ').Trim(); if ($m.Length -gt 450) { $m = $m.Substring(0, 450) + '…' }
            @{ time = $_.TimeCreated.ToString('dd-MM-yyyy HH:mm'); id = [int]$_.Id; source = "$($_.ProviderName)"; bug = $bug; message = $m }
          })
        $dumps = @(Get-ChildItem "$env:SystemRoot\Minidump" -Filter *.dmp -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 15 |
          ForEach-Object { @{ name = $_.Name; time = $_.LastWriteTime.ToString('dd-MM-yyyy HH:mm'); kb = [int]($_.Length / 1KB) } })
        @{ events = @($ev); dumps = @($dumps); full = (Test-Path "$env:SystemRoot\MEMORY.DMP") }
        """;

    // Los códigos de pantallazo azul más frecuentes, en lenguaje de soporte.
    private static readonly Dictionary<string, string> BugChecks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["0x0000000A"] = "IRQL_NOT_LESS_OR_EQUAL: un controlador accedió a memoria que no debía",
        ["0x0000001A"] = "MEMORY_MANAGEMENT: problema de memoria (RAM defectuosa o controlador)",
        ["0x0000001E"] = "KMODE_EXCEPTION_NOT_HANDLED: error de un controlador o servicio del sistema",
        ["0x0000003B"] = "SYSTEM_SERVICE_EXCEPTION: fallo de un controlador, a menudo de vídeo o antivirus",
        ["0x00000050"] = "PAGE_FAULT_IN_NONPAGED_AREA: memoria no válida (RAM, disco o controlador)",
        ["0x0000007E"] = "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED: un controlador falló",
        ["0x0000009F"] = "DRIVER_POWER_STATE_FAILURE: un controlador no respondió al suspender o reanudar",
        ["0x000000C2"] = "BAD_POOL_CALLER: un controlador usó mal la memoria",
        ["0x000000D1"] = "DRIVER_IRQL_NOT_LESS_OR_EQUAL: controlador defectuoso (red y vídeo son los habituales)",
        ["0x000000EF"] = "CRITICAL_PROCESS_DIED: murió un proceso esencial de Windows",
        ["0x000000F4"] = "CRITICAL_OBJECT_TERMINATION: un proceso o disco crítico se perdió",
        ["0x00000101"] = "CLOCK_WATCHDOG_TIMEOUT: un núcleo del procesador no respondió",
        ["0x00000109"] = "CRITICAL_STRUCTURE_CORRUPTION: se alteró una estructura del sistema",
        ["0x00000116"] = "VIDEO_TDR_FAILURE: la tarjeta gráfica dejó de responder",
        ["0x00000117"] = "VIDEO_TDR_TIMEOUT_DETECTED: la tarjeta gráfica tardó demasiado en responder",
        ["0x00000119"] = "VIDEO_SCHEDULER_INTERNAL_ERROR: error interno del controlador de vídeo",
        ["0x00000124"] = "WHEA_UNCORRECTABLE_ERROR: error de hardware (procesador, RAM, placa o temperatura)",
        ["0x00000133"] = "DPC_WATCHDOG_VIOLATION: un controlador tardó demasiado (a menudo SSD o red)",
        ["0x00000139"] = "KERNEL_SECURITY_CHECK_FAILURE: se detectó corrupción en el sistema",
        ["0x00000154"] = "UNEXPECTED_STORE_EXCEPTION: fallo del almacenamiento (SSD o controlador)",
    };

    private string _summary = "";

    public CrashPage() : base("Fallos y pantallazos azules", "Apagados inesperados y BSOD de los últimos 90 días.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));
        Actions.Children.Add(Portapapeles.Button("Copiar para IA", () => Portapapeles.WithPrompt(_summary)));
        _ = LoadAsync();
    }

    private static string Kind(int id) => id switch
    {
        41 => "Reinicio sin apagado limpio",
        1001 => "Pantallazo azul",
        6008 => "Cierre inesperado",
        _ => "Evento",
    };

    private async Task LoadAsync()
    {
        Busy("Buscando fallos en el registro del sistema…");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();
            var events = data.List("events").ToList();
            var report = new StringBuilder();
            report.AppendLine($"Windows {Environment.OSVersion.Version}, equipo {Vendor.Model} / placa {Vendor.Board}, BIOS {Vendor.BiosVersion}");
            report.AppendLine($"Fallos del sistema en los últimos 90 días: {events.Count}");

            Body.Children.Add(Kit.Muted(events.Count == 0
                ? "No hay apagados inesperados ni pantallazos azules registrados. Buena señal."
                : $"{events.Count} eventos, del más reciente al más antiguo. Los cierres sin energía (corte de luz) no tienen código de error."));

            foreach (var e in events)
            {
                var code = e.Str("bug");
                if (code.Length == 0)
                {
                    code = Regex.Match(e.Str("message"), @"0x[0-9A-Fa-f]{8}").Value;
                }

                var meaning = code.Length > 0 && BugChecks.TryGetValue(code, out var known) ? known : "";
                var title = $"{e.Str("time")}  ·  {Kind(e.Int("id"))}" + (code.Length > 0 ? $"  ·  {code}" : "");
                var detail = (meaning.Length > 0 ? meaning + "\n" : "") + e.Str("message");
                var line = $"[{e.Str("time")}] {Kind(e.Int("id"))} ({e.Str("source")} {e.Int("id")}) {code} {meaning} {e.Str("message")}";
                report.AppendLine(line);

                var text = Kit.Text(detail, 13);
                text.IsTextSelectionEnabled = true;
                var one = Portapapeles.Button("Copiar para IA", () => Portapapeles.WithPrompt(line), small: true);
                Body.Children.Add(Kit.Card(Kit.Stack(6, Kit.Text(title, 14, bold: true), text, one)));
            }

            var dumps = data.List("dumps").ToList();
            if (dumps.Count > 0 || data.Flag("full"))
            {
                Body.Children.Add(Kit.Text("Volcados de memoria guardados", 16, bold: true));
                report.AppendLine().AppendLine("Volcados de memoria: " + string.Join(", ", dumps.Select(d => $"{d.Str("name")} ({d.Str("time")})")));
                var files = string.Join("\n", dumps.Select(d => $"{d.Str("time")}  ·  {d.Str("name")}  ·  {d.Int("kb")} KB"));
                if (data.Flag("full"))
                {
                    files += (files.Length > 0 ? "\n" : "") + @"MEMORY.DMP completo en C:\Windows";
                }

                Body.Children.Add(Kit.ActionCard("Volcados (.dmp)", files + "\nSirven para analizarlos con WinDbg o enviarlos a soporte.",
                    Kit.Button("Abrir carpeta", () => Shell.Open("explorer.exe",
                        Directory.Exists(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")!, "Minidump"))
                            ? Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")!, "Minidump")
                            : Environment.GetEnvironmentVariable("SystemRoot")!))));
            }

            _summary = report.ToString();
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo leer el registro: " + ex.Message));
        }
    }
}
