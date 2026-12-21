using AsistenteWindows.Services;
using AsistenteWindows.Ui;

namespace AsistenteWindows.Pages;

public sealed partial class ShortcutsPage : ModulePage
{
    public ShortcutsPage() : base("Accesos rápidos", "Las herramientas de Windows a un clic.")
    {
        (string Name, string Description, string Target, string Arguments)[] tools =
        [
            ("Administrador de dispositivos", "Controladores y hardware", "mmc.exe", "devmgmt.msc"),
            ("Servicios", "Iniciar y detener servicios", "mmc.exe", "services.msc"),
            ("Visor de eventos", "Registros de Windows", "mmc.exe", "eventvwr.msc"),
            ("Administración de discos", "Particiones y unidades", "mmc.exe", "diskmgmt.msc"),
            ("Administrador de tareas", "Procesos y rendimiento", "taskmgr.exe", ""),
            ("Conexiones de red", "Adaptadores", "control.exe", "ncpa.cpl"),
            ("Impresoras", "Dispositivos e impresoras", "control.exe", "printers"),
            ("Programas y características", "Panel de control clásico", "control.exe", "appwiz.cpl"),
            ("Propiedades del sistema", "Nombre, dominio y remoto", "control.exe", "sysdm.cpl"),
            ("Firewall de Windows", "Reglas y estado", "control.exe", "firewall.cpl"),
            ("Información del sistema", "msinfo32", "msinfo32.exe", ""),
            ("Windows Update", "Configuración", "ms-settings:windowsupdate", ""),
            ("Aplicaciones instaladas", "Configuración", "ms-settings:appsfeatures", ""),
            ("Editor del Registro", "Con cuidado", "regedit.exe", ""),
            ("PowerShell", "Consola", "powershell.exe", ""),
        ];

        foreach (var tool in tools)
        {
            Body.Children.Add(Kit.ActionCard(tool.Name, tool.Description,
                Kit.Button("Abrir", () => Shell.Open(tool.Target, tool.Arguments))));
        }
    }
}
