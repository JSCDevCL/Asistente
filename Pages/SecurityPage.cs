using System.Text;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Revisión de seguridad básica. Solo lee; las acciones son análisis y actualización de firmas.</summary>
public sealed partial class SecurityPage : ModulePage
{
    // Cada comprobación: nombre, estado (ok, aviso, info) y detalle.
    private const string Script = """
        $r = New-Object System.Collections.ArrayList
        function Add-Check($n, $s, $d) { [void]$r.Add(@{ name = $n; state = $s; detail = "$d" }) }
        try {
          $d = Get-MpComputerStatus -ErrorAction Stop
          Add-Check 'Antivirus de Microsoft Defender' $(if ($d.AntivirusEnabled) {'ok'} else {'aviso'}) $(if ($d.AntivirusEnabled) {'Activo'} else {'Desactivado'})
          Add-Check 'Protección en tiempo real' $(if ($d.RealTimeProtectionEnabled) {'ok'} else {'aviso'}) $(if ($d.RealTimeProtectionEnabled) {'Activada'} else {'Desactivada'})
          Add-Check 'Firmas de virus' $(if ($d.AntivirusSignatureAge -le 3) {'ok'} else {'aviso'}) "Actualizadas hace $($d.AntivirusSignatureAge) día(s), versión $($d.AntivirusSignatureVersion)"
          Add-Check 'Último análisis rápido' $(if ($d.QuickScanAge -le 7) {'ok'} else {'aviso'}) $(if ($d.QuickScanAge -ge 0 -and $d.QuickScanAge -lt 3650) { "Hace $($d.QuickScanAge) día(s)" } else { 'Nunca' })
        } catch { Add-Check 'Microsoft Defender' 'info' 'No disponible: puede haber otro antivirus instalado.' }
        try { Get-NetFirewallProfile -ErrorAction Stop | ForEach-Object { Add-Check "Firewall: perfil $($_.Name)" $(if ($_.Enabled) {'ok'} else {'aviso'}) $(if ($_.Enabled) {'Activado'} else {'Desactivado'}) } } catch { Add-Check 'Firewall' 'info' 'No se pudo leer.' }
        try { $b = Get-BitLockerVolume -MountPoint $env:SystemDrive -ErrorAction Stop; Add-Check 'Cifrado BitLocker (unidad del sistema)' $(if ($b.ProtectionStatus -eq 'On') {'ok'} else {'info'}) $(if ($b.ProtectionStatus -eq 'On') {'Protegida'} else {'Sin cifrar. Es opcional, pero protege los datos si roban el equipo.'}) } catch { Add-Check 'Cifrado BitLocker' 'info' 'No disponible en esta edición de Windows.' }
        $uac = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' -ErrorAction SilentlyContinue).EnableLUA
        Add-Check 'Control de cuentas (UAC)' $(if ($uac -eq 1) {'ok'} else {'aviso'}) $(if ($uac -eq 1) {'Activado'} else {'Desactivado: los programas pueden cambiar el sistema sin avisar.'})
        try { Add-Check 'Arranque seguro (Secure Boot)' $(if (Confirm-SecureBootUEFI -ErrorAction Stop) {'ok'} else {'aviso'}) $(if (Confirm-SecureBootUEFI) {'Activado'} else {'Desactivado'}) } catch { Add-Check 'Arranque seguro' 'info' 'No compatible o arranque en modo heredado.' }
        try { $t = Get-Tpm -ErrorAction Stop; Add-Check 'TPM' $(if ($t.TpmPresent -and $t.TpmReady) {'ok'} else {'aviso'}) $(if ($t.TpmPresent) { "Presente, listo: $($t.TpmReady)" } else { 'No hay TPM' }) } catch { Add-Check 'TPM' 'info' 'No se pudo leer.' }
        try { $a = @(Get-LocalGroupMember -Group 'Administrators' -ErrorAction Stop | ForEach-Object { $_.Name }); Add-Check 'Cuentas administradoras' $(if ($a.Count -le 2) {'ok'} else {'info'}) ($a -join ', ') } catch { }
        try { $g = Get-LocalUser -Name 'Guest' -ErrorAction Stop; Add-Check 'Cuenta Invitado' $(if (-not $g.Enabled) {'ok'} else {'aviso'}) $(if ($g.Enabled) {'Habilitada'} else {'Deshabilitada'}) } catch { }
        $rdp = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server' -ErrorAction SilentlyContinue).fDenyTSConnections
        Add-Check 'Escritorio remoto (RDP)' $(if ($rdp -eq 1) {'ok'} else {'aviso'}) $(if ($rdp -eq 1) {'Desactivado'} else {'Activado: asegúrate de que lo necesitas y de usar contraseñas fuertes.'})
        try { $s = (Get-SmbServerConfiguration -ErrorAction Stop).EnableSMB1Protocol; Add-Check 'Protocolo SMBv1 (antiguo e inseguro)' $(if (-not $s) {'ok'} else {'aviso'}) $(if ($s) {'Habilitado'} else {'Deshabilitado'}) } catch { }
        @{ checks = @($r) }
        """;

    private string _report = "";

    public SecurityPage() : base("Seguridad", "Revisión básica. Solo lee, no cambia nada.")
    {
        Actions.Children.Add(Kit.Button("Revisar de nuevo", LoadAsync, accent: true));
        Actions.Children.Add(Portapapeles.Button("Copiar para IA", () => Portapapeles.WithPrompt(_report)));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy("Revisando la seguridad del equipo…");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();

            Body.Children.Add(Kit.ActionCard("Mantenimiento de Defender", "Actualiza las firmas o lanza un análisis rápido (tarda unos minutos).",
                Kit.Button("Actualizar firmas", () => RunDefenderAsync("Update-MpSignature", "Firmas actualizadas")),
                Kit.Button("Análisis rápido", () => RunDefenderAsync("Start-MpScan -ScanType QuickScan", "Análisis terminado")),
                Kit.Button("Seguridad de Windows", () => Shell.Open("windowsdefender:"))));

            var report = new StringBuilder($"Windows {Environment.OSVersion.Version}, revisión de seguridad:\n");
            foreach (var check in data.List("checks"))
            {
                var (glyph, brush) = check.Str("state") switch
                {
                    "ok" => ("\uE73E", "OkBrush"),
                    "aviso" => ("\uE7BA", "WarnBrush"),
                    _ => ("\uE946", "MutedBrush"),
                };
                var icon = new FontIcon { Glyph = glyph, FontSize = 20, Foreground = Kit.Brush(brush) };
                var detail = Kit.Muted(check.Str("detail"));
                detail.IsTextSelectionEnabled = true;
                var row = Kit.Row(icon, Kit.Stack(2, Kit.Text(check.Str("name"), 15, bold: true), detail));
                row.Spacing = 16;
                Body.Children.Add(Kit.Card(row));
                report.AppendLine($"- [{check.Str("state")}] {check.Str("name")}: {check.Str("detail")}");
            }

            _report = report.ToString();
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo revisar: " + ex.Message));
        }
    }

    private async Task RunDefenderAsync(string command, string done)
    {
        var (code, output) = await Shell.PowerShellAsync(command);
        ActivityLog.Write($"Defender: {command} (código {code})");
        Notify(code == 0 ? done + "." : "No se pudo completar: " + output.Trim(), code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        await LoadAsync();
    }
}
