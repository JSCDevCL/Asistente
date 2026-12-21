using AsistenteWindows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Ui;

/// <summary>Antes del primer cambio delicado de la sesión, crea un punto de restauración.</summary>
public static class Safety
{
    private static bool _covered;

    /// <summary>False si no se pudo crear el punto y el usuario prefiere no seguir.</summary>
    public static async Task<bool> EnsureRestorePointAsync(FrameworkElement owner, Action<string, InfoBarSeverity> notify)
    {
        if (_covered)
        {
            return true;
        }

        notify("Creando un punto de restauración antes de cambiar nada…", InfoBarSeverity.Informational);
        var (result, detail) = await RestorePoint.CreateAsync();
        if (result == RestoreResult.Failed
            && !await Kit.ConfirmAsync(owner, "No se pudo crear el punto de restauración",
                detail + "\n\nPuedes activar la protección en «Privacidad y ajustes». ¿Continuar sin él?", "Continuar"))
        {
            return false;
        }

        _covered = true;
        return true;
    }
}
