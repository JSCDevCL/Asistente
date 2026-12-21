using System.Text;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Tareas de mantenimiento automáticas, creadas en el Programador de tareas de Windows.</summary>
public sealed partial class SchedulePage : ModulePage
{
    private sealed record Job(string Name, string Title, string Description, string Command);

    private const string TaskPath = @"\JSCDev\";

    private static readonly Job[] Jobs =
    [
        new("Actualizar programas", "Actualizar todos los programas",
            "Ejecuta winget para actualizar los programas en segundo plano.",
            "winget upgrade --all --silent --disable-interactivity --accept-package-agreements --accept-source-agreements"),
        new("Limpiar temporales", "Limpiar archivos temporales",
            "Borra los temporales con más de 7 días del usuario y de Windows.",
            "$l = (Get-Date).AddDays(-7); foreach ($c in $env:TEMP, \"$env:SystemRoot\\Temp\") { Get-ChildItem $c -Recurse -Force -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -lt $l -and -not $_.PSIsContainer } | Remove-Item -Force -ErrorAction SilentlyContinue }"),
        new("Analisis rapido", "Análisis rápido con Defender",
            "Lanza un análisis rápido de virus.",
            "Start-MpScan -ScanType QuickScan"),
    ];

    private static readonly string[] Days = ["Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"];
    private static readonly string[] DaysEnglish = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    private const string ListScript = """
        $r = @(Get-ScheduledTask -TaskPath '\JSCDev\' -ErrorAction SilentlyContinue | ForEach-Object {
          $i = $_ | Get-ScheduledTaskInfo
          @{ name = "$($_.TaskName)"; state = "$($_.State)"; next = $(if ($i.NextRunTime -and $i.NextRunTime.Year -gt 2000) { $i.NextRunTime.ToString('dd-MM-yyyy HH:mm') } else { '' })
             last = $(if ($i.LastRunTime -and $i.LastRunTime.Year -gt 2000) { $i.LastRunTime.ToString('dd-MM-yyyy HH:mm') } else { '' }); result = [int64]$i.LastTaskResult } })
        @{ tasks = @($r) }
        """;

    private readonly SelectorBar _tabs = new();
    private readonly StackPanel _jobs = new() { Spacing = 12 };
    private readonly StackPanel _all = new() { Spacing = 8 };
    private readonly TextBox _search = new() { PlaceholderText = "Buscar una tarea…", Width = 300 };
    private readonly CheckBox _system = new() { Content = "Incluir las tareas de Windows y Microsoft" };
    private readonly TextBlock _summary = Kit.Muted("");
    private readonly StackPanel _rows = new() { Spacing = 8 };
    private List<System.Text.Json.JsonElement> _tasks = [];
    private bool _tasksLoaded;

