using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Copia al escritorio los accesos directos que se traen preparados en el pendrive.</summary>
public sealed partial class IconsPage : ModulePage
{
    private readonly ComboBox _target = new() { Header = "Copiar al escritorio de", Width = 360 };
    private readonly TextBox _source = new()
    {
        Header = "Carpeta de origen (vacío: la carpeta «iconos» del programa)",
        PlaceholderText = @"\\servidor\compartido\iconos",
        Width = 520,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
    private readonly Button _connect;
    private readonly StackPanel _list = new() { Spacing = 8 };
    private readonly TextBlock _summary = Kit.Muted("");
    private readonly List<(CheckBox Box, SavedShortcut Shortcut)> _rows = [];
    private readonly List<Desktop> _desktops = UserShortcuts.Desktops();

    public IconsPage() : base("Iconos para usuarios", "Copia al escritorio los accesos directos que traes preparados.")
    {
        Actions.Children.Add(Kit.Button("Copiar marcados", CopyAsync, accent: true));

        foreach (var desktop in _desktops)
        {
            _target.Items.Add(desktop.Label);
        }
        _target.SelectedIndex = 0;

        _source.Text = UserShortcuts.Folder == UserShortcuts.LocalFolder ? "" : UserShortcuts.Folder;
        _connect = Kit.Button("Conectar con usuario", ConnectAsync);
        _connect.Visibility = Visibility.Collapsed;

        Body.Children.Add(Kit.Card(Kit.Stack(10,
            _source,
            Kit.Row(Kit.Button("Usar esta carpeta", UseSourceAsync), _connect),
            _target,
            Kit.Row(
                Kit.Button("Tomar del escritorio", ImportAsync),
                Kit.Button("Abrir carpeta de iconos", () =>
                {
                    UserShortcuts.EnsureFolder();
                    Shell.Open(UserShortcuts.Folder);
                }),
                Kit.Button("Actualizar lista", LoadAsync),
                Kit.Button("Marcar todos", () => CheckAll(true)),
                Kit.Button("Ninguno", () => CheckAll(false))),
            _summary)));
        Body.Children.Add(_list);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        _rows.Clear();
        _list.Children.Clear();
        _summary.Text = "Leyendo la carpeta de iconos…";
        _connect.Visibility = Visibility.Collapsed;
        try
        {
            var shortcuts = await UserShortcuts.ListAsync();
            var skipped = UserShortcuts.LoadUnchecked();
            _rows.Clear();
            _list.Children.Clear();
            foreach (var shortcut in shortcuts)
            {
                _list.Children.Add(Row(shortcut, !skipped.Contains(shortcut.Name) && !shortcut.Broken));
            }
            _summary.Text = shortcuts.Count == 0
                ? "La carpeta está vacía. En el equipo de referencia pulsa «Tomar del escritorio», o copia ahí los accesos a mano."
                : $"{shortcuts.Count} accesos en {UserShortcuts.Folder}";
        }
        catch (Exception ex)
        {
            _summary.Text = "No se pudo leer la carpeta: " + ex.Message;
            // En una carpeta compartida lo habitual es que falten las credenciales.
            if (NetworkShare.IsNetworkPath(UserShortcuts.Folder))
            {
                _connect.Visibility = Visibility.Visible;
            }
        }
    }

    private async Task UseSourceAsync()
    {
        var path = _source.Text.Trim().Trim('"');
        if (path.Length > 0 && !Path.IsPathFullyQualified(path))
        {
            Notify(@"Escribe la ruta completa, por ejemplo \\servidor\compartido\iconos.", InfoBarSeverity.Warning);
            return;
        }
        UserShortcuts.SetFolder(path);
        await LoadAsync();
    }

    // La contraseña solo se entrega a Windows para esta conexión: no se guarda.
    private async Task ConnectAsync()
    {
        var folder = UserShortcuts.Folder;
        var user = new TextBox { Header = "Usuario", PlaceholderText = @"dominio\usuario" };
        var password = new PasswordBox { Header = "Contraseña" };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = "Conectar a " + NetworkShare.Root(folder),
            Content = Kit.Stack(12, user, password, Kit.Muted("No se guarda en ningún archivo.")),
            PrimaryButtonText = "Conectar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || user.Text.Trim().Length == 0)
        {
            return;
        }

        var name = user.Text.Trim();
        var secret = password.Password;
        password.Password = "";
        await Task.Run(() => NetworkShare.Connect(folder, name, secret));
        await LoadAsync();
    }

    private Border Row(SavedShortcut shortcut, bool selected)
    {
        var box = new CheckBox { IsChecked = selected, MinWidth = 0 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, shortcut.Name);
        box.Click += (_, _) => Remember();
        _rows.Add((box, shortcut));

        var detail = Kit.Muted(shortcut.Broken ? "El programa no está en este equipo: " + shortcut.Target
            : shortcut.Target.Length > 0 ? shortcut.Target : System.IO.Path.GetFileName(shortcut.Path));
        if (shortcut.Broken)
        {
            detail.Foreground = Kit.Brush("WarnBrush");
        }

        var row = Kit.Row(box, AppIcon.For(shortcut.Path), Kit.Stack(2, Kit.Text(shortcut.Name, 14, bold: true), detail));
        row.Spacing = 12;
        return Kit.Card(row);
    }

    // La selección se guarda junto a los iconos, para que en el siguiente equipo salga igual.
    private void Remember()
        => UserShortcuts.SaveUnchecked(_rows.Where(r => r.Box.IsChecked != true && !r.Shortcut.Broken).Select(r => r.Shortcut.Name));

    private void CheckAll(bool value)
    {
        foreach (var (box, _) in _rows)
        {
            box.IsChecked = value;
        }
        Remember();
    }

    private async Task ImportAsync()
    {
        var added = UserShortcuts.ImportFromDesktop();
        await LoadAsync();
        Notify(added == 0 ? "No había accesos nuevos en el escritorio." : $"Se guardaron {added} accesos.");
    }

    private async Task CopyAsync()
    {
        var chosen = _rows.Where(r => r.Box.IsChecked == true).Select(r => r.Shortcut).ToList();
        if (chosen.Count == 0)
        {
            Notify("Marca al menos un acceso.", InfoBarSeverity.Warning);
            return;
        }

        var desktop = _desktops[Math.Max(0, _target.SelectedIndex)];
        var replaced = chosen.Count(s => File.Exists(System.IO.Path.Combine(desktop.Path, System.IO.Path.GetFileName(s.Path))));
        var text = $"Se copiarán {chosen.Count} accesos a: {desktop.Label}."
            + (replaced > 0 ? $" Ya existen {replaced} con el mismo nombre y se reemplazarán." : "");
        if (!await Kit.ConfirmAsync(this, "¿Copiar los accesos?", text, "Copiar", acceptIsDefault: true))
        {
            return;
        }

        var errors = UserShortcuts.CopyTo(desktop, chosen);
        if (errors.Count == 0)
        {
            Notify($"Se copiaron {chosen.Count} accesos.");
        }
        else
        {
            await Kit.MessageAsync(this, "Algunos no se copiaron", string.Join(Environment.NewLine, errors));
        }
    }
}
