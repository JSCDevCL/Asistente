using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace AsistenteWindows.Services;

public sealed record PreinstalledApp(string Name, string Detail, bool Caution, string FullName, Uri? Logo);

/// <summary>Aplicaciones que vienen con Windows y se pueden quitar para el usuario actual.</summary>
public static class Preinstalled
{
    // Solo lo que está en esta lista se ofrece quitar: nada del sistema.
    private static readonly (string Package, string Name, string Detail, bool Caution)[] Known =
    [
        ("Microsoft.BingNews", "Noticias", "Noticias de Microsoft.", false),
        ("Microsoft.BingWeather", "El Tiempo", "Pronóstico del tiempo.", false),
        ("Microsoft.BingSearch", "Búsqueda de Bing", "Resultados de Bing en la búsqueda.", false),
        ("Microsoft.GetHelp", "Obtener ayuda", "Asistente de ayuda de Microsoft.", false),
        ("Microsoft.Getstarted", "Recomendaciones", "Consejos de introducción a Windows.", false),
        ("Microsoft.MicrosoftSolitaireCollection", "Solitario", "Juegos de cartas con anuncios.", false),
        ("Microsoft.MicrosoftOfficeHub", "Microsoft 365 (Copilot)", "Acceso a Office en la web; no quita Office.", false),
        ("Microsoft.Copilot", "Copilot", "Asistente de IA de Microsoft.", false),
        ("Microsoft.People", "Contactos", "Libreta de contactos antigua.", false),
        ("Microsoft.PowerAutomateDesktop", "Power Automate", "Automatización de tareas.", false),
        ("Microsoft.Todos", "Microsoft To Do", "Lista de tareas.", false),
        ("Microsoft.WindowsFeedbackHub", "Centro de opiniones", "Envío de comentarios a Microsoft.", false),
        ("Microsoft.WindowsMaps", "Mapas", "Mapas de Windows.", false),
        ("Microsoft.ZuneVideo", "Películas y TV", "Reproductor y tienda de vídeo.", false),
        ("Clipchamp.Clipchamp", "Clipchamp", "Editor de vídeo.", false),
        ("Microsoft.MixedReality.Portal", "Realidad mixta", "Visores de realidad mixta.", false),
        ("Microsoft.SkypeApp", "Skype", "Aplicación retirada por Microsoft.", false),
        ("Microsoft.Windows.DevHome", "Dev Home", "Panel para desarrolladores, ya retirado.", false),
        ("MicrosoftCorporationII.MicrosoftFamily", "Familia", "Control parental de Microsoft.", false),
        ("7EE7776C.LinkedInforWindows", "LinkedIn", "Aplicación de LinkedIn.", false),
        ("king.com.CandyCrushSaga", "Candy Crush Saga", "Juego promocionado.", false),
        ("king.com.CandyCrushSodaSaga", "Candy Crush Soda", "Juego promocionado.", false),
        ("MSTeams", "Microsoft Teams", "No la quites si la usas para trabajar o estudiar.", true),
        ("Microsoft.OutlookForWindows", "Outlook (nuevo)", "No la quites si es tu correo.", true),
        ("Microsoft.YourPhone", "Enlace Móvil", "Conecta el teléfono con el PC.", true),
        ("Microsoft.ZuneMusic", "Reproductor multimedia", "Es el reproductor predeterminado de música y vídeo.", true),
        ("MicrosoftCorporationII.QuickAssist", "Asistencia rápida", "Sirve para recibir soporte remoto.", true),
        ("Microsoft.GamingApp", "Xbox", "Necesaria para Game Pass y algunos juegos.", true),
        ("Microsoft.XboxGamingOverlay", "Game Bar", "Grabación y panel en juegos (Win+G).", true),
        ("Microsoft.Xbox.TCUI", "Xbox (interfaz)", "La usan algunos juegos para iniciar sesión.", true),
        ("Microsoft.XboxSpeechToTextOverlay", "Xbox (voz a texto)", "Accesibilidad en juegos.", true),
    ];

    public static IReadOnlyList<PreinstalledApp> Installed()
    {
        var found = new List<PreinstalledApp>();
        foreach (Package package in new PackageManager().FindPackagesForUser(string.Empty))
        {
            var known = Array.Find(Known, k => k.Package.Equals(package.Id.Name, StringComparison.OrdinalIgnoreCase));
            if (known.Package is null)
            {
                continue;
            }

            Uri? logo = null;
            try
            {
                logo = package.Logo;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or IOException or ArgumentException)
            {
                // Sin logotipo se muestra un icono genérico.
            }
            found.Add(new(known.Name, known.Detail, known.Caution, package.Id.FullName, logo));
        }
        return found.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static async Task RemoveAsync(PreinstalledApp app)
    {
        var result = await new PackageManager().RemovePackageAsync(app.FullName);
        if (result.ExtendedErrorCode is { } error)
        {
            throw new InvalidOperationException(result.ErrorText.Length > 0 ? result.ErrorText : error.Message);
        }
        ActivityLog.Write("Aplicación preinstalada quitada: " + app.Name);
    }
}
