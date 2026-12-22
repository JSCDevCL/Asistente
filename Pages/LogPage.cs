using AsistenteWindows.Services;
using AsistenteWindows.Ui;

namespace AsistenteWindows.Pages;

public sealed partial class LogPage : ModulePage
{
    public LogPage() : base("Registro de actividad", "Lo que se ha hecho con la herramienta, para adjuntar a un ticket.")
    {
        Actions.Children.Add(Kit.Button("Actualizar", Load));
        Actions.Children.Add(Kit.Button("Abrir carpeta", () =>
        {
            Directory.CreateDirectory(ActivityLog.MachineFolder);
            Shell.Open(ActivityLog.MachineFolder);
        }));
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        var lines = File.Exists(ActivityLog.FilePath)
            ? File.ReadLines(ActivityLog.FilePath).TakeLast(300).Reverse().ToArray()
            : [];
        var text = Kit.Text(lines.Length == 0 ? "Todavía no hay actividad." : string.Join(Environment.NewLine, lines), 13);
        text.IsTextSelectionEnabled = true;
        Body.Children.Clear();
        Body.Children.Add(Kit.Card(text));
    }
}
