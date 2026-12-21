using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Punto de restauración y ajustes reversibles de privacidad y del Explorador.</summary>
public sealed partial class TweaksPage : ModulePage
{
    private bool _setting;

    public TweaksPage() : base("Privacidad y ajustes", "Cada interruptor se puede volver a apagar para dejarlo como estaba.")
    {
        Body.Children.Add(Kit.ActionCard("Punto de restauración",
            "Permite volver atrás si algo sale mal. Windows crea como máximo uno cada 24 horas.",
            "Un punto de restauración es una foto de la configuración de Windows (registro, controladores y archivos del sistema). "
            + "Si un cambio sale mal, puedes volver a esa foto. No toca tus documentos ni fotos, y no recupera aplicaciones quitadas.",
            Kit.Tip(Kit.Button("Crear ahora", CreateAsync, accent: true),
                "Guarda ahora una foto del sistema. Windows solo permite una cada 24 horas."),
            Kit.Tip(Kit.Button("Activar protección", EnableAsync),
                "Enciende «Protección del sistema» en el disco de Windows. Sin ella no se pueden crear puntos de restauración. "
                + "Si «Crear ahora» falla, pulsa esto primero. Es lo mismo que marcar «Activar protección del sistema» en las propiedades del sistema."),
            Kit.Tip(Kit.Button("Restaurar…", () => Shell.Open("rstrui.exe")),
                "Abre el asistente de Windows para volver a un punto anterior. El equipo se reiniciará.")));

        Body.Children.Add(Kit.ActionCard("Reiniciar el Explorador",
            "Aplica al momento los cambios del Explorador. La barra de tareas desaparece unos segundos.",
            "El Explorador es el programa que dibuja el escritorio, la barra de tareas y las carpetas. "
            + "Algunos ajustes solo se ven al reiniciarlo, y es más rápido que reiniciar Windows.",
            Kit.Button("Reiniciar", RestartExplorerAsync)));

        foreach (var group in Tweaks.All.GroupBy(t => t.Group))
        {
            Body.Children.Add(Kit.Text(group.Key, 18, bold: true));
            foreach (var tweak in group)
            {
                Body.Children.Add(Card(tweak));
            }
        }
    }

    private Border Card(Tweak tweak)
    {
        var toggle = new ToggleSwitch { OnContent = "Activado", OffContent = "Desactivado", MinWidth = 130 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle, tweak.Title);
        toggle.IsOn = Tweaks.IsOn(tweak);
        toggle.Toggled += async (_, _) => await ChangeAsync(tweak, toggle);
        var changes = string.Join('\n', tweak.Values.Select(v => $"• {(v.Machine ? "HKLM" : "HKCU")}\\{v.Path}\\{(v.Name.Length > 0 ? v.Name : "(Predeterminado)")} = {v.On}"));
        return Kit.ActionCard(tweak.Title, tweak.Description,
            "Cambia en el registro de Windows:\n" + changes + "\n\nAl apagarlo, vuelve al valor que tenías antes.", toggle);
    }

    private async Task ChangeAsync(Tweak tweak, ToggleSwitch toggle)
    {
        if (_setting)
        {
            return;
        }

        var on = toggle.IsOn;
        toggle.IsEnabled = false;
        try
        {
            if (on && !await Safety.EnsureRestorePointAsync(this, Notify))
            {
                return;
            }

            if (on)
            {
                Tweaks.Apply(tweak);
            }
            else
            {
                Tweaks.Revert(tweak);
            }

            Notify((on ? "Activado: " : "Desactivado: ") + tweak.Title
                   + (tweak.NeedsExplorer ? ". Reinicia el Explorador para verlo." : "."));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Notify("No se pudo cambiar: " + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            // El interruptor refleja siempre lo que hay de verdad en Windows.
            _setting = true;
            toggle.IsOn = Tweaks.IsOn(tweak);
            _setting = false;
            toggle.IsEnabled = true;
        }
    }

    private async Task CreateAsync()
    {
        Notify("Creando el punto de restauración…", InfoBarSeverity.Informational);
        var (result, detail) = await RestorePoint.CreateAsync();
        switch (result)
        {
            case RestoreResult.Created:
                Notify("Punto de restauración creado.");
                break;
            case RestoreResult.RecentExists:
                Notify("Ya hay un punto de las últimas 24 horas: Windows no crea otro.", InfoBarSeverity.Informational);
                break;
            default:
                Notify("No se pudo crear: " + detail, InfoBarSeverity.Error);
                break;
        }
    }

    private async Task EnableAsync()
    {
        var (ok, detail) = await RestorePoint.EnableAsync();
        Notify(ok ? "Protección del sistema activada en el disco de Windows." : "No se pudo activar: " + detail,
            ok ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private async Task RestartExplorerAsync()
    {
        if (!await Kit.ConfirmAsync(this, "¿Reiniciar el Explorador?",
                "Se cerrarán las ventanas de carpetas abiertas. Windows lo vuelve a abrir solo.", "Reiniciar"))
        {
            return;
        }

        await Shell.PowerShellAsync("Stop-Process -Name explorer -Force");
        Notify("Explorador reiniciado.");
    }
}
