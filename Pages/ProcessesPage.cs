using System.Diagnostics;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Programas que más memoria usan y puertos abiertos, agrupados por programa y con su icono.</summary>
public sealed partial class ProcessesPage : ModulePage
{
    // Cerrarlos tira Windows abajo: no se ofrece el botón.
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "dwm", "fontdrvhost",
        "Memory Compression", "MsMpEng", "AsistenteWindows", "sihost", "ctfmon", "RuntimeBroker", "SearchHost", "StartMenuExperienceHost",
    };

    private const string PortsScript = """
        $r = @(Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Sort-Object LocalPort | ForEach-Object {
          @{ port = [int]$_.LocalPort; address = "$($_.LocalAddress)"; pid = [int]$_.OwningProcess } })
        @{ ports = @($r) }
        """;

    private sealed class Group
    {
        public string Name { get; set; } = "";
        public string ProcessName { get; init; } = "";
        public string Path { get; init; } = "";
        public List<int> Pids { get; } = [];
        public long Memory { get; set; }
        public bool Locked => Protected.Contains(ProcessName) || Pids.All(p => p <= 4);
    }

    private sealed record Listener(int Port, string Address, int Pid);

    private readonly TextBox _search = new() { PlaceholderText = "Buscar por nombre o puerto…", Width = 340, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly SelectorBar _tabs = new();
    private readonly TextBlock _summary = Kit.Muted("");
    private readonly StackPanel _list = new() { Spacing = 8 };
    private List<Group> _groups = [];
    private List<Listener> _listeners = [];
    private bool _loaded;

    public ProcessesPage() : base("Procesos y puertos", "Qué programa gasta memoria y qué puertos están abiertos.")
    {
        Actions.Children.Add(Kit.Button("Actualizar", LoadAsync, accent: true));

        _tabs.Items.Add(new SelectorBarItem { Text = "Programas en uso" });
        _tabs.Items.Add(new SelectorBarItem { Text = "Puertos abiertos" });
        _tabs.SelectedItem = _tabs.Items[0];
        _tabs.SelectionChanged += (_, _) => Render();
        _search.TextChanged += (_, _) => Render();

        Body.Children.Add(Kit.Row(_tabs));
        Body.Children.Add(_search);
        Body.Children.Add(_summary);
        Body.Children.Add(_list);
        _ = LoadAsync();
    }

    private bool OnPorts => _tabs.SelectedItem == _tabs.Items[1];

    private async Task LoadAsync()
    {
        _summary.Text = "Leyendo…";
        _groups = await Task.Run(ReadGroups);
        try
        {
            var data = await Shell.QueryAsync(PortsScript);
            _listeners = [.. data.List("ports").Select(p => new Listener(p.Int("port"), p.Str("address"), p.Int("pid")))];
        }
        catch (Exception)
        {
            _listeners = [];
        }

        _loaded = true;
        Render();
    }

    private static List<Group> ReadGroups()
    {
        var map = new Dictionary<string, Group>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                var path = SafePath(process);
                var key = path.Length > 0 ? path : process.ProcessName;
                if (!map.TryGetValue(key, out var group))
                {
                    group = new Group { ProcessName = process.ProcessName, Path = path };
                    map[key] = group;
                }

                group.Pids.Add(process.Id);
                try
                {
                    group.Memory += process.WorkingSet64;
                }
                catch (Exception)
                {
                    // Algunos procesos protegidos no dejan leer su memoria.
                }
            }
        }

        foreach (var group in map.Values)
        {
            group.Name = FriendlyName(group);
        }

        return [.. map.Values.OrderByDescending(g => g.Memory)];
    }

    // «Google Chrome» en lugar de «chrome»: la descripción que el propio programa declara.
    private static string FriendlyName(Group group)
    {
        try
        {
            if (group.Path.Length > 0 && FileVersionInfo.GetVersionInfo(group.Path).FileDescription is { Length: > 0 } text)
            {
                return text.Trim();
            }
        }
        catch (Exception)
        {
            // Se usa el nombre del proceso.
        }

        return group.ProcessName;
    }

    private static string SafePath(Process p)
    {
        try
        {
            return p.MainModule?.FileName ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    private static string Size(long bytes)
        => bytes >= 1L << 30 ? $"{bytes / 1073741824.0:0.0} GB" : $"{bytes / 1048576.0:N0} MB";

    private void Render()
    {
        if (!_loaded)
        {
            return;
        }

        _list.Children.Clear();
        var filter = _search.Text.Trim();
        if (OnPorts)
        {
            RenderPorts(filter);
        }
        else
        {
            RenderPrograms(filter);
        }
    }

    private void RenderPrograms(string filter)
    {
        var matches = _groups.Where(g => filter.Length == 0
                                         || g.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                                         || g.ProcessName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                                         || g.Path.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
        var shown = filter.Length == 0 ? matches.Take(30).ToList() : matches;
        var max = Math.Max(1, _groups.Count == 0 ? 1 : _groups[0].Memory);
        _summary.Text = filter.Length == 0
            ? $"Los {shown.Count} programas que más memoria usan, de {_groups.Count}. Escribe arriba para buscar uno concreto."
            : $"{matches.Count} resultado(s) para «{filter}».";

        foreach (var group in shown)
        {
            var count = group.Pids.Count;
            var detail = Size(group.Memory) + (count > 1 ? $"  ·  {count} procesos" : "") + (group.Path.Length > 0 ? "  ·  " + group.Path : "");
            _list.Children.Add(Entry(group, group.Name, detail, group.Memory * 100.0 / max, null));
        }

        if (shown.Count == 0)
        {
            _list.Children.Add(Kit.Muted("No hay ningún programa con ese nombre."));
        }
    }

    private void RenderPorts(string filter)
    {
        var byPid = _groups.SelectMany(g => g.Pids.Select(pid => (pid, g))).ToDictionary(x => x.pid, x => x.g);
        // Un programa con varios procesos (p. ej. svchost) aparece una sola vez, con todos sus puertos.
        var entries = _listeners
            .GroupBy(l => byPid.TryGetValue(l.Pid, out var g) ? (object)g : l.Pid)
            .Select(g => (Group: g.Key as Group, Pid: g.Key is int pid ? pid : 0, Ports: g.OrderBy(l => l.Port).ToList()))
            .Where(e => filter.Length == 0
                        || (e.Group?.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false)
                        || e.Ports.Any(p => p.Port.ToString().Contains(filter)))
            .OrderBy(e => e.Group?.Name ?? "~")
            .ToList();

        _summary.Text = "Un puerto abierto es un programa esperando conexiones. «Solo este equipo» es seguro; «Visible en la red» puede recibir conexiones de otros equipos.";
        foreach (var (group, pid, ports) in entries)
        {
            var exposed = ports.Any(p => p.Address is not ("127.0.0.1" or "::1"));
            var list = string.Join(", ", ports.Select(p => p.Port).Distinct());
            var scope = exposed ? "Visible en la red" : "Solo este equipo";
            var shell = group ?? new Group { Name = "Sistema (PID " + pid + ")", ProcessName = "System" };
            if (group is null)
            {
                shell.Pids.Add(pid);
            }

            _list.Children.Add(Entry(shell, shell.Name, $"Puertos {list}  ·  {scope}", null, exposed));
        }

        if (entries.Count == 0)
        {
            _list.Children.Add(Kit.Muted("No hay puertos abiertos que coincidan."));
        }
    }

    private Border Entry(Group group, string title, string detail, double? percent, bool? exposed)
    {
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = AppIcon.For(group.Path, 36);
        grid.Children.Add(icon);

        var text = Kit.Stack(3, Kit.Text(title, 15, bold: true), Kit.Muted(detail));
        if (exposed == true)
        {
            ((TextBlock)text.Children[1]).Foreground = Kit.Brush("WarnBrush");
        }

        if (percent is { } value)
        {
            text.Children.Add(new ProgressBar { Value = value, Minimum = 0, Maximum = 100, Height = 4, MinHeight = 4 });
        }

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        UIElement action = group.Locked
            ? Kit.Muted(group.ProcessName == "AsistenteWindows" ? "Esta app" : "Protegido")
            : Kit.Button("Cerrar", () => CloseAsync(group));
        ((FrameworkElement)action).VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn((FrameworkElement)action, 2);
        grid.Children.Add(action);
        return Kit.Card(grid);
    }

    private async Task CloseAsync(Group group)
    {
        var count = group.Pids.Count;
        var warning = count > 1 ? $"Se cerrarán sus {count} procesos" : "Se cerrará";
        if (!await Kit.ConfirmAsync(this, $"¿Cerrar {group.Name}?",
                $"{warning} de inmediato. Se pierde lo que no esté guardado en ese programa.", "Cerrar"))
        {
            return;
        }

        var closed = 0;
        foreach (var pid in group.Pids)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                if (process.ProcessName == group.ProcessName && pid != Environment.ProcessId)
                {
                    process.Kill();
                    closed++;
                }
            }
            catch (Exception)
            {
                // Ya había terminado o Windows no lo permite: se sigue con el resto.
            }
        }

        ActivityLog.Write($"Programa cerrado: {group.Name} ({closed} proceso(s))");
        Notify(closed > 0 ? $"{group.Name} se cerró." : $"No se pudo cerrar {group.Name}.",
            closed > 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
        await LoadAsync();
    }
}
