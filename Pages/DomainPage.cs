using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Une el equipo a un dominio escribiendo lo menos posible: los datos comunes quedan guardados.</summary>
public sealed partial class DomainPage : ModulePage
{
    private const string NoKit = "Ninguno";

    private readonly DeploymentProfile _profile = DomainJoin.Load();
    private readonly TextBlock _status = Kit.Muted("Leyendo el equipo…");
    private readonly TextBox _domain = Field("Dominio", "empresa.local");
    private readonly TextBox _orgUnit = Field("Unidad organizativa (opcional)", "OU=Equipos,DC=empresa,DC=local");
    private readonly TextBox _dns = Field("Servidor DNS del dominio (opcional)", "192.168.1.10");
    private readonly TextBox _user = Field("Usuario que puede unir equipos", "unir.equipos");
    private readonly ComboBox _kit = new() { Header = "Kit a instalar después de reiniciar", Width = 320 };
    private readonly RadioButtons _mode = new() { Header = "¿Cómo se nombra el equipo?" };
    private readonly TextBox _prefix = Field("Prefijo", "CONT-", 160);
    private readonly NumberBox _next = Number("Número", 1, 0, 99999999);
    private readonly NumberBox _digits = Number("Dígitos", 3, 1, 8);
    private readonly TextBox _name = Field("Nombre que tendrá el equipo", "Código asignado", 320);
    private readonly TextBlock _nameNote = Kit.Muted("");
    private readonly Button _join;
    private StackPanel _correlative = null!;
    private string _serial = "";
    private bool _joined;

    private static readonly string[] Modes = ["manual", "correlativo", "lista"];

    private static TextBox Field(string header, string example, double width = 420)
        => new() { Header = header, PlaceholderText = example, Width = width, HorizontalAlignment = HorizontalAlignment.Left };

    private static NumberBox Number(string header, double value, double minimum, double maximum) => new()
    {
        Header = header,
        Value = value,
        Minimum = minimum,
        Maximum = maximum,
        Width = 130,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
    };

