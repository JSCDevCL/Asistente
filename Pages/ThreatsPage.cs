using System.Text;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Análisis con Microsoft Defender y limpieza de lo que provoca los avisos falsos de virus.</summary>
public sealed partial class ThreatsPage : ModulePage
{
    private const string ThreatsScript = """
        $other = @(Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct -ErrorAction SilentlyContinue | Where-Object { $_.displayName -notmatch 'Defender' } | ForEach-Object { $_.displayName })
        $names = @{}; try { Get-MpThreat -ErrorAction Stop | ForEach-Object { $names["$($_.ThreatID)"] = @{ name = $_.ThreatName; active = [bool]$_.IsActive } } } catch { }
        $list = @(); try { $list = @(Get-MpThreatDetection -ErrorAction Stop | Sort-Object InitialDetectionTime -Descending | Select-Object -First 30 | ForEach-Object {
          $t = $names["$($_.ThreatID)"]
          @{ name = "$($t.name)"; active = [bool]$t.active; when = "$($_.InitialDetectionTime.ToString('yyyy-MM-dd HH:mm'))"; where = ($_.Resources -join '; ') } }) } catch { }
        $s = $null; try { $s = Get-MpComputerStatus -ErrorAction Stop } catch { }
        @{ other = ($other -join ', '); defender = [bool]($s -and $s.AMServiceEnabled -and $s.AntivirusEnabled); threats = @($list) }
        """;

    /// <summary>Quita lo que suele dejar Defender apagado cuando no hay otro antivirus y lo vuelve a arrancar.</summary>
    private const string EnableScript = """
        $base = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender'
        foreach ($name in 'DisableAntiSpyware','DisableAntiVirus') { Remove-ItemProperty -Path $base -Name $name -ErrorAction SilentlyContinue }
        foreach ($name in 'DisableRealtimeMonitoring','DisableBehaviorMonitoring','DisableOnAccessProtection','DisableIOAVProtection') { Remove-ItemProperty -Path "$base\Real-Time Protection" -Name $name -ErrorAction SilentlyContinue }
        Start-Service WinDefend -ErrorAction SilentlyContinue
        try { Set-MpPreference -DisableRealtimeMonitoring $false -ErrorAction Stop } catch { [Console]::Out.WriteLine($_.Exception.Message); exit 1 }
        """;

