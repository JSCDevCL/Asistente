using System.Text;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Dispositivos con problemas, controladores antiguos y copia de seguridad de los drivers.</summary>
public sealed partial class DriversPage : ModulePage
{
    private const string Script = """
        $mal = @(Get-CimInstance Win32_PnPEntity | Where-Object { $_.ConfigManagerErrorCode -ne 0 } |
          ForEach-Object { @{ name = "$($_.Name)"; code = [int]$_.ConfigManagerErrorCode; cls = "$($_.PNPClass)" } })
        $clases = 'DISPLAY', 'NET', 'MEDIA', 'BLUETOOTH', 'HDC', 'SCSIADAPTER', 'USB', 'SYSTEM', 'BIOMETRIC', 'CAMERA', 'IMAGE'
        $drv = @(Get-CimInstance Win32_PnPSignedDriver | Where-Object { $_.DeviceName -and $_.DriverDate -and $_.DriverProviderName -notmatch 'Microsoft' -and $_.Manufacturer -notmatch '^\(Standard|Microsoft' -and $clases -contains $_.DeviceClass } |
          Sort-Object DriverDate | Select-Object -First 45 |
          ForEach-Object { @{ name = "$($_.DeviceName)"; version = "$($_.DriverVersion)"; date = $_.DriverDate.ToString('dd-MM-yyyy'); years = [math]::Round(((Get-Date) - $_.DriverDate).TotalDays / 365, 1); maker = "$($_.Manufacturer)"; cls = "$($_.DeviceClass)" } })
        @{ problems = @($mal); drivers = @($drv) }
        """;

    private static readonly Dictionary<int, string> ErrorCodes = new()
    {
        [1] = "Mal configurado", [3] = "Controlador dañado o falta memoria", [10] = "No puede iniciar",
        [12] = "Conflicto de recursos", [14] = "Necesita reiniciar", [18] = "Hay que reinstalar el controlador",
        [19] = "Registro dañado", [21] = "Windows lo está quitando", [22] = "Deshabilitado", [24] = "No presente o con fallos",
        [28] = "Sin controlador instalado", [29] = "Deshabilitado por el firmware", [31] = "No funciona bien",
        [32] = "Servicio deshabilitado", [33] = "Sin recursos", [37] = "El controlador no pudo iniciar", [39] = "Controlador dañado",
        [43] = "El dispositivo reportó un problema", [45] = "Dispositivo desconectado", [48] = "Bloqueado por seguridad",
        [52] = "Sin firma digital válida",
    };

    private string _report = "";

    public DriversPage() : base("Controladores (drivers)", "Dispositivos con fallos, drivers antiguos y copia de seguridad.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));
        Actions.Children.Add(Portapapeles.Button("Copiar para IA", () => Portapapeles.WithPrompt(_report)));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy("Leyendo dispositivos y controladores…");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();
            var report = new StringBuilder();
            report.AppendLine($"Equipo {Vendor.Model} / placa {Vendor.Board}, Windows {Environment.OSVersion.Version}");

            Body.Children.Add(Kit.ActionCard("Copia de seguridad de los drivers",
                "Exporta todos los controladores instalados a una carpeta del Escritorio, para reinstalarlos sin internet.",
                Kit.Button("Respaldar", BackupAsync)));
            Body.Children.Add(Kit.ActionCard("Administrador de dispositivos", "Abre la herramienta de Windows para actualizar o revertir un driver.",
                Kit.Button("Abrir", () => Shell.Open("devmgmt.msc")),
                Kit.Button("Buscar cambios", () => Shell.RunAsAdmin("pnputil /scan-devices"))));

            AddProblems(data, report);
            AddDrivers(data, report);
            _report = report.ToString();
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo leer: " + ex.Message));
        }
    }

    private void Section(string title)
    {
        var text = Kit.Text(title, 18, bold: true);
        text.Margin = new Thickness(0, 12, 0, 0);
        Body.Children.Add(text);
    }

    private void AddProblems(System.Text.Json.JsonElement data, StringBuilder report)
    {
        Section("Dispositivos con problemas");
        report.AppendLine().AppendLine("Dispositivos con problemas:");
        var problems = data.List("problems").ToList();
        if (problems.Count == 0)
        {
            Body.Children.Add(Kit.Card(Kit.Row(
                new FontIcon { Glyph = "\uE73E", FontSize = 20, Foreground = Kit.Brush("OkBrush") },
                Kit.Text("Todos los dispositivos funcionan correctamente."))));
            report.AppendLine("- Ninguno");
            return;
        }

        foreach (var p in problems)
        {
            var code = p.Int("code");
            var meaning = ErrorCodes.TryGetValue(code, out var text) ? text : "Error desconocido";
            Body.Children.Add(Kit.ActionCard(
                new FontIcon { Glyph = "\uE7BA", FontSize = 20, Foreground = Kit.Brush("WarnBrush"), Width = 32 },
                p.Str("name").Length > 0 ? p.Str("name") : "Dispositivo desconocido",
                $"Código {code}: {meaning}" + (p.Str("cls").Length > 0 ? $"  ·  {p.Str("cls")}" : "")));
            report.AppendLine($"- {p.Str("name")} (código {code}: {meaning})");
        }
    }

    private void AddDrivers(System.Text.Json.JsonElement data, StringBuilder report)
    {
        Section("Controladores de fabricantes (los más antiguos primero)");
        report.AppendLine().AppendLine("Drivers de fabricantes, del más antiguo al más nuevo:");
        Body.Children.Add(Kit.Muted("Con aviso los de más de 3 años. Un driver antiguo no siempre es un problema: actualízalo si el dispositivo falla."));
        foreach (var d in data.List("drivers"))
        {
            var years = d.TryGetProperty("years", out var y) ? y.GetDouble() : 0;
            var old = years >= 3;
            Body.Children.Add(Kit.ActionCard(
                new FontIcon { Glyph = old ? "\uE7BA" : "\uE73E", FontSize = 18, Width = 32, Foreground = Kit.Brush(old ? "WarnBrush" : "OkBrush") },
                d.Str("name"),
                $"{d.Str("maker")}  ·  versión {d.Str("version")}  ·  {d.Str("date")}  ({years:0.#} años)"));
            report.AppendLine($"- {d.Str("name")} [{d.Str("cls")}] {d.Str("maker")} v{d.Str("version")} {d.Str("date")}");
        }
    }

    private async Task BackupAsync()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            $"Drivers-{Environment.MachineName}-{DateTime.Now:yyyyMMdd}");
        if (await Kit.ConfirmAsync(this, "¿Respaldar los drivers?",
                $"Se exportarán a:\n{folder}\n\nPuede tardar unos minutos y ocupar varios cientos de MB.", "Respaldar"))
        {
            Directory.CreateDirectory(folder);
            Shell.RunAsAdmin($"pnputil /export-driver * \"{folder}\"");
        }
    }
}
