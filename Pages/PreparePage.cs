using System.Text;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Encadena lo que ya está configurado en cada pantalla de despliegue y deja el dominio para el final.</summary>
public sealed partial class PreparePage : ModulePage
{
    private readonly CheckBox _resources = new();
    private readonly CheckBox _icons = new();
    private readonly CheckBox _java = new();
    private readonly CheckBox _edge = new();
    private readonly CheckBox _kit = new();
    private readonly CheckBox _join = new();
    private readonly TextBox _name = new() { Header = "Nombre que tendrá el equipo", Width = 320, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly StackPanel _log = new() { Spacing = 4 };
    private readonly Button _run;

    private DeploymentProfile _profile = new();
    private string _serial = "";
    private string? _joinBlocked = "Leyendo el equipo…";
    private bool _busy;
    private bool _joined;

    public PreparePage() : base("Preparar este equipo", "Todo el despliegue en un solo paso, con lo ya guardado en cada pantalla.")
    {
        _run = Kit.Button("Preparar equipo", RunAsync, accent: true);
        Actions.Children.Add(_run);
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));

        Body.Children.Add(Kit.Card(Kit.Stack(6, _resources, _icons, _java, _edge, _kit, _join, _name)));
        Body.Children.Add(Kit.Muted("Configura cada paso en su pantalla y guarda la lista; aquí solo se ejecuta. La unión al dominio va al final."));
        Body.Children.Add(_log);
        _join.Checked += (_, _) => _name.Visibility = Visibility.Visible;
        _join.Unchecked += (_, _) => _name.Visibility = Visibility.Collapsed;
        _name.Visibility = Visibility.Collapsed;
        _ = LoadAsync();
    }

    private static void Set(CheckBox box, string text, string? blocked)
    {
        box.Content = blocked is null ? text : $"{text}  ({blocked})";
        box.IsEnabled = blocked is null;
        box.IsChecked = blocked is null;
    }

    private async Task LoadAsync()
    {
        if (_busy)
        {
            return;
        }
        _run.IsEnabled = false;
        var resources = NetworkResources.Load();
        Set(_resources, $"Impresoras y unidades: {resources.Printers.Count} y {resources.Drives.Count}",
            resources.Printers.Count + resources.Drives.Count == 0 ? "nada guardado" : null);

        var icons = 0;
        try
        {
            icons = (await Preparation.SelectedIconsAsync()).Count;
        }
        catch (Exception ex)
        {
            ActivityLog.Write("No se pudieron leer los iconos: " + ex.Message);
        }
        Set(_icons, $"Iconos para todos los usuarios: {icons}", icons == 0 ? "no hay accesos" : null);

        var java = JavaSetup.Load();
        Set(_java, $"Configurar Java: {java.Sites.Count} sitios" + (java.DisableUpdates ? " y apagar sus actualizaciones" : ""),
            JavaSetup.Installed().Count == 0 ? "Java 8 no está instalado"
            : !JavaSetup.HasProfile || (java.Sites.Count == 0 && !java.DisableUpdates) ? "nada guardado" : null);

        var edge = EdgeIeMode.Load();
        Set(_edge, $"Edge en modo IE: {edge.Sites.Count} sitios", edge.Sites.Count == 0 ? "nada guardado" : null);

        _profile = DomainJoin.Load();
        var ids = KitPage.ProfileIds(_profile.Kit);
        Set(_kit, $"Instalar el kit «{_profile.Kit}»: {ids.Count} programas",
            ids.Count == 0 ? "elige un kit en «Unir a un dominio»" : null);

        try
        {
            var (serial, domain) = await DomainJoin.MachineAsync();
            _serial = serial;
            _joinBlocked = _profile.Domain.Length == 0 || _profile.User.Length == 0 ? "faltan datos en «Unir a un dominio»"
                : DomainJoin.IsHomeEdition ? "Windows Home no puede unirse"
                : domain.Length > 0 ? $"ya está en «{domain}»"
                : null;
        }
        catch (Exception ex)
        {
            _joinBlocked = "no se pudo leer el equipo: " + ex.Message;
        }
        Set(_join, $"Unir al dominio «{_profile.Domain}»", _joinBlocked);
        _name.Text = _profile.NameMode switch
        {
            "correlativo" => DomainJoin.Correlative(_profile.Prefix, _profile.Next, _profile.Digits),
            "lista" => DomainJoin.NameFromList(_serial) ?? "",
            _ => "",
        };
        _run.IsEnabled = true;
    }

    private async Task RunAsync()
    {
        if (_busy)
        {
            return;
        }
        if (!Shell.IsElevated)
        {
            Notify("Se necesita abrir la app como administrador.", InfoBarSeverity.Warning);
            return;
        }
        var chosen = new[] { _resources, _icons, _java, _edge, _kit, _join }.Where(b => b.IsChecked == true).ToList();
        if (chosen.Count == 0)
        {
            Notify("Marca al menos un paso.", InfoBarSeverity.Warning);
            return;
        }

        var name = _name.Text.Trim();
        var join = _join.IsChecked == true && !_joined;
        if (join && DomainJoin.NameError(name) is { } nameError)
        {
            Notify(nameError, InfoBarSeverity.Warning);
            return;
        }

        // Todo se pide antes de empezar, para poder dejar el equipo trabajando solo.
        var password = new PasswordBox { Header = $"Contraseña de {DomainJoin.FullUser(_profile.User, _profile.Domain)}" };
        var summary = string.Join(Environment.NewLine, chosen.Select(b => "• " + b.Content))
                      + (join ? $"{Environment.NewLine}{Environment.NewLine}Nombre del equipo: {name}" : "");
        var content = Kit.Stack(12, Kit.Text(summary));
        if (join)
        {
            content.Children.Add(password);
            content.Children.Add(Kit.Muted("No se guarda en ningún archivo."));
        }
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = "¿Preparar este equipo?",
            Content = content,
            PrimaryButtonText = "Preparar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }
        var secret = password.Password;
        password.Password = "";
        if (join && secret.Length == 0)
        {
            Notify("Falta la contraseña para unir al dominio.", InfoBarSeverity.Warning);
            return;
        }

        _busy = true;
        _log.Children.Clear();
        var results = new List<StepResult>();
        var status = Kit.Muted("");
        var ring = new ProgressRing { IsActive = true, Width = 16, Height = 16 };
        var working = Kit.Row(ring, status);
        _log.Children.Add(working);
        try
        {
            async Task Step(CheckBox box, string label, Func<Task<StepResult>> action)
            {
                if (box.IsChecked != true)
                {
                    return;
                }
                status.Text = label + "…";
                StepResult result;
                try
                {
                    result = await action();
                }
                catch (Exception ex)
                {
                    result = new(label, false, ex.Message);
                }
                results.Add(result);
                _log.Children.Insert(_log.Children.Count - 1,
                    Kit.Text($"{(result.Ok ? "✔" : "✖")} {result.Step}: {result.Detail}", 14, result.Ok ? "OkBrush" : "WarnBrush"));
            }

            await Step(_resources, "Impresoras y unidades", Preparation.ResourcesAsync);
            await Step(_icons, "Iconos", Preparation.IconsAsync);
            await Step(_java, "Java", () => Task.FromResult(Preparation.Java()));
            await Step(_edge, "Edge en modo IE", () => Task.FromResult(Preparation.Edge()));
            await Step(_kit, "Kit de programas",
                () => Preparation.KitAsync(KitPage.ProfileIds(_profile.Kit), text => status.Text = text));

            var restart = false;
            if (join)
            {
                await Step(_join, "Unión al dominio", async () =>
                {
                    var (_, joined) = await DomainJoin.RunAsync(_profile, name, _serial, secret, text => status.Text = text);
                    restart = _joined = joined.Joined;
                    return new("Unión al dominio", joined.Joined && joined.Renamed,
                        joined.Joined && joined.Renamed ? $"{_profile.Domain} como {name}" : joined.Error);
                });
            }
            secret = "";

            working.Visibility = Visibility.Collapsed;
            var failed = results.Count(r => !r.Ok);
            ActivityLog.Write($"Equipo preparado: {results.Count - failed} pasos correctos, {failed} con error");
            SaveReport(results);
            _log.Children.Add(Kit.Text(failed == 0 ? "Equipo preparado." : $"Terminó con {failed} paso(s) por revisar.", 15, bold: true));
            if (restart && await Kit.ConfirmAsync(this, "Hay que reiniciar", "El equipo quedó unido al dominio.", "Reiniciar ahora", "Más tarde"))
            {
                Shell.Open(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 5");
            }
        }
        finally
        {
            working.Visibility = Visibility.Collapsed;
            _busy = false;
        }
    }

    private static void SaveReport(List<StepResult> results)
    {
        var path = Path.Combine(ActivityLog.Folder, "preparaciones.csv");
        Directory.CreateDirectory(ActivityLog.Folder);
        if (!File.Exists(path))
        {
            File.WriteAllText(path, "fecha;equipo;paso;resultado;detalle" + Environment.NewLine, new UTF8Encoding(true));
        }
        var date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        File.AppendAllLines(path, results.Select(r =>
            RemoteInventory.Line(date, Environment.MachineName, r.Step, r.Ok ? "correcto" : "error", r.Detail)));
    }
}