    private readonly StackPanel _threats = new() { Spacing = 8 };
    private readonly StackPanel _review = new() { Spacing = 8 };
    private readonly ScanStatus _status;
    private readonly TextBox _path = new() { PlaceholderText = @"Carpeta o unidad, p. ej. E:\", Width = 320 };
    private readonly List<(CheckBox Box, Finding Finding)> _checks = [];
    private readonly StringBuilder _threatReport = new();
    private readonly StringBuilder _reviewReport = new();
    private bool _working;
    private bool _cancelled;
    private string _defenderOff = "";

    public ThreatsPage() : base("Virus y amenazas", "Analiza con Microsoft Defender y limpia los avisos falsos de «tu equipo tiene virus».")
    {
        _status = new ScanStatus(CancelAsync);
        Actions.Children.Add(Kit.Button("Revisar avisos falsos", ReviewAsync, accent: true));
        Actions.Children.Add(Portapapeles.Button("Copiar para IA", () => Portapapeles.WithPrompt(
            $"Windows {Environment.OSVersion.Version}, revisión de amenazas:\n{_threatReport}{_reviewReport}")));

        Body.Children.Add(Kit.Muted("No pulses los avisos sospechosos ni llames a los teléfonos que muestren. Si ya se entregó una contraseña, un pago o acceso remoto, cambia las contraseñas desde otro equipo."));
        Body.Children.Add(Kit.ActionCard("Antivirus de Windows", "Análisis con Microsoft Defender. El completo puede tardar horas.",
            Kit.Button("Actualizar firmas", () => DefenderAsync("Update-MpSignature", "Actualizando firmas…", "Firmas actualizadas")),
            Kit.Button("Análisis rápido", () => DefenderAsync("Start-MpScan -ScanType QuickScan", "Análisis rápido en curso…", "Análisis rápido terminado", "Quick")),
            Kit.Button("Análisis completo", () => DefenderAsync("Start-MpScan -ScanType FullScan", "Análisis completo en curso…", "Análisis completo terminado", "Full")),
            Kit.Button("Análisis sin conexión", OfflineAsync)));
        Body.Children.Add(_status);
        Body.Children.Add(Kit.Row(_path, Kit.Button("Analizar carpeta", ScanPathAsync)));
        Body.Children.Add(_threats);
        Body.Children.Add(_review);
        _ = LoadThreatsAsync();
    }

    /// <param name="kind">«Quick» o «Full» para los análisis que se pueden cancelar y comparar con el anterior.</param>
    private async Task DefenderAsync(string command, string running, string done, string? kind = null)
    {
        if (_working)
        {
            Notify("Espera a que termine lo que está en curso.", InfoBarSeverity.Warning);
            return;
        }
        _working = true;
        _cancelled = false;
        _status.Start(running, canCancel: kind is not null);
        if (kind is not null)
        {
            // Antes de empezar: al arrancar el análisis, Windows ya cambia estos datos.
            await ShowLastDurationAsync(kind);
        }

        var (code, output) = _cancelled
            ? (0, "")
            : await Shell.PowerShellAsync("$ErrorActionPreference='Stop'; try { " + command + " } catch { [Console]::Out.WriteLine($_.Exception.Message); exit 1 }");
        _working = false;
        ActivityLog.Write($"Defender: {command} ({(_cancelled ? "cancelado" : $"código {code}")})");
        if (_cancelled)
        {
            _status.Finish("Análisis cancelado");
        }
        else if (code == 0)
        {
            _status.Finish(done);
        }
        else
        {
            // El motivo se queda en el panel: un aviso de 5 segundos no da tiempo a leerlo.
            var hint = _defenderOff.Length > 0 ? _defenderOff + " Pulsa «Activar Defender» más abajo." : "";
            _status.Finish("No se pudo completar", $"{output.Trim()} {hint}".Trim());
        }
        await LoadThreatsAsync();
    }

    private async Task ShowLastDurationAsync(string kind)
    {
        try
        {
            var data = await Shell.QueryAsync($$"""
                $s = Get-MpComputerStatus
                @{ seconds = if ($s.{{kind}}ScanEndTime -gt $s.{{kind}}ScanStartTime) { [int]($s.{{kind}}ScanEndTime - $s.{{kind}}ScanStartTime).TotalSeconds } else { 0 } }
                """);
            if (data.Int("seconds") is > 0 and var seconds)
            {
                _status.Reference($"Como referencia, el anterior tardó {ScanStatus.Duration(TimeSpan.FromSeconds(seconds))}. Puedes usar otros módulos mientras tanto.");
                return;
            }
        }
        catch (Exception)
        {
            // Es solo orientativo: sin el dato, el análisis sigue igual.
        }
        _status.Reference("Puedes usar otros módulos mientras tanto.");
    }

    private async Task CancelAsync()
    {
        _cancelled = true;
        var tool = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpCmdRun.exe");
        try
        {
            var (code, _) = await Shell.RunAsync(tool, "-Scan", "-Cancel");
            if (code != 0)
            {
                _cancelled = false;
                Notify("Defender no dejó cancelar el análisis.", InfoBarSeverity.Warning);
            }
        }
        catch (Exception ex)
        {
            _cancelled = false;
            Notify("No se pudo cancelar: " + ex.Message, InfoBarSeverity.Error);
        }
    }

    private async Task ScanPathAsync()
    {
        var path = _path.Text.Trim().Trim('"');
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            Notify("Esa carpeta o unidad no existe.", InfoBarSeverity.Warning);
            return;
        }
        await DefenderAsync("Start-MpScan -ScanType CustomScan -ScanPath " + Shell.PsQuote(path), "Analizando " + path + "…", "Análisis de " + path + " terminado");
    }

