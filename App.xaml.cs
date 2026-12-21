using Microsoft.UI.Xaml;

namespace AsistenteWindows;

public partial class App : Application
{
    /// <summary>Argumento con el que se reabre la app para continuar en Actualizaciones.</summary>
    public const string UpdatesArgument = "--actualizaciones";

    private Window? _window;

    public App()
    {
        InitializeComponent();
        // Un fallo en un módulo no debe cerrar la herramienta: se anota en el registro.
        UnhandledException += (_, e) =>
        {
            Services.ActivityLog.Write("Error: " + e.Exception);
            e.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
