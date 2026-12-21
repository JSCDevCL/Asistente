using AsistenteWindows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Ui;

/// <summary>Tras desinstalar, ofrece mandar a la papelera las carpetas que el programa dejó.</summary>
public static class LeftoversDialog
{
    /// <summary>Devuelve un resumen si se movió algo, o null.</summary>
    public static async Task<string?> OfferAsync(FrameworkElement owner, IEnumerable<string> appNames)
    {
        var groups = new List<(string App, List<Leftover> Items)>();
        foreach (var name in appNames)
        {
            var items = await Task.Run(() => Leftovers.Find(name));
            if (items.Count > 0)
            {
                groups.Add((name, items));
            }
        }

        if (groups.Count == 0)
        {
            return null;
        }

        var boxes = new List<(CheckBox Box, Leftover Item)>();
        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(Kit.Muted("Estas carpetas parecen de los programas que acabas de quitar. Revisa cada una: solo van a la papelera, no se borran para siempre."));
        foreach (var (app, items) in groups)
        {
            panel.Children.Add(Kit.Text(app, 14, bold: true));
            foreach (var item in items)
            {
                var box = new CheckBox
                {
                    // Solo viene marcada la que se llama igual que el programa.
                    IsChecked = item.Exact,
                    Content = new StackPanel
                    {
                        Children = { Kit.Text(item.Path, 13), Kit.Muted(Size(item.Size) + (item.Exact ? "  ·  mismo nombre que el programa" : "  ·  nombre parecido: confirma que es suya")) },
                    },
                };
                boxes.Add((box, item));
                panel.Children.Add(box);
            }
        }

        var dialog = new ContentDialog
        {
            XamlRoot = owner.XamlRoot,
            RequestedTheme = owner.ActualTheme,
            Title = "Restos de programas desinstalados",
            Content = new ScrollViewer { MaxHeight = 380, Content = panel },
            PrimaryButtonText = "Mover a la papelera",
            CloseButtonText = "Conservar",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return null;
        }

        var chosen = boxes.Where(b => b.Box.IsChecked == true).Select(b => b.Item).ToList();
        var moved = 0;
        long freed = 0;
        await Task.Run(() =>
        {
            foreach (var item in chosen)
            {
                try
                {
                    Trash.Recycle(item.Path);
                    moved++;
                    freed += item.Size;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
                {
                    ActivityLog.Write($"No se pudo mover {item.Path}: {ex.Message}");
                }
            }
        });
        ActivityLog.Write($"Restos movidos a la papelera: {moved} ({Size(freed)})");
        return moved == 0 ? null : $"{moved} carpeta(s) de restos a la papelera ({Size(freed)}).";
    }

    private static string Size(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):N1} GB"
        : $"{bytes / (double)(1L << 20):N0} MB";
}