    private async Task OfflineAsync()
    {
        if (await Kit.ConfirmAsync(this, "¿Reiniciar y analizar sin conexión?",
                "El equipo se reinicia de inmediato y Defender lo analiza antes de entrar a Windows (unos 15 minutos). Guarda todo lo que tengas abierto.", "Reiniciar"))
        {
            await DefenderAsync("Start-MpWDOScan", "Preparando el reinicio…", "El equipo se va a reiniciar");
        }
    }

    private async Task EnableDefenderAsync(string other)
    {
        if (other.Length > 0)
        {
            // Con otro antivirus registrado, Windows no permite forzar Defender: solo el examen periódico.
            if (await Kit.ConfirmAsync(this, "Activar el examen periódico",
                    $"Mientras {other} esté instalado, Windows mantiene Defender apagado y la app no puede forzarlo. " +
                    "Sí se puede usar a la vez para analizar:\n\n" +
                    "1. En Seguridad de Windows, despliega «Opciones de Antivirus de Microsoft Defender».\n" +
                    "2. Activa «Examen periódico».\n" +
                    "3. Vuelve aquí y pulsa «Volver a comprobar».\n\n" +
                    "Si esa opción no aparece, desinstala el otro antivirus: Defender se activa solo.",
                    "Abrir Seguridad de Windows", acceptIsDefault: true))
            {
                Shell.Open("windowsdefender://threat");
            }
            return;
        }

        if (!await Kit.ConfirmAsync(this, "¿Activar Defender?",
                "Se quitan las directivas locales que lo desactivan, se arranca su servicio y se enciende la protección en tiempo real.",
                "Activar", acceptIsDefault: true))
        {
            return;
        }
        var (code, output) = await Shell.PowerShellAsync(EnableScript);
        ActivityLog.Write($"Defender: activar (código {code})");
        await LoadThreatsAsync();
        if (_defenderOff.Length == 0)
        {
            Notify("Defender quedó activado.");
        }
        else
        {
            await Kit.MessageAsync(this, "Defender sigue desactivado",
                (output.Trim() + "\n\nReinicia el equipo y vuelve a comprobar. Si es de un dominio, puede que una directiva lo esté desactivando.").Trim());
        }
    }

    private async Task LoadThreatsAsync()
    {
        try
        {
            var data = await Shell.QueryAsync(ThreatsScript);
            _threats.Children.Clear();
            _threatReport.Clear();
            var other = data.Str("other");
            var on = data.Flag("defender");
            _defenderOff = on ? ""
                : other.Length > 0 ? $"Defender está desactivado porque este equipo usa {other}."
                : "Defender está desactivado en este equipo.";
            if (!on)
            {
                _threats.Children.Add(Kit.Card(Kit.Stack(8,
                    Kit.Text(_defenderOff + " «Revisar avisos falsos» sí funciona.", brush: "WarnBrush"),
                    Kit.Row(Kit.Button("Activar Defender", () => EnableDefenderAsync(other), accent: true),
                        Kit.Button("Volver a comprobar", LoadThreatsAsync)))));
            }
            else if (other.Length > 0)
            {
                _threats.Children.Add(Kit.Text($"Este equipo tiene otro antivirus ({other}): analiza y limpia con él.", brush: "WarnBrush"));
            }

            var threats = data.List("threats").ToList();
            if (threats.Count == 0)
            {
                _threats.Children.Add(Kit.Muted("Defender no tiene amenazas detectadas."));
                return;
            }

            _threats.Children.Add(Kit.Row(Kit.Text("Amenazas detectadas por Defender", 16, bold: true),
                Kit.Button("Eliminar amenazas", () => DefenderAsync("Remove-MpThreat", "Eliminando…", "Amenazas eliminadas"))));
            foreach (var threat in threats)
            {
                var title = $"{threat.Str("name")} · {(threat.Flag("active") ? "ACTIVA" : "resuelta")} · {threat.Str("when")}";
                var detail = Kit.Muted(threat.Str("where"));
                detail.IsTextSelectionEnabled = true;
                _threats.Children.Add(Kit.Card(Kit.Stack(2, Kit.Text(title, 14, threat.Flag("active") ? "WarnBrush" : null, bold: true), detail)));
                _threatReport.AppendLine($"- Amenaza: {title} · {threat.Str("where")}");
            }
        }
        catch (Exception ex)
        {
            _threats.Children.Clear();
            _threats.Children.Add(Kit.Muted("No se pudo consultar Defender: " + ex.Message));
        }
    }

