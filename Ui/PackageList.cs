using AsistenteWindows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Ui;

/// <summary>Lista de programas con casillas y estado, para instalar o desinstalar.</summary>
public sealed partial class PackageList : StackPanel
{
    private sealed record Item(string Id, string Name, WingetApp? App, CheckBox Box, TextBlock Status, FrameworkElement Card);

    private readonly List<Item> _items = [];

    /// <summary>Si la pantalla lo define, los avisos salen como aviso breve en lugar de ventana.</summary>
    public Action<string, InfoBarSeverity>? Notify { get; set; }

    public PackageList() => Spacing = 6;

    public void Reset()
    {
        _items.Clear();
        Children.Clear();
    }

    public void Add(string id, string name, string detail, WingetApp? app)
    {
        var box = new CheckBox { MinWidth = 0, IsEnabled = app is not null };
        var status = Kit.Muted("");
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        var text = Kit.Stack(1, Kit.Text(name, 14, bold: true), Kit.Muted(detail));
        Grid.SetColumn(text, 1);
        Grid.SetColumn(status, 2);
        status.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(box);
        grid.Children.Add(text);
        grid.Children.Add(status);
        var card = Kit.Card(grid);
        card.Padding = new Thickness(14, 8, 14, 8);
        _items.Add(new Item(id, name, app, box, status, card));
        Children.Add(card);
    }

    public void Filter(string text)
    {
        foreach (var item in _items)
        {
            item.Card.Visibility = item.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || item.Id.Contains(text, StringComparison.OrdinalIgnoreCase)
                    ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Confirma y ejecuta la acción sobre lo marcado, de uno en uno.</summary>
    public async Task<bool> RunSelectedAsync(
        string verb, string warning, Func<WingetApp, Task<(bool Success, string Message)>> action,
        List<string>? succeeded = null)
    {
        var selected = _items.Where(i => i.Box.IsChecked == true && i.App is not null).ToList();
        if (selected.Count == 0)
        {
            if (Notify is { } notify)
            {
                notify("Marca al menos un programa de la lista.", InfoBarSeverity.Warning);
            }
            else
            {
                await Kit.MessageAsync(this, "Nada seleccionado", "Marca al menos un programa.");
            }

            return false;
        }

        var names = string.Join('\n', selected.Select(i => "• " + i.Name));
        if (!await Kit.ConfirmAsync(this, $"¿{verb} {selected.Count} programa(s)?", $"{warning}\n\n{names}", verb))
        {
            return false;
        }

        foreach (var item in selected)
        {
            item.Status.Text = "En espera";
        }
        var ok = 0;
        foreach (var item in selected)
        {
            item.Status.Text = "Trabajando…";
            try
            {
                var (success, message) = await Task.Run(() => action(item.App!));
                item.Status.Text = message;
                if (success)
                {
                    ok++;
                    succeeded?.Add(item.Name);
                    item.Box.IsChecked = false;
                    item.Box.IsEnabled = false;
                }
            }
            catch (Exception ex)
            {
                item.Status.Text = ex.Message;
            }
            ActivityLog.Write($"{verb} {item.Name}: {item.Status.Text}");
        }

        var failed = selected.Count - ok;
        Notify?.Invoke(failed == 0 ? $"Terminado: {ok} programa(s) correctos." : $"Terminado: {ok} correcto(s) y {failed} con error. Mira su estado en la lista.",
            failed == 0 ? InfoBarSeverity.Success : ok > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Error);
        return true;
    }
}
