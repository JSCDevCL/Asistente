using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Menú principal: una tarjeta por módulo.</summary>
public sealed partial class HomePage : ModulePage
{
    public HomePage(IReadOnlyList<Module> modules, Action<Module> open)
        : base("Hola, " + Environment.UserName, $"¿Qué necesitas hacer en {Environment.MachineName}?")
    {
        const int columns = 2;
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        for (var c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition());
        }

        for (var i = 0; i < modules.Count; i++)
        {
            var module = modules[i];
            if (i % columns == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            var icon = new FontIcon { Glyph = module.Glyph, FontSize = 30, Foreground = Kit.Brush("BrandBrush") };
            var content = Kit.Row(icon, Kit.Stack(2,
                Kit.Text(module.Title, 16, bold: true), Kit.Muted(module.Description)));
            content.Spacing = 18;

            var tile = new Button
            {
                Content = content,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(20, 18, 20, 18),
                CornerRadius = new CornerRadius(10),
            };
            tile.Click += (_, _) => open(module);
            Grid.SetRow(tile, i / columns);
            Grid.SetColumn(tile, i % columns);
            grid.Children.Add(tile);
        }

        Body.Children.Add(new LiveMonitor());
        Body.Children.Add(grid);
    }
}
