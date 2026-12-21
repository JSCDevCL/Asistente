using AsistenteWindows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AsistenteWindows.Ui;

/// <summary>Icono de un programa a partir de la ruta de su ejecutable. Mientras carga muestra uno genérico.</summary>
public static class AppIcon
{
    // Muchos procesos comparten ejecutable: la imagen se pide una sola vez.
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Debe crearse desde el hilo de la interfaz.</summary>
    public static Grid For(string? path, double size = 36, string fallbackGlyph = "\uE71D")
    {
        var holder = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        holder.Children.Add(new FontIcon { Glyph = fallbackGlyph, FontSize = size * 0.6, Foreground = Kit.Brush("MutedBrush") });
        if (!string.IsNullOrEmpty(path))
        {
            _ = LoadAsync(holder, path);
        }

        return holder;
    }

    private static async Task LoadAsync(Grid holder, string path)
    {
        try
        {
            if (!Cache.TryGetValue(path, out var source))
            {
                source = File.Exists(path) ? await AppIconFinder.LoadAsync(path) : null;
                Cache[path] = source;
            }

            if (source is not null)
            {
                holder.Children.Clear();
                holder.Children.Add(new Image { Source = source, Stretch = Stretch.Uniform });
            }
        }
        catch (Exception)
        {
            // Sin icono se queda el símbolo genérico.
        }
    }
}
