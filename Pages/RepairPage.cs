using AsistenteWindows.Services;
using AsistenteWindows.Ui;

namespace AsistenteWindows.Pages;

public sealed partial class RepairPage : ModulePage
{
    public RepairPage() : base("Reparación de Windows", "Cada acción abre una consola de administrador donde ves el resultado.")
    {
        Add("Comprobar archivos del sistema (SFC)", "Busca y repara archivos de Windows dañados. Puede tardar bastante.",
            "sfc /scannow");
        Add("Reparar la imagen de Windows (DISM)", "Úsalo si SFC no consigue reparar. Necesita Internet.",
            "DISM /Online /Cleanup-Image /RestoreHealth");
        Add("Analizar el disco del sistema (CHKDSK)", "Solo revisa en caliente; no repara ni reinicia.",
            "chkdsk %SystemDrive% /scan");
        Add("Reiniciar Windows Update", "Para actualizaciones atascadas.",
            "net stop wuauserv & net stop bits & net start bits & net start wuauserv");
        Add("Reiniciar la cola de impresión", "Borra los trabajos pendientes de todas las impresoras.",
            "net stop spooler & del /q /f \"%systemroot%\\System32\\spool\\PRINTERS\\*\" & net start spooler");
        Add("Sincronizar la hora", "Corrige errores de certificados o de inicio de sesión por reloj desfasado.",
            "net start w32time & w32tm /resync");
        Add("Actualizar directivas de grupo", "Para equipos unidos a un dominio.",
            "gpupdate /force");
    }

    private void Add(string title, string description, string command)
    {
        Body.Children.Add(Kit.ActionCard(title, description, Kit.Button("Ejecutar", async () =>
        {
            if (await Kit.ConfirmAsync(this, title, $"{description}\n\nSe ejecutará como administrador:\n{command}", "Ejecutar"))
            {
                Shell.RunAsAdmin(command);
            }
        })));
    }
}
