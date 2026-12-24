using System.Text.Json;
using System.Text.RegularExpressions;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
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
    private readonly TextBox _filter = new() { PlaceholderText = "Filtrar la lista", Width = 260 };
    private readonly TextBlock _progress = Kit.Muted("");
    private readonly Button _stop;
    private bool _cancel;
    private const int MaxShown = 50;
    private readonly TextBox _program = new() { PlaceholderText = "Programa, p. ej. Java", Width = 260 };
    private readonly StackPanel _results = new() { Spacing = 2 };
    private Dictionary<string, (ComputerInfo Info, DateTime Taken)> _known = new(StringComparer.OrdinalIgnoreCase);

    public RemotePage() : base("Equipos remotos", "Consulta y administra otros PC de tu red.")
    {
        Body.Children.Add(Kit.Muted("Usa tu cuenta de Windows: necesitas ser administrador del otro equipo y que permita la administración remota (WinRM/WMI y el recurso compartido C$). En equipos fuera del dominio puede requerir configuración previa."));
        Actions.Children.Add(Kit.Button("Traer del dominio", ImportAsync));
        Actions.Children.Add(Kit.Button("Inventario a CSV", InventoryAsync, accent: true));
        _stop = Kit.Button("Detener", () => { _cancel = true; });
        _stop.Visibility = Visibility.Collapsed;
        Actions.Children.Add(_stop);
        Body.Children.Add(Kit.Row(_name, Kit.Button("Añadir", AddAsync), _filter, Kit.Button("Vaciar lista", ClearAsync)));
        _filter.TextChanged += (_, _) => Render();
        Body.Children.Add(Kit.Row(_program, Kit.Button("Buscar programa", FindProgram), Kit.Button("Ver cambios", ShowChanges)));
        Body.Children.Add(_progress);
        Body.Children.Add(_results);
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

    // Lo que se ve (y lo que entra en el inventario) es lo que coincide con el filtro.
    private List<string> Filtered()
        => [.. _computers.Where(c => c.Contains(_filter.Text.Trim(), StringComparison.OrdinalIgnoreCase))];

    private void FindProgram()
    {
        var text = _program.Text.Trim();
        if (text.Length < 2)
        {
            Notify("Escribe al menos dos letras del programa.", InfoBarSeverity.Warning);
            return;
        }
        var hits = InventoryStore.FindProgram(text);
        ShowResults(hits.Count == 0
                ? $"Ningún equipo inventariado tiene «{text}». La búsqueda usa los inventarios guardados."
                : $"{hits.Select(h => h.Computer).Distinct().Count()} equipos con «{text}»:",
            hits.Select(h => $"{h.Computer}  ·  {h.Name} {h.Version}  ·  visto el {h.Taken:dd-MM-yyyy}"));
    }

    private void ShowChanges()
    {
        var changes = InventoryStore.Changes();
        if (changes.Count == 0)
        {
            ShowResults("No hay cambios. Para comparar hacen falta dos inventarios del mismo equipo.", []);
            return;
        }
        var path = InventoryStore.ExportChanges(changes);
        ShowResults($"{changes.Count} cambios desde el inventario anterior. Guardados en {path}",
            changes.Select(c => $"{c.Computer}  ·  {c.Change}"));
    }

    private void ShowResults(string title, IEnumerable<string> lines)
    {
        const int limit = 100;
        var all = lines.ToList();
        _results.Children.Clear();
        _results.Children.Add(Kit.Text(title, 14, bold: true));
        foreach (var line in all.Take(limit))
        {
            var block = Kit.Muted(line);
            block.IsTextSelectionEnabled = true;
            _results.Children.Add(block);
        }
        if (all.Count > limit)
        {
            _results.Children.Add(Kit.Muted($"… y {all.Count - limit} más."));
        }
    }

    private async Task WakeAsync(string computer)
    {
        if (!_known.TryGetValue(computer, out var known) || await WakeOnLan.SendAsync(known.Info.Mac) == 0)
        {
            Notify($"No se conoce la dirección MAC de {computer}: inventaríalo primero con el equipo encendido.", InfoBarSeverity.Warning);
            return;
        }
        ActivityLog.Write("Encendido por red enviado a " + computer);
        Notify($"Señal enviada a {computer}. Solo funciona en la misma red y con «Wake-on-LAN» activado en su BIOS.", InfoBarSeverity.Informational);
    }

    private async Task ImportAsync()
    {
        _progress.Text = "Buscando equipos en el dominio…";
        try
        {
            var found = await RemoteInventory.DomainComputersAsync();
            var added = found.Where(n => IsValid(n) && !_computers.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
            _computers.AddRange(added);
            Save();
            Render();
            ActivityLog.Write($"Equipos traídos del dominio: {added.Count} nuevos de {found.Count}");
            Notify($"El dominio tiene {found.Count} equipos; se añadieron {added.Count}.");
        }
        finally
        {
            _progress.Text = "";
        }
    }

    private async Task ClearAsync()
    {
        if (_computers.Count == 0 || !await Kit.ConfirmAsync(this, "¿Vaciar la lista?",
                $"Se quitarán los {_computers.Count} equipos de esta lista. No cambia nada en ellos ni en el dominio.", "Vaciar"))
        {
            return;
        }
        _computers.Clear();
        Save();
        Render();
    }

    private async Task InventoryAsync()
    {
        var targets = Filtered();
        if (targets.Count == 0)
        {
            Notify("No hay equipos que consultar.", InfoBarSeverity.Warning);
            return;
        }
        if (!await Kit.ConfirmAsync(this, $"¿Inventariar {targets.Count} equipos?",
                "Se leerán sus datos y programas instalados, sin cambiar nada. Puede tardar varios minutos."
                + Environment.NewLine + Environment.NewLine
                + "Consultar muchos equipos desde un PC puede generar alertas de seguridad: confirma que tienes autorización.", "Empezar"))
        {
            return;
        }

        _cancel = false;
        _stop.Visibility = Visibility.Visible;
        var done = 0;
        using var slots = new SemaphoreSlim(6);
        try
        {
            var results = await Task.WhenAll(targets.Select(async computer =>
            {
                await slots.WaitAsync();
                try
                {
                    if (_cancel)
                    {
                        return null;
                    }
                    var info = await RemoteInventory.ReadAsync(computer);
                    _progress.Text = $"Consultados {++done} de {targets.Count}…";
                    return info;
                }
                finally
                {
                    slots.Release();
                }
            }));

            var read = results.OfType<ComputerInfo>().ToList();
            if (read.Count == 0)
            {
                return;
            }
            var folder = RemoteInventory.Export(read);
            var failed = read.Count(c => c.Error.Length > 0);
            ActivityLog.Write($"Inventario de {read.Count} equipos, {failed} sin respuesta");
            _progress.Text = $"Inventario guardado: {read.Count - failed} correctos y {failed} con error (el motivo está en equipos.csv).";
            Shell.Open(folder);
            Render();
        }
        finally
        {
            _stop.Visibility = Visibility.Collapsed;
        }
    }

    private void Render()
    {
        _list.Children.Clear();
        _known = InventoryStore.Latest();
        if (_computers.Count == 0)
        {
            _list.Children.Add(Kit.Muted("Añade el primer equipo para empezar."));
        }

        var matches = Filtered();
        if (matches.Count > MaxShown)
        {
            _list.Children.Add(Kit.Muted($"Se muestran {MaxShown} de {matches.Count} equipos. Usa el filtro para encontrar otro."));
        }

        foreach (var computer in matches.Take(MaxShown))
        {
            var status = Kit.Muted("Sin consultar");
            status.IsTextSelectionEnabled = true;
            var card = Kit.Card(Kit.Stack(10,
                Kit.Text(computer, 16, bold: true),
                status,
                Kit.Row(
                    Kit.Button("Consultar", () => QueryAsync(computer, status), accent: true),
                    Kit.Button("Encender", () => WakeAsync(computer)),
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