    public DomainPage() : base("Unir a un dominio", "Para preparar varios equipos: los datos comunes se guardan, la contraseña nunca.")
    {
        Actions.Children.Add(Kit.Button("Comprobar dominio", CheckAsync));
        _join = Kit.Button("Unir al dominio", JoinAsync, accent: true);
        _join.IsEnabled = false;
        Actions.Children.Add(_join);

        _domain.Text = _profile.Domain;
        _orgUnit.Text = _profile.OrgUnit;
        _dns.Text = _profile.Dns;
        _user.Text = _profile.User;
        _prefix.Text = _profile.Prefix;
        _next.Value = _profile.Next;
        _digits.Value = _profile.Digits;

        _kit.Items.Add(NoKit);
        foreach (var profile in KitPage.ProfileNames())
        {
            _kit.Items.Add(profile);
        }
        _kit.SelectedItem = _kit.Items.Contains(_profile.Kit) ? _profile.Kit : NoKit;

        _mode.Items.Add("Escribir el nombre");
        _mode.Items.Add("Correlativo");
        _mode.Items.Add("Desde una lista (serie;nombre)");
        _correlative = Kit.Row(_prefix, _next, _digits);
        _correlative.Spacing = 12;

        Body.Children.Add(Kit.Card(Kit.Stack(4, Kit.Text("Este equipo", 15, bold: true), _status)));
        if (!ActivityLog.IsPortable)
        {
            Body.Children.Add(Kit.Muted("Consejo: activa el «Modo portátil» en «Acerca de la app» para llevar estos datos en el pendrive."));
        }
        Body.Children.Add(Kit.Card(Kit.Stack(10, Kit.Text("Datos del dominio", 15, bold: true),
            _domain, _orgUnit, _dns, _user, _kit, Kit.Row(Kit.Button("Guardar datos", SaveData)))));
        Body.Children.Add(Kit.Card(Kit.Stack(10, _mode, _correlative,
            Kit.Row(Kit.Button("Abrir carpeta de la lista", () =>
            {
                Directory.CreateDirectory(ActivityLog.Folder);
                Shell.Open(ActivityLog.Folder);
            }), Kit.Button("Abrir inventario", OpenInventory)),
            _name, _nameNote)));

        _mode.SelectionChanged += (_, _) => Propose();
        _prefix.TextChanged += (_, _) => Propose();
        _next.ValueChanged += (_, _) => Propose();
        _digits.ValueChanged += (_, _) => Propose();
        _name.TextChanged += (_, _) => ValidateName();
        _mode.SelectedIndex = Math.Max(0, Array.IndexOf(Modes, _profile.NameMode));

        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var (serial, domain) = await DomainJoin.MachineAsync();
            _serial = serial;
            var blocked = DomainJoin.IsHomeEdition ? "Esta edición de Windows (Home) no puede unirse a un dominio."
                : domain.Length > 0 ? $"Ya pertenece al dominio «{domain}»."
                : !Shell.IsElevated ? "Se necesita abrir la app como administrador."
                : null;
            _status.Text = $"Nombre actual: {Environment.MachineName}  ·  Serie: {(serial.Length > 0 ? serial : "sin serie propia")}" + Environment.NewLine
                         + (blocked ?? "Está en un grupo de trabajo: se puede unir a un dominio.");
            _join.IsEnabled = blocked is null;
            Propose();
        }
        catch (Exception ex)
        {
            _status.Text = "No se pudo leer el equipo: " + ex.Message;
        }
    }

    // Propone el nombre según el modo; siempre se puede corregir a mano.
    private void Propose()
    {
        var mode = Modes[Math.Max(0, _mode.SelectedIndex)];
        _correlative.Visibility = mode == "correlativo" ? Visibility.Visible : Visibility.Collapsed;
        _name.Text = mode switch
        {
            "correlativo" => DomainJoin.Correlative(_prefix.Text.Trim(), Whole(_next, 1), Whole(_digits, 3)),
            "lista" => DomainJoin.NameFromList(_serial) ?? "",
            _ => "",
        };
        ValidateName();
        if (mode == "lista" && _serial.Length == 0 && !_status.Text.StartsWith("Leyendo"))
        {
            _nameNote.Text = "Este equipo no tiene número de serie propio: escribe el nombre.";
        }
        else if (mode == "lista" && _name.Text.Length == 0 && _serial.Length > 0)
        {
            _nameNote.Text = File.Exists(DomainJoin.ListFile)
                ? $"La serie {_serial} no está en la lista: escribe el nombre."
                : "Falta el archivo lista-equipos.csv en la carpeta de datos, con una línea «serie;nombre» por equipo.";
        }
    }

    private static int Whole(NumberBox box, int fallback) => double.IsNaN(box.Value) ? fallback : (int)box.Value;

    private void ValidateName()
    {
        var name = _name.Text.Trim();
        _nameNote.Text = name.Length == 0 ? "" : DomainJoin.NameError(name) ?? $"Nombre válido: {name}";
    }

    private void Collect()
    {
        _profile.Domain = _domain.Text.Trim();
        _profile.OrgUnit = _orgUnit.Text.Trim();
        _profile.Dns = _dns.Text.Trim();
        _profile.User = _user.Text.Trim();
        _profile.Kit = _kit.SelectedItem as string is { } kit && kit != NoKit ? kit : "";
        _profile.NameMode = Modes[Math.Max(0, _mode.SelectedIndex)];
        _profile.Prefix = _prefix.Text.Trim();
        _profile.Next = Whole(_next, 1);
        _profile.Digits = Whole(_digits, 3);
    }

    private void SaveData()
    {
        Collect();
        DomainJoin.Save(_profile);
        Notify("Datos guardados. La contraseña no se guarda nunca.");
    }

    private void OpenInventory()
    {
        if (File.Exists(DomainJoin.InventoryFile))
        {
            Shell.Open(DomainJoin.InventoryFile);
        }
        else
        {
            Notify("Todavía no hay equipos en el inventario.", InfoBarSeverity.Informational);
        }
    }

    private bool ValidateData()
    {
        Collect();
        if (_profile.Domain.Length == 0 || !_profile.Domain.Contains('.'))
        {
            Notify("Escribe el dominio completo, por ejemplo empresa.local.", InfoBarSeverity.Warning);
            return false;
        }
        if (!DomainJoin.ValidDns(_profile.Dns))
        {
            Notify("El servidor DNS debe ser una dirección IP.", InfoBarSeverity.Warning);
            return false;
        }
        return true;
    }

    private async Task CheckAsync()
    {
        if (!ValidateData())
        {
            return;
        }
        Notify("Buscando el controlador de dominio…", InfoBarSeverity.Informational);
        var found = await DomainJoin.FindControllerAsync(_profile.Domain);
        Notify(found
                ? $"Se encontró un controlador de «{_profile.Domain}»."
                : $"No se encuentra «{_profile.Domain}» con el DNS actual. Revisa el cable y el DNS.",
            found ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private async Task JoinAsync()
    {
        if (_joined)
        {
            Notify("Este equipo ya se unió: falta reiniciarlo.", InfoBarSeverity.Informational);
            return;
        }
        if (!ValidateData())
        {
            return;
        }
        var name = _name.Text.Trim();
        if (DomainJoin.NameError(name) is { } nameError)
        {
            Notify(nameError, InfoBarSeverity.Warning);
            return;
        }
        if (_profile.User.Length == 0)
        {
            Notify("Escribe el usuario que puede unir equipos.", InfoBarSeverity.Warning);
            return;
        }

        var password = await AskPasswordAsync(name);
        if (string.IsNullOrEmpty(password))
        {
            return;
        }

        DomainJoin.Save(_profile);
        _join.IsEnabled = false;
        var dns = DomainJoin.DnsServers(_profile.Dns);
        if (dns.Length > 0)
        {
            await DomainJoin.SetDnsAsync(dns);
        }

        Notify("Buscando el controlador de dominio…", InfoBarSeverity.Informational);
        if (!await DomainJoin.FindControllerAsync(_profile.Domain))
        {
            _join.IsEnabled = true;
            await Kit.MessageAsync(this, "No se encuentra el dominio",
                $"No hay respuesta de «{_profile.Domain}». No se cambió el nombre ni se unió el equipo."
                + (dns.Length > 0 ? " El DNS quedó cambiado: puedes volver al automático en «Hosts y DNS»." : ""));
            return;
        }

        Notify("Uniendo al dominio…", InfoBarSeverity.Informational);
        var result = await DomainJoin.JoinAsync(_profile, name, password);
        if (!result.Joined)
        {
            _join.IsEnabled = true;
            DomainJoin.AddToInventory(name, _serial, _profile.Domain, "Error: " + result.Error);
            await Kit.MessageAsync(this, "No se pudo unir al dominio", result.Error);
            return;
        }

        _joined = true;
        // El correlativo solo avanza cuando el equipo quedó unido.
        if (_profile.NameMode == "correlativo" && result.Renamed
            && name.Equals(DomainJoin.Correlative(_profile.Prefix, _profile.Next, _profile.Digits), StringComparison.OrdinalIgnoreCase))
        {
            _profile.Next++;
            DomainJoin.Save(_profile);
        }
        DomainJoin.AddToInventory(name, _serial, _profile.Domain,
            result.Renamed ? "Unido" : "Unido sin cambiar el nombre: " + result.Error);
        if (_profile.Kit.Length > 0)
        {
            DomainJoin.SavePending(new PendingSetup(result.Renamed ? name : Environment.MachineName, _profile.Kit));
        }

        var summary = result.Renamed
            ? $"El equipo quedó en «{_profile.Domain}» con el nombre {name}."
            : $"El equipo quedó en «{_profile.Domain}», pero no se pudo cambiar el nombre: {result.Error}";
        if (_profile.Kit.Length > 0)
        {
            summary += $" Después de reiniciar, abre la app para instalar el kit «{_profile.Kit}».";
        }
        if (await Kit.ConfirmAsync(this, "Hay que reiniciar", summary, "Reiniciar ahora", "Más tarde"))
        {
            Shell.Open(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 5");
        }
    }

    // La contraseña solo vive en memoria mientras se hace la unión.
    private async Task<string?> AskPasswordAsync(string name)
    {
        var password = new PasswordBox { Header = $"Contraseña de {DomainJoin.FullUser(_profile.User, _profile.Domain)}" };
        var details = $"Dominio: {_profile.Domain}{Environment.NewLine}Nombre del equipo: {name}"
            + (_profile.OrgUnit.Length > 0 ? $"{Environment.NewLine}Unidad: {_profile.OrgUnit}" : "")
            + (_profile.Dns.Length > 0 ? $"{Environment.NewLine}Se cambiará el DNS a {_profile.Dns}" : "");
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = "Unir al dominio",
            Content = Kit.Stack(12, Kit.Text(details), password, Kit.Muted("No se guarda en ningún archivo.")),
            PrimaryButtonText = "Unir",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        var accepted = await dialog.ShowAsync() == ContentDialogResult.Primary;
        var text = accepted ? password.Password : null;
        password.Password = "";
        return text;
    }
}
