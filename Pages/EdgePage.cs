using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Deja Edge abriendo en modo Internet Explorer los sistemas antiguos que lo necesitan.</summary>
public sealed partial class EdgePage : ModulePage
{
    private readonly CheckBox _reload = new() { Content = "Permitir también «Volver a cargar en modo Internet Explorer» desde el menú de Edge" };
    private readonly TextBox _sites = new()
    {
        Header = "Sitios que se abren con Internet Explorer (uno por línea)",
        PlaceholderText = "sistema.empresa.local",
        AcceptsReturn = true,
        Height = 180,
    };
    private readonly Button _restore;

    public EdgePage() : base("Edge en modo IE", "Sistemas antiguos que solo funcionan con Internet Explorer.")
    {
        Actions.Children.Add(Kit.Button("Aplicar en este equipo", ApplyAsync, accent: true));
        _restore = Kit.Button("Deshacer cambios", RestoreAsync);
        _restore.IsEnabled = EdgeIeMode.CanRestore;
        Actions.Children.Add(_restore);

        var profile = EdgeIeMode.Load();
        _reload.IsChecked = profile.AllowReload;
        // Se muestran juntas la lista guardada y las que el equipo ya tiene, sin repetir.
        var existing = EdgeIeMode.CurrentSites();
        _sites.Text = string.Join('\r', EdgeIeMode.ParseSites(string.Join('\n', existing.Concat(profile.Sites)), out _));

        Body.Children.Add(Kit.Card(Kit.Stack(10,
            _reload,
            _sites,
            Kit.Muted(existing.Count > 0
                ? $"Incluye los {existing.Count} que este equipo ya tiene: se conservan aunque los borres de la caja."
                : "Este equipo todavía no tiene sitios en modo Internet Explorer."),
            Kit.Row(Kit.Button("Guardar lista", SaveList)))));
        Body.Children.Add(Kit.Muted("Después de aplicar, cierra Edge por completo y vuelve a abrirlo. La lista cargada se revisa en edge://compat/enterprise."));
    }

    private EdgeProfile? Collect()
    {
        var sites = EdgeIeMode.ParseSites(_sites.Text, out var invalid);
        if (invalid.Count > 0)
        {
            Notify($"Dirección no válida: «{invalid[0]}». Escribe el dominio, por ejemplo sistema.empresa.local.", InfoBarSeverity.Warning);
            return null;
        }
        return new EdgeProfile { AllowReload = _reload.IsChecked == true, Sites = sites };
    }

    private void SaveList()
    {
        if (Collect() is { } profile)
        {
            EdgeIeMode.Save(profile);
            Notify($"Lista guardada: {profile.Sites.Count} sitios.");
        }
    }

    private async Task ApplyAsync()
    {
        if (Collect() is not { } profile)
        {
            return;
        }
        if (!Shell.IsElevated)
        {
            Notify("Se necesita abrir la app como administrador.", InfoBarSeverity.Warning);
            return;
        }
        var text = "Se activará el modo Internet Explorer para todos los usuarios de este equipo."
            + (profile.Sites.Count > 0
                ? $"{Environment.NewLine}{Environment.NewLine}Se abrirán con Internet Explorer:{Environment.NewLine}{string.Join(Environment.NewLine, profile.Sites)}"
                : "");
        if (!await Kit.ConfirmAsync(this, "¿Configurar Edge?", text, "Aplicar"))
        {
            return;
        }

        EdgeIeMode.Save(profile);
        EdgeIeMode.Apply(profile);
        ActivityLog.Write($"Edge en modo Internet Explorer: {profile.Sites.Count} sitios");
        _restore.IsEnabled = true;
        Notify("Edge configurado. Ciérralo por completo y vuelve a abrirlo.");
    }

    private async Task RestoreAsync()
    {
        if (!await Kit.ConfirmAsync(this, "¿Deshacer los cambios de Edge?",
                "Volverá a como estaba antes de la primera vez que se aplicó desde esta app.", "Deshacer"))
        {
            return;
        }
        EdgeIeMode.Restore();
        Notify("Se restauró la configuración anterior.");
    }
}
