# JSCDev Asistente v1.0.0 — primera versión

Primera versión pública de **JSCDev Asistente**: una herramienta todo en uno para mantener, diagnosticar y dar soporte a equipos con Windows, en español y sin instalación.

> ⚠️ **Versión en desarrollo.** Algunas funciones pueden presentar problemas o necesitar mejoras, sobre todo las que modifican el sistema. Haz una copia de seguridad antes de cambios importantes.

## Novedades

### Programas
- **Actualizaciones:** detecta los programas con versión nueva (winget), con su icono, y permite actualizar uno, varios o todos.
- **Instalar y desinstalar:** busca en el catálogo de winget y gestiona los programas con casillas.
- **Kit para PC nuevo:** perfiles de instalación listos (Gamer, Desarrollo, Oficina, Multimedia y uno propio), exportables a otro PC.
- **Programas de inicio:** activa o desactiva lo que arranca con Windows.

### Diagnóstico
- **Información del equipo** e **Informe para soporte**, con botón «Copiar para IA» que añade un prompt listo para consultar a un asistente.
- **Salud del equipo:** disco, espacio, batería, antivirus y errores del sistema con su detalle.
- **Fallos y pantallazos azules:** apagados inesperados y BSOD con el significado de cada código.
- **Controladores:** dispositivos con problemas, drivers antiguos y copia de seguridad.

### Mantenimiento
- **Limpieza de disco**, **Reparación de Windows** (SFC, DISM, CHKDSK), **Windows Update**, **Impresoras**.
- **Procesos y puertos:** qué programa gasta memoria (con icono) y qué puertos están visibles desde la red.
- **Respaldo rápido** a otro disco o pendrive.
- **Tareas programadas:** mantenimiento automático y listado de todas las tareas del equipo, con opción de ejecutarlas, deshabilitarlas o eliminarlas.

### Red y seguridad
- **Diagnóstico de red**, redes Wi-Fi guardadas con código QR, **Hosts y DNS**, **Seguridad** (Defender, firewall, BitLocker, UAC) y **Equipos remotos**.

### Y además
- **Equipo ASUS:** módulo que aparece solo en equipos ASUS (serie, BIOS, servicios y herramientas).
- **Tema:** sigue el modo claro u oscuro de Windows, o se fija a mano.
- **Autoactualización:** en *Acerca de la app*, pulsa «Comprobar actualizaciones» y, si hay una versión nueva, «Actualizar».
- Avisos breves en lugar de ventanas emergentes, y confirmación antes de las acciones delicadas.

## Requisitos
- Windows 10 (2004 o posterior) o Windows 11, de 64 bits.
- No hace falta instalar .NET ni nada más.
- La app se abre **como administrador** (Windows pedirá permiso), necesario para actualizar programas sin interrupciones y para varias funciones de mantenimiento.

## Instalación
1. Descarga `JSCDevAsistente-win-x64.zip`.
2. Descomprímelo en cualquier carpeta (o en un pendrive).
3. Abre `AsistenteWindows.exe`.

## Verificar la descarga

Comprueba que el archivo no se corrompió ni fue alterado. En PowerShell, desde la carpeta de descarga:

```powershell
Get-FileHash .\JSCDevAsistente-win-x64.zip -Algorithm SHA256
```

El resultado debe coincidir con este:

| Archivo | Tamaño | SHA-256 |
|---|---|---|
| `JSCDevAsistente-win-x64.zip` | 91 MB | `8C8303940CD666E797AF9EE05EF916FF38B4D95DE7CBB56359FA886609D46E88` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `9D4735FEC57C5268B47DF65CD4B77456831EB45D6F6CE45865F6EA04626CCE3F` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía datos tuyos a ningún servidor. Sus únicas conexiones son las de winget y la comprobación de versiones en GitHub.

## Licencia
MIT.