    private async Task ReviewAsync()
    {
        _review.Children.Clear();
        _checks.Clear();
        _reviewReport.Clear();
        _review.Children.Add(Kit.Row(new ProgressRing { IsActive = true, Width = 20, Height = 20 }, Kit.Muted("Revisando navegadores y arranques…")));

        var found = await Task.Run(ThreatScan.ScanBrowsers);
        found.AddRange(await ThreatScan.ScanSystemAsync());

        _review.Children.Clear();
        _review.Children.Add(Kit.Muted("Son indicios, no un veredicto: marca solo lo que no reconozcas. Nada viene marcado."));
        _review.Children.Add(Kit.Row(Kit.Button("Quitar lo marcado", RemoveAsync)));
        string[] groups = [ThreatScan.Notifications, ThreatScan.Extensions, ThreatScan.Pages, ThreatScan.Startup, ThreatScan.Shortcuts, ThreatScan.Settings];
        foreach (var group in groups)
        {
            var items = found.Where(f => f.Group == group).ToList();
            var list = Kit.Stack(6, Kit.Text($"{group} ({items.Count})", 15, bold: true));
            _reviewReport.AppendLine($"\n{group}:");
            if (group == ThreatScan.Extensions && items.Count > 0)
            {
                list.Children.Add(Kit.Muted("Para quitar una, abre edge://extensions o chrome://extensions en ese navegador."));
            }
            if (group == ThreatScan.Pages && items.Count > 0)
            {
                list.Children.Add(Kit.Muted("Se cambian en la configuración del navegador («Al iniciar» y «Buscador»)."));
            }
            if (items.Count == 0)
            {
                list.Children.Add(Kit.Muted("Nada que revisar."));
            }

            foreach (var item in items)
            {
                var text = Kit.Stack(0, Kit.Text(item.Title), Kit.Muted(item.Detail));
                if (item.Fix == ThreatFix.None)
                {
                    list.Children.Add(text);
                }
                else
                {
                    var box = new CheckBox { Content = text };
                    _checks.Add((box, item));
                    list.Children.Add(box);
                }
                _reviewReport.AppendLine($"- {item.Title} · {item.Detail}");
            }
            _review.Children.Add(Kit.Card(list));
        }
        ActivityLog.Write($"Virus y amenazas: revisión con {found.Count} elementos");
    }

    private async Task RemoveAsync()
    {
        var chosen = _checks.Where(c => c.Box.IsChecked == true).Select(c => c.Finding).ToList();
        if (chosen.Count == 0)
        {
            Notify("Marca primero lo que quieras quitar.", InfoBarSeverity.Warning);
            return;
        }
        if (!await Kit.ConfirmAsync(this, $"¿Quitar {chosen.Count} elementos?",
                string.Join(Environment.NewLine, chosen.Select(c => c.Title)) +
                "\n\nLas tareas solo se desactivan. Todo queda anotado en amenazas-quitadas.json.", "Quitar"))
        {
            return;
        }

        var open = ThreatScan.OpenBrowsers(chosen);
        if (open.Count > 0)
        {
            if (!await Kit.ConfirmAsync(this, "Hay que cerrar " + string.Join(" y ", open),
                    "Se cierran todas sus ventanas, también las de otros usuarios. Guarda lo que estés escribiendo.", "Cerrar y quitar"))
            {
                return;
            }
            await ThreatScan.CloseBrowsersAsync(open);
        }

        var errors = await ThreatScan.RemoveAsync(chosen);
        await ReviewAsync();
        if (errors.Count > 0)
        {
            await Kit.MessageAsync(this, "Algunos no se pudieron quitar", string.Join(Environment.NewLine, errors));
        }
        else
        {
            Notify("Se quitaron los elementos marcados.");
        }
    }
}
