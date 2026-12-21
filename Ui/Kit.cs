using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AsistenteWindows.Ui;

/// <summary>Piezas visuales comunes, para que todos los módulos se vean iguales.</summary>
public static class Kit
{
    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    public static TextBlock Text(string text, double size = 14, string? brush = null, bool bold = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        };
        if (brush is not null)
        {
            block.Foreground = Brush(brush);
        }
        return block;
    }

    public static TextBlock Muted(string text) => Text(text, 13, "MutedBrush");

    public static StackPanel Stack(double spacing, params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = spacing };
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }
        return panel;
    }

    public static StackPanel Row(params UIElement[] children)
    {
        var panel = Stack(8, children);
        panel.Orientation = Orientation.Horizontal;
        return panel;
    }

    public static Border Card(UIElement content) => new()
    {
        Child = content,
        Background = Brush("CardBrush"),
        BorderBrush = Brush("LineBrush"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(16),
    };

    /// <summary>Tarjeta con título, explicación y botones a la derecha.</summary>
    public static Border ActionCard(string title, string description, params UIElement[] actions)
    {
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(Stack(2, Text(title, 15, bold: true), Muted(description)));
        var buttons = Row(actions);
        buttons.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(buttons, 1);
        grid.Children.Add(buttons);
        return Card(grid);
    }

    /// <summary>La misma tarjeta, con un icono a la izquierda.</summary>
    public static Border ActionCard(UIElement icon, string title, string description, params UIElement[] actions)
    {
        var card = ActionCard(title, description, actions);
        var grid = (Grid)card.Child;
        grid.ColumnDefinitions.Insert(0, new ColumnDefinition { Width = GridLength.Auto });
        foreach (FrameworkElement child in grid.Children)
        {
            Grid.SetColumn(child, Grid.GetColumn(child) + 1);
        }
        grid.Children.Add(icon);
        return card;
    }

    public static Button Button(string text, Func<Task> click, bool accent = false)
    {
        var button = new Button { Content = text };
        if (accent)
        {
            button.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        }

        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                await click();
            }
            catch (Exception ex)
            {
                await MessageAsync(button, "No se pudo completar", ex.Message);
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
        return button;
    }

    public static Button Button(string text, Action click, bool accent = false)
        => Button(text, () => { click(); return Task.CompletedTask; }, accent);

    public static async Task<bool> ConfirmAsync(FrameworkElement owner, string title, string text, string accept)
    {
        var dialog = Dialog(owner, title, text);
        dialog.PrimaryButtonText = accept;
        dialog.CloseButtonText = "Cancelar";
        dialog.DefaultButton = ContentDialogButton.Close;
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    public static async Task MessageAsync(FrameworkElement owner, string title, string text)
    {
        var dialog = Dialog(owner, title, text);
        dialog.CloseButtonText = "Cerrar";
        await dialog.ShowAsync();
    }

    private static ContentDialog Dialog(FrameworkElement owner, string title, string text) => new()
    {
        XamlRoot = owner.XamlRoot,
        RequestedTheme = owner.ActualTheme,
        Title = title,
        Content = new ScrollViewer
        {
            MaxHeight = 360,
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true },
        },
    };
}

/// <summary>Base de un módulo: encabezado fijo y contenido con desplazamiento.</summary>
public partial class ModulePage : UserControl
{
    protected StackPanel Body { get; } = new() { Spacing = 12 };
    protected StackPanel Actions { get; } = new() { Orientation = Orientation.Horizontal, Spacing = 8 };

    protected ModulePage(string title, string subtitle)
    {
        var header = new Grid { ColumnSpacing = 16 };
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(Kit.Stack(2, Kit.Text(title, 28, bold: true), Kit.Muted(subtitle)));
        Actions.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(Actions, 1);
        header.Children.Add(Actions);

        var root = new Grid { Padding = new Thickness(24, 20, 24, 0), RowSpacing = 12 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.Children.Add(header);
        Grid.SetRow(_notice, 1);
        root.Children.Add(_notice);
        var scroll = new ScrollViewer { Content = Body, Padding = new Thickness(0, 0, 12, 24) };
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);
        Content = root;
    }

    private readonly InfoBar _notice = new() { IsClosable = true };
    private int _noticeId;

    /// <summary>Aviso breve arriba de la lista, sin ventana: se cierra solo a los 5 segundos.</summary>
    protected async void Notify(string message, InfoBarSeverity severity = InfoBarSeverity.Success)
    {
        _notice.Message = message;
        _notice.Severity = severity;
        _notice.IsOpen = true;
        var id = ++_noticeId;
        await Task.Delay(5000);
        if (id == _noticeId)
        {
            _notice.IsOpen = false;
        }
    }

    protected void Busy(string message)
    {
        Body.Children.Clear();
        Body.Children.Add(Kit.Row(new ProgressRing { IsActive = true, Width = 20, Height = 20 }, Kit.Muted(message)));
    }
}
