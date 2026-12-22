using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Deja Java listo en cada equipo: sin actualizaciones automáticas y con sus sitios permitidos.</summary>
public sealed partial class JavaPage : ModulePage
{
    private readonly CheckBox _updates = new() { Content = "Desactivar actualizaciones automáticas y avisos de versión antigua" };
    private readonly TextBox _sites = new()
    {
        Header = "Sitios permitidos (una dirección por línea)",
        PlaceholderText = "https://sistema.empresa.local",
        AcceptsReturn = true,
        Height = 180,
    };
    private readonly Button _restore;
    private readonly bool _installed;

    public JavaPage() : base("Configurar Java", "Actualizaciones y sitios permitidos, para todos los usuarios del equipo.")
    {
        var versions = JavaSetup.Installed();
        _installed = versions.Count > 0;
        var apply = Kit.Button("Aplicar en este equipo", ApplyAsync, accent: true);
        apply.IsEnabled = _installed;
        Actions.Children.Add(apply);
        _restore = Kit.Button("Deshacer cambios", RestoreAsync);
        _restore.IsEnabled = JavaSetup.CanRestore;
        Actions.Children.Add(_restore);

        var profile = JavaSetup.Load();
        _updates.IsChecked = profile.DisableUpdates;
        // Se muestran juntas la lista guardada y las que el equipo ya tiene, sin repetir.
        var existing = JavaSetup.CurrentSites();
        _sites.Text = string.Join('\r', JavaSetup.ParseSites(string.Join('\n', existing.Concat(profile.Sites))));

        Body.Children.Add(Kit.Card(Kit.Stack(4,
            Kit.Text("Java en este equipo", 15, bold: true),
            Kit.Muted(_installed
                ? "Java 8 instalado: " + string.Join(", ", versions)
                : "No se encontró Java 8. Puedes preparar la lista y aplicarla en un equipo que lo tenga."))));
        Body.Children.Add(Kit.Card(Kit.Stack(10,
            _updates,
            _sites,
            Kit.Muted(existing.Count > 0
                ? $"Incluye las {existing.Count} que este equipo ya tiene: se conservan aunque las borres de la caja."
                : "Este equipo todavía no tiene sitios permitidos."),
            Kit.Row(Kit.Button("Guardar lista", SaveList)))));
        Body.Children.Add(Kit.Muted("Permitir un sitio hace que Java ejecute sus aplicaciones sin bloquearlas: agrega solo sistemas de confianza."));
    }

    private JavaProfile? Collect()
    {
        var profile = new JavaProfile { DisableUpdates = _updates.IsChecked == true, Sites = JavaSetup.ParseSites(_sites.Text) };
        if (JavaSetup.InvalidSite(profile.Sites) is { } wrong)
        {
            Notify($"Dirección no válida: «{wrong}». Debe empezar con http://, https:// o file:/// y no llevar espacios.", InfoBarSeverity.Warning);
            return null;
        }
        return profile;
    }

    private void SaveList()
    {
        if (Collect() is { } profile)
        {
            JavaSetup.Save(profile);
            Notify($"Lista guardada: {profile.Sites.Count} direcciones.");
        }
    }

    private async Task ApplyAsync()
    {
        if (!_installed || Collect() is not { } profile)
        {
            return;
        }
        if (!Shell.IsElevated)
        {
            Notify("Se necesita abrir la app como administrador.", InfoBarSeverity.Warning);
            return;
        }

        var changes = new List<string>();
        if (profile.DisableUpdates)
        {
            changes.Add("Java dejará de buscar actualizaciones, también las de seguridad.");
        }
        if (profile.Sites.Count > 0)
        {
            changes.Add($"Todos los usuarios podrán ejecutar aplicaciones de:{Environment.NewLine}{string.Join(Environment.NewLine, profile.Sites)}");
        }
        if (changes.Count == 0)
        {
            Notify("No hay nada que aplicar.", InfoBarSeverity.Warning);
            return;
        }
        if (!await Kit.ConfirmAsync(this, "¿Configurar Java?", string.Join(Environment.NewLine + Environment.NewLine, changes), "Aplicar"))
        {
            return;
        }

        JavaSetup.Save(profile);
        JavaSetup.ApplyFiles(profile);
        if (profile.DisableUpdates)
        {
            JavaSetup.DisableUpdates();
        }
        ActivityLog.Write($"Java configurado: actualizaciones {(profile.DisableUpdates ? "desactivadas" : "sin cambios")}, {profile.Sites.Count} sitios");
        _restore.IsEnabled = true;
        Notify("Java configurado. Cierra y vuelve a abrir las aplicaciones Java.");
    }

    private async Task RestoreAsync()
    {
        if (!await Kit.ConfirmAsync(this, "¿Deshacer los cambios de Java?",
                "Volverá a como estaba antes de la primera vez que se aplicó desde esta app.", "Deshacer"))
        {
            return;
        }
        JavaSetup.Restore();
        Notify("Se restauró la configuración anterior.");
    }
}
