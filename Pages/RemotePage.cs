using System.Text.Json;
using System.Text.RegularExpressions;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>
/// Consulta y acciones simples sobre otros equipos de la red, con la cuenta de Windows de quien usa la app.
/// No ejecuta comandos libres: solo las acciones de esta pantalla.
/// </summary>
public sealed partial class RemotePage : ModulePage
{
    private static string File_ => Path.Combine(ActivityLog.Folder, "equipos.json");

    private readonly TextBox _name = new() { PlaceholderText = "Nombre o IP del equipo", Width = 260 };
    private readonly StackPanel _list = new() { Spacing = 8 };
    private List<string> _computers = [];

    public RemotePage() : base("Equipos remotos", "Consulta y administra otros PC de tu red.")
    {
        Body.Children.Add(Kit.Muted("Usa tu cuenta de Windows: necesitas ser administrador del otro equipo y que permita la administración remota (WinRM/WMI y el recurso compartido C$). En equipos fuera del dominio puede requerir configuración previa."));
        Body.Children.Add(Kit.Row(_name, Kit.Button("Añadir", AddAsync)));
        Body.Children.Add(_list);
        try
        {
            _computers = File.Exists(File_) ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(File_)) ?? [] : [];
        }
        catch (JsonException)
        {
            _computers = [];
        }

        Render();
    }

    private static bool IsValid(string name) => Regex.IsMatch(name, @"^[A-Za-z0-9][A-Za-z0-9._-]{0,62}$");

    private void Save()
    {
        Directory.CreateDirectory(ActivityLog.Folder);
        File.WriteAllText(File_, JsonSerializer.Serialize(_computers));
    }

    private async Task AddAsync()
    {
        var name = _name.Text.Trim();
        if (!IsValid(name))
        {
            Notify("Nombre no válido: usa solo letras, números, puntos y guiones (por ejemplo PC-VENTAS o 192.168.1.20).", InfoBarSeverity.Warning);
            return;
        }

        if (!_computers.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            _computers.Add(name);
            Save();
            Render();
        }

        _name.Text = "";
    }

    private void Render()
    {
        _list.Children.Clear();
        if (_computers.Count == 0)
        {
            _list.Children.Add(Kit.Muted("Añade el primer equipo para empezar."));
        }

        foreach (var computer in _computers)
        {
            var status = Kit.Muted("Sin consultar");
            status.IsTextSelectionEnabled = true;
            var card = Kit.Card(Kit.Stack(10,
                Kit.Text(computer, 16, bold: true),
                status,
                Kit.Row(
                    Kit.Button("Consultar", () => QueryAsync(computer, status), accent: true),
                    Kit.Button("Asistencia remota", () => { Shell.Open("msra.exe", "/offerra " + computer); ActivityLog.Write("Asistencia remota a " + computer); }),
                    Kit.Button("Carpeta C$", () => Shell.Open("explorer.exe", $"\\\\{computer}\\c$")),
                    Kit.Button("Reiniciar", () => RebootAsync(computer)),
                    Kit.Button("Cancelar reinicio", () => CancelRebootAsync(computer)),
                    Kit.Button("Quitar", () =>
                    {
                        _computers.Remove(computer);
                        Save();
                        Render();
                    }))));
            _list.Children.Add(card);
        }
    }

    private async Task QueryAsync(string computer, TextBlock status)
    {
        status.Text = "Consultando…";
        var script = $$"""
            $c = {{Shell.PsQuote(computer)}}
            if (-not (Test-Connection -ComputerName $c -Count 1 -Quiet)) { @{ ok = $false; text = 'No responde al ping.' }; return }
            try {
              $o = @{ ComputerName = $c; OperationTimeoutSec = 15; ErrorAction = 'Stop' }
              $os = Get-CimInstance Win32_OperatingSystem @o; $cs = Get-CimInstance Win32_ComputerSystem @o
              $d = Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='C:'" @o
              $up = (Get-Date) - $os.LastBootUpTime
              @{ ok = $true; text = "$($os.Caption) $($os.Version)`n$($cs.Manufacturer) $($cs.Model)`nUsuario: $(if ($cs.UserName) { $cs.UserName } else { 'nadie con sesión' })`nEncendido hace $($up.Days) d $($up.Hours) h`nC: $([math]::Round($d.FreeSpace / 1GB)) GB libres de $([math]::Round($d.Size / 1GB)) GB`nRAM: $([math]::Round($cs.TotalPhysicalMemory / 1GB)) GB" }
            } catch { @{ ok = $false; text = "Responde al ping pero no permitió consultar: $($_.Exception.Message)" } }
            """;
        try
        {
            var data = await Shell.QueryAsync(script);
            status.Text = data.Str("text");
            ActivityLog.Write($"Consulta remota a {computer}");
        }
        catch (Exception ex)
        {
            status.Text = "No se pudo consultar: " + ex.Message;
        }
    }

    private async Task RebootAsync(string computer)
    {
        if (!await Kit.ConfirmAsync(this, $"¿Reiniciar {computer}?",
                "Se avisará al usuario y el equipo se reiniciará en 60 segundos. Puedes cancelarlo con «Cancelar reinicio».", "Reiniciar"))
        {
            return;
        }

        var (code, output) = await Shell.RunAsync(Path.Combine(Environment.SystemDirectory, "shutdown.exe"),
            "/r", "/m", "\\\\" + computer, "/t", "60", "/c", "El equipo se reiniciará por mantenimiento (JSCDev Asistente).");
        ActivityLog.Write($"Reinicio remoto de {computer} (código {code})");
        Notify(code == 0 ? $"{computer} se reiniciará en 60 segundos." : "No se pudo: " + output.Trim(), code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private async Task CancelRebootAsync(string computer)
    {
        var (code, output) = await Shell.RunAsync(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/a", "/m", "\\\\" + computer);
        ActivityLog.Write($"Reinicio remoto cancelado en {computer} (código {code})");
        Notify(code == 0 ? $"Reinicio de {computer} cancelado." : "No se pudo cancelar: " + output.Trim(), code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }
}
