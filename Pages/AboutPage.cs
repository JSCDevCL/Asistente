using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Versión de la app, búsqueda de nuevas versiones en GitHub y apariencia.</summary>
public sealed partial class AboutPage : ModulePage
{
    private readonly StackPanel _result = new() { Spacing = 10 };

    public AboutPage() : base("Acerca de la app", "Versión, actualizaciones de JSCDev Asistente y apariencia.")
    {
        Body.Children.Add(Kit.Card(Kit.Stack(4,
            Kit.Text($"JSCDev Asistente  ·  versión {SelfUpdater.CurrentText}", 18, bold: true),
            Kit.Muted("Herramienta de soporte y uso diario para Windows."))));

        var theme = new ComboBox { Width = 160 };
        theme.Items.Add("Sistema");
        theme.Items.Add("Oscuro");
        theme.Items.Add("Claro");
        theme.SelectedItem = Settings.Theme;
        theme.SelectionChanged += (_, _) =>
        {
            if (theme.SelectedItem is string name)
            {
                Settings.Theme = name;
            }
        };
        Body.Children.Add(Kit.ActionCard("Apariencia", "«Sistema» sigue el modo claro u oscuro de Windows. El menú lateral conserva siempre los colores de la marca.", theme));

        Body.Children.Add(ActivityLog.IsPortable
            ? Kit.ActionCard("Modo portátil", "Activado: los datos se guardan en la carpeta «datos», junto al programa.",
                Kit.Button("Abrir carpeta de datos", () => Shell.Open(ActivityLog.Folder)))
            : Kit.ActionCard("Modo portátil", "Guarda ajustes, perfiles e inventario junto al programa, para llevarlos en un pendrive.",
                Kit.Button("Activar modo portátil", EnablePortableAsync)));

        Body.Children.Add(Kit.Card(Kit.Stack(10,
            Kit.Text("Actualizar la app", 15, bold: true),
            Kit.Muted("Comprueba si hay una versión nueva de JSCDev Asistente. Si la hay, podrás instalarla con un clic."),
            Kit.Row(Kit.Button("Comprobar actualizaciones", CheckAsync, accent: true)),
            _result)));

        ShowAvailable();
    }

    private async Task EnablePortableAsync()
    {
        if (!await Kit.ConfirmAsync(this, "¿Activar el modo portátil?",
                $"Se creará la carpeta «datos» en {AppContext.BaseDirectory} y se copiarán ahí tus ajustes y perfiles. Para volver atrás, borra esa carpeta.", "Activar"))
        {
            return;
        }
        ActivityLog.EnablePortable();
        await Kit.MessageAsync(this, "Modo portátil activado", "Cierra la app y vuelve a abrirla para que empiece a usar la carpeta «datos».");
    }

    private void ShowAvailable()
    {
        _result.Children.Clear();
        if (SelfUpdater.Available is { } release)
        {
            ShowRelease(release);
        }
    }

    private async Task CheckAsync()
    {
        _result.Children.Clear();
        _result.Children.Add(Kit.Muted("Buscando…"));
        try
        {
            var release = await SelfUpdater.CheckAsync(Settings.Repository);
            _result.Children.Clear();
            if (release is null)
            {
                _result.Children.Add(Kit.Text($"Estás al día: la versión {SelfUpdater.CurrentText} es la más reciente."));
            }
            else
            {
                ShowRelease(release);
            }
        }
        catch (Exception ex)
        {
            _result.Children.Clear();
            _result.Children.Add(Kit.Text("No se pudo buscar: " + ex.Message));
        }
    }

    private void ShowRelease(AppRelease release)
    {
        var notes = release.Notes.Trim();
        UIElement notesView = notes.Length > 0
            ? new ScrollViewer
            {
                MaxHeight = 380,
                Padding = new Thickness(0, 0, 14, 0),
                Content = Markdown.Render(notes),
            }
            : Kit.Text("Sin notas de la versión.");

        var bar = new ProgressBar { Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed };
        var install = Kit.Button("Actualizar", async () =>
        {
            if (!await Kit.ConfirmAsync(this, $"¿Instalar la versión {release.Tag}?",
                    "La app se cerrará, se reemplazarán sus archivos y volverá a abrirse sola. Guarda lo que tengas en curso.", "Instalar"))
            {
                return;
            }

            bar.Visibility = Visibility.Visible;
            await SelfUpdater.PrepareAsync(release, new Progress<double>(v => bar.Value = v * 100));
            Application.Current.Exit();
        }, accent: true);

        _result.Children.Add(Kit.Card(Kit.Stack(8,
            Kit.Text($"Hay una versión nueva: {release.Tag}", 16, bold: true),
            Kit.Muted($"{release.AssetName}  ·  {release.Size / 1048576.0:N0} MB" + (release.Sha256 is null ? "" : "  ·  con firma SHA-256")),
            notesView,
            bar,
            Kit.Row(install))));
    }
}
