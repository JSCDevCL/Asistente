using System.Text;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Actualizaciones de Windows: pendientes, historial y reparación del servicio.</summary>
public sealed partial class WinUpdatePage : ModulePage
{
    private const string Script = """
        $r = @{ pending = @(); history = @(); error = ''; reboot = $false }
        $r.reboot = (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired') -or (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending')
        try {
          $s = New-Object -ComObject Microsoft.Update.Session
          $q = $s.CreateUpdateSearcher()
          $r.pending = @($q.Search('IsInstalled=0 and IsHidden=0').Updates | ForEach-Object { @{ title = "$($_.Title)"; kb = ($_.KBArticleIDs -join ', '); mb = [int]($_.MaxDownloadSize / 1MB) } })
          $n = $q.GetTotalHistoryCount()
          $r.history = @($q.QueryHistory(0, [Math]::Min($n, 40)) | Where-Object { $_.Title } | ForEach-Object {
            @{ title = "$($_.Title)"; date = $_.Date.ToLocalTime().ToString('dd-MM-yyyy HH:mm'); result = [int]$_.ResultCode; code = ('0x{0:X8}' -f [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]$_.HResult), 0)) } })
        } catch { $r.error = $_.Exception.Message }
        $r
        """;

    private string _report = "";

    public WinUpdatePage() : base("Windows Update", "Actualizaciones pendientes, historial y reparación.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));
        Actions.Children.Add(Portapapeles.Button("Copiar para IA", () => Portapapeles.WithPrompt(_report)));
        _ = LoadAsync();
    }

    private void Section(string title)
    {
        var text = Kit.Text(title, 18, bold: true);
        text.Margin = new Thickness(0, 12, 0, 0);
        Body.Children.Add(text);
    }

    private async Task LoadAsync()
    {
        Busy("Consultando a Windows Update… (puede tardar un minuto)");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();
            var report = new StringBuilder($"Windows {Environment.OSVersion.Version}\n");

            Body.Children.Add(Kit.ActionCard("Instalar actualizaciones", "Abre Windows Update para buscar e instalar lo pendiente.",
                Kit.Button("Abrir Windows Update", () => Shell.Open("ms-settings:windowsupdate")),
                Kit.Button("Buscar ahora", () => Shell.Open("UsoClient.exe", "StartScan"))));
            Body.Children.Add(Kit.ActionCard("Reparar Windows Update",
                "Cuando se queda atascado o falla siempre. Reinicia sus servicios y renombra sus carpetas de caché.",
                Kit.Button("Reparar", RepairAsync)));

            if (data.Flag("reboot"))
            {
                Body.Children.Add(Kit.Card(Kit.Row(new FontIcon { Glyph = "\uE7BA", FontSize = 20, Foreground = Kit.Brush("WarnBrush") },
                    Kit.Text("Hay un reinicio pendiente para terminar de instalar actualizaciones."))));
                report.AppendLine("Reinicio pendiente: sí");
            }

            if (data.Str("error").Length > 0)
            {
                Body.Children.Add(Kit.Text("Windows Update no respondió: " + data.Str("error")));
                report.AppendLine("Error al consultar: " + data.Str("error"));
            }

            Section("Pendientes");
            report.AppendLine("\nActualizaciones pendientes:");
            var pending = data.List("pending").ToList();
            if (pending.Count == 0)
            {
                Body.Children.Add(Kit.Muted("No hay actualizaciones pendientes."));
                report.AppendLine("- Ninguna");
            }

            foreach (var u in pending)
            {
                Body.Children.Add(Kit.ActionCard(u.Str("title"), $"{(u.Str("kb").Length > 0 ? "KB" + u.Str("kb") + "  ·  " : "")}{u.Int("mb")} MB"));
                report.AppendLine($"- {u.Str("title")}");
            }

            Section("Historial reciente");
            report.AppendLine("\nHistorial (resultado: 2 correcto, 3 con errores, 4 fallido, 5 cancelado):");
            foreach (var h in data.List("history"))
            {
                var result = h.Int("result");
                var (glyph, brush, text) = result switch
                {
                    2 => ("\uE73E", "OkBrush", "Instalada"),
                    3 => ("\uE7BA", "WarnBrush", "Con errores"),
                    4 => ("\uE711", "WarnBrush", "Falló"),
                    5 => ("\uE711", "MutedBrush", "Cancelada"),
                    _ => ("\uE946", "MutedBrush", "En curso o sin resultado"),
                };
                var detail = $"{h.Str("date")}  ·  {text}" + (result is 3 or 4 ? $"  ·  código {h.Str("code")}" : "");
                Body.Children.Add(Kit.ActionCard(
                    new FontIcon { Glyph = glyph, FontSize = 18, Width = 32, Foreground = Kit.Brush(brush) }, h.Str("title"), detail));
                report.AppendLine($"- {h.Str("date")} {text} {h.Str("code")} {h.Str("title")}");
            }

            _report = report.ToString();
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo leer: " + ex.Message));
        }
    }

    private async Task RepairAsync()
    {
        if (await Kit.ConfirmAsync(this, "¿Reparar Windows Update?",
                "Se detienen los servicios de actualización, se renombran las carpetas SoftwareDistribution y catroot2 (quedan como .old) y se vuelven a iniciar. Puede tardar un par de minutos.",
                "Reparar"))
        {
            Shell.RunAsAdmin("net stop wuauserv & net stop bits & net stop cryptsvc & net stop msiserver"
                             + " & ren %systemroot%\\SoftwareDistribution SoftwareDistribution.old"
                             + " & ren %systemroot%\\System32\\catroot2 catroot2.old"
                             + " & net start cryptsvc & net start bits & net start msiserver & net start wuauserv");
        }
    }
}