    public SchedulePage() : base("Tareas programadas", "Mantenimiento automático y todas las tareas de este equipo.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", ReloadAsync));

        _tabs.Items.Add(new SelectorBarItem { Text = "Mantenimiento automático" });
        _tabs.Items.Add(new SelectorBarItem { Text = "Todas las tareas del equipo" });
        _tabs.SelectedItem = _tabs.Items[0];
        _tabs.SelectionChanged += async (_, _) => await ShowTabAsync();

        _search.TextChanged += (_, _) => RenderTasks();
        _system.Click += async (_, _) => await LoadTasksAsync();
        _all.Children.Add(Kit.Row(_search, _system));
        _all.Children.Add(_summary);
        _all.Children.Add(_rows);
        _all.Visibility = Visibility.Collapsed;

        Body.Children.Add(Kit.Row(_tabs));
        Body.Children.Add(_jobs);
        Body.Children.Add(_all);
        _ = LoadJobsAsync();
    }

    private bool OnAll => _tabs.SelectedItem == _tabs.Items[1];

    private Task ReloadAsync() => OnAll ? LoadTasksAsync() : LoadJobsAsync();

    private async Task ShowTabAsync()
    {
        _jobs.Visibility = OnAll ? Visibility.Collapsed : Visibility.Visible;
        _all.Visibility = OnAll ? Visibility.Visible : Visibility.Collapsed;
        if (OnAll && !_tasksLoaded)
        {
            await LoadTasksAsync();
        }
    }

    private async Task LoadJobsAsync()
    {
        _jobs.Children.Clear();
        _jobs.Children.Add(Kit.Muted("Leyendo las tareas…"));
        System.Text.Json.JsonElement data;
        try
        {
            data = await Shell.QueryAsync(ListScript);
        }
        catch (Exception ex)
        {
            _jobs.Children.Clear();
            _jobs.Children.Add(Kit.Text("No se pudo leer: " + ex.Message));
            return;
        }

        _jobs.Children.Clear();
        _jobs.Children.Add(Kit.Muted("Elige cada cuánto quieres que se haga y pulsa Programar. Se ejecutan en segundo plano, incluso con esta app cerrada, mientras haya una sesión abierta."));
        var existing = data.List("tasks").ToDictionary(t => t.Str("name"));
        foreach (var job in Jobs)
        {
            _jobs.Children.Add(JobCard(job, existing.GetValueOrDefault(job.Name)));
        }
    }

    // ---- Todas las tareas del equipo ----

    private async Task LoadTasksAsync()
    {
        _tasksLoaded = true;
        _summary.Text = "Leyendo las tareas del equipo… (con las de Windows puede tardar unos segundos)";
        _rows.Children.Clear();
        var script = $$"""
            $todas = ${{(_system.IsChecked == true ? "true" : "false")}}
            $t = @(Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $todas -or $_.TaskPath -notlike '\Microsoft\*' })
            $info = @{}
            $t | Get-ScheduledTaskInfo -ErrorAction SilentlyContinue | ForEach-Object { $info["$($_.TaskPath)$($_.TaskName)"] = $_ }
            $r = @($t | ForEach-Object {
              $i = $info["$($_.TaskPath)$($_.TaskName)"]; $a = $_.Actions | Select-Object -First 1
              $args2 = "$($a.Arguments)"; if ($args2.Length -gt 160) { $args2 = $args2.Substring(0, 160) + '…' }
              @{ name = "$($_.TaskName)"; path = "$($_.TaskPath)"; state = "$($_.State)"
                 exe = [Environment]::ExpandEnvironmentVariables("$($a.Execute)").Trim('"'); args = $args2
                 next = $(if ($i -and $i.NextRunTime -and $i.NextRunTime.Year -gt 2000) { $i.NextRunTime.ToString('yyyy-MM-dd HH:mm') } else { '' })
                 last = $(if ($i -and $i.LastRunTime -and $i.LastRunTime.Year -gt 2000) { $i.LastRunTime.ToString('yyyy-MM-dd HH:mm') } else { '' })
                 result = $(if ($i) { [int64]$i.LastTaskResult } else { 0 }) } })
            @{ tasks = @($r) }
            """;
        try
        {
            var data = await Shell.QueryAsync(script);
            _tasks = [.. data.List("tasks")];
        }
        catch (Exception ex)
        {
            _tasks = [];
            _summary.Text = "No se pudieron leer las tareas: " + ex.Message;
            return;
        }

        RenderTasks();
    }

    private static string Display(string stamp)
        => DateTime.TryParse(stamp, out var date) ? date.ToString("dd-MM-yyyy HH:mm") : "";

    private static string ResultText(long code) => code switch
    {
        0 => "terminó bien",
        267008 => "lista",
        267009 => "en ejecución",
        267010 => "deshabilitada",
        267011 => "todavía no se ha ejecutado",
        267014 => "se detuvo antes de terminar",
        _ => $"terminó con error (0x{code:X})",
    };

    private void RenderTasks()
    {
        _rows.Children.Clear();
        var filter = _search.Text.Trim();
        var matches = _tasks.Where(t => filter.Length == 0
                                        || t.Str("name").Contains(filter, StringComparison.OrdinalIgnoreCase)
                                        || t.Str("exe").Contains(filter, StringComparison.OrdinalIgnoreCase)
                                        || t.Str("path").Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.Str("state") == "Disabled" ? 2 : t.Str("next").Length == 0 ? 1 : 0).ThenBy(t => t.Str("next")).ThenBy(t => t.Str("name")).ToList();
        _summary.Text = matches.Count == 0
            ? "No hay tareas con ese nombre."
            : $"{matches.Count} tarea(s), las próximas a ejecutarse primero y las deshabilitadas al final."
              + (_system.IsChecked == true ? "" : " Las de Windows están ocultas: actívalas arriba si las necesitas.");

        foreach (var task in matches.Take(150))
        {
            _rows.Children.Add(TaskRow(task));
        }

        if (matches.Count > 150)
        {
            _rows.Children.Add(Kit.Muted($"Se muestran las primeras 150. Usa el buscador para encontrar el resto."));
        }
    }

    private Border TaskRow(System.Text.Json.JsonElement task)
    {
        var name = task.Str("name");
        var path = task.Str("path");
        var state = task.Str("state");
        var disabled = state == "Disabled";
        var running = state == "Running";
        var system = path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase);

        var (stateText, brush) = disabled ? ("Deshabilitada", "MutedBrush") : running ? ("En ejecución", "BrandBrush") : ("Habilitada", "OkBrush");
        var when = new List<string>();
        if (!disabled && Display(task.Str("next")) is { Length: > 0 } next)
        {
            when.Add("Próxima: " + next);
        }

        if (Display(task.Str("last")) is { Length: > 0 } last)
        {
            when.Add($"Última: {last} ({ResultText(task.Int64("result"))})");
        }

        var command = task.Str("exe") + (task.Str("args").Length > 0 ? " " + task.Str("args") : "");
        var detail = Kit.Muted(string.Join("  ·  ", when.Count > 0 ? when : ["Sin ejecuciones registradas"]));
        var commandText = Kit.Muted(task.Str("exe").Length > 0 ? "Ejecuta: " + command : "Tarea interna de Windows o de un programa");
        commandText.TextTrimming = TextTrimming.CharacterEllipsis;
        commandText.MaxLines = 1;
        ToolTipService.SetToolTip(commandText, command);

        var header = Kit.Row(Kit.Text(name, 15, bold: true), Kit.Text(stateText, 12, brush));
        header.VerticalAlignment = VerticalAlignment.Center;
        var folder = Kit.Muted(path.Length > 1 ? "Carpeta " + path : "Carpeta principal");

        var text = Kit.Stack(2, header, folder, detail, commandText);
        var buttons = new List<UIElement>
        {
            Kit.Button("Ejecutar", () => ActAsync(path, name, "Start-ScheduledTask", $"«{name}» se está ejecutando.")),
            Kit.Button(disabled ? "Habilitar" : "Deshabilitar",
                () => ActAsync(path, name, disabled ? "Enable-ScheduledTask" : "Disable-ScheduledTask",
                    disabled ? $"«{name}» habilitada." : $"«{name}» deshabilitada. No volverá a ejecutarse hasta que la habilites."))
        };
        if (!system)
        {
            buttons.Add(Kit.Button("Eliminar", () => DeleteAsync(path, name)));
        }

        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(AppIcon.For(task.Str("exe"), 36, "\uE787"));
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        var row = Kit.Row([.. buttons]);
        row.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(row, 2);
        grid.Children.Add(row);
        var card = Kit.Card(grid);
        card.Opacity = disabled ? 0.65 : 1;
        return card;
    }

    private async Task ActAsync(string path, string name, string cmdlet, string done)
    {
        var (code, output) = await Shell.PowerShellAsync(
            $"{cmdlet} -TaskPath {Shell.PsQuote(path)} -TaskName {Shell.PsQuote(name)} -ErrorAction Stop");
        ActivityLog.Write($"Tarea «{path}{name}»: {cmdlet} (código {code})");
        if (code == 0)
        {
            Notify(done);
            await LoadTasksAsync();
        }
        else
        {
            Notify("No se pudo: " + output.Trim(), InfoBarSeverity.Error);
        }
    }

    private async Task DeleteAsync(string path, string name)
    {
        if (!await Kit.ConfirmAsync(this, "¿Eliminar la tarea?",
                $"{path}{name}\n\nDejará de ejecutarse y no se puede deshacer. Si solo quieres pausarla, usa «Deshabilitar».", "Eliminar"))
        {
            return;
        }

        await ActAsync(path, name, "Unregister-ScheduledTask -Confirm:$false", $"«{name}» eliminada.");
    }

    // ---- Mantenimiento automático de JSCDev ----

    private Border JobCard(Job job, System.Text.Json.JsonElement scheduled)
    {
        var frequency = new ComboBox { Width = 150 };
        frequency.Items.Add("Cada día");
        frequency.Items.Add("Cada semana");
        frequency.SelectedIndex = 1;
        var day = new ComboBox { Width = 130 };
        foreach (var d in Days)
        {
            day.Items.Add(d);
        }

        day.SelectedIndex = 0;
        frequency.SelectionChanged += (_, _) => day.Visibility = frequency.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        var time = new TimePicker { Time = new TimeSpan(22, 0, 0), ClockIdentifier = "24HourClock", MinuteIncrement = 5 };
        var at = Kit.Muted("a las");
        at.VerticalAlignment = VerticalAlignment.Center;

        var isScheduled = scheduled.ValueKind == System.Text.Json.JsonValueKind.Object;
        var status = isScheduled
            ? $"Programada ({scheduled.Str("state")}). Próxima ejecución: {(scheduled.Str("next").Length > 0 ? scheduled.Str("next") : "sin fecha")}"
              + (scheduled.Str("last").Length > 0 ? $"  ·  última: {scheduled.Str("last")}" : "")
            : "No programada";
        var buttons = Kit.Row(
            Kit.Button(isScheduled ? "Reprogramar" : "Programar",
                () => ScheduleAsync(job, frequency.SelectedIndex == 0, day.SelectedIndex, time.Time), accent: !isScheduled),
            Kit.Button("Ejecutar ahora", () => RunNowAsync(job)));
        if (isScheduled)
        {
            buttons.Children.Add(Kit.Button("Quitar", () => RemoveAsync(job)));
        }

        return Kit.Card(Kit.Stack(10,
            Kit.Text(job.Title, 16, bold: true),
            Kit.Muted(job.Description),
            Kit.Text(status, 13, isScheduled ? "OkBrush" : "MutedBrush"),
            Kit.Row(frequency, day, at, time),
            buttons));
    }

    private async Task ScheduleAsync(Job job, bool daily, int dayIndex, TimeSpan time)
    {
        // El comando va codificado: así no hay problemas de comillas dentro del Programador de tareas.
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(job.Command));
        var at = $"{time.Hours:00}:{time.Minutes:00}";
        var trigger = daily
            ? $"New-ScheduledTaskTrigger -Daily -At '{at}'"
            : $"New-ScheduledTaskTrigger -Weekly -DaysOfWeek {DaysEnglish[dayIndex]} -At '{at}'";
        var script = $$"""
            $accion = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument '-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -EncodedCommand {{encoded}}'
            $trigger = {{trigger}}
            $usuario = "$env:USERDOMAIN\$env:USERNAME"
            $principal = New-ScheduledTaskPrincipal -UserId $usuario -LogonType Interactive -RunLevel Highest
            $ajustes = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
            Register-ScheduledTask -TaskName {{Shell.PsQuote(job.Name)}} -TaskPath '{{TaskPath}}' -Action $accion -Trigger $trigger -Principal $principal -Settings $ajustes -Force | Out-Null
            """;
        var (code, output) = await Shell.PowerShellAsync(script);
        ActivityLog.Write($"Tarea programada «{job.Name}» ({at}, {(daily ? "diaria" : DaysEnglish[dayIndex])}) código {code}");
        if (code != 0)
        {
            Notify("No se pudo programar: " + output.Trim(), InfoBarSeverity.Error);
            return;
        }

        Notify($"«{job.Title}» programada: {(daily ? "cada día" : "cada " + Days[dayIndex].ToLowerInvariant())} a las {at}.");
        await LoadJobsAsync();
    }

    private async Task RunNowAsync(Job job)
    {
        var (code, output) = await Shell.PowerShellAsync(
            $"$t = Get-ScheduledTask -TaskPath '{TaskPath}' -TaskName {Shell.PsQuote(job.Name)} -ErrorAction SilentlyContinue; if ($t) {{ $t | Start-ScheduledTask }} else {{ exit 3 }}");
        if (code == 3)
        {
            // Sin tarea creada: se ejecuta el comando una vez, sin programarlo.
            if (!await Kit.ConfirmAsync(this, "¿Ejecutar ahora?", job.Description + "\n\nSe ejecutará una vez en segundo plano.", "Ejecutar"))
            {
                return;
            }

            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(job.Command));
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe",
                $"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -EncodedCommand {encoded}") { UseShellExecute = false, CreateNoWindow = true });
            ActivityLog.Write($"Tarea «{job.Name}» ejecutada una vez");
            Notify($"«{job.Title}» se está ejecutando en segundo plano.");
            return;
        }

        ActivityLog.Write($"Tarea «{job.Name}» iniciada (código {code})");
        Notify(code == 0 ? $"«{job.Title}» se está ejecutando en segundo plano." : "No se pudo iniciar: " + output.Trim(),
            code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private async Task RemoveAsync(Job job)
    {
        if (!await Kit.ConfirmAsync(this, "¿Quitar la tarea?", job.Title, "Quitar"))
        {
            return;
        }

        await Shell.PowerShellAsync($"Unregister-ScheduledTask -TaskPath '{TaskPath}' -TaskName {Shell.PsQuote(job.Name)} -Confirm:$false");
        ActivityLog.Write($"Tarea programada «{job.Name}» quitada");
        Notify($"«{job.Title}» ya no está programada.");
        await LoadJobsAsync();
    }
}
