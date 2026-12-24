# JSCDev Asistente v1.4.0 - preparar en un paso y conocer tu red

Junta el despliegue en un solo paso, conecta impresoras y unidades de red, y amplía el inventario de los equipos remotos.

> ⚠️ **Versión en desarrollo.** Todavía **no se ha probado en un dominio real**: la unión al dominio, la consulta de otros equipos, la conexión de impresoras y unidades con una cuenta, Wake-on-LAN ni «Preparar este equipo» de principio a fin. Pruébalo primero en un equipo de ensayo.

## Novedades

### 🆕 Despliegue
- **Preparar este equipo:** ejecuta en un solo paso impresoras y unidades, iconos, Java, Edge, kit y la unión al dominio (al final). La contraseña se pide al empezar y no se guarda. Deja un informe en `preparaciones.csv`.
- **Impresoras y unidades:** impresoras compartidas para todos los usuarios y unidades de red al iniciar sesión. Una unidad marcada con `*` pide usuario y contraseña, que no se guardan. Se puede deshacer.

### 🆕 Equipos remotos
- **Traer del dominio** e **inventario a CSV** de varios equipos, con activación, BitLocker, antivirus, actualizaciones pendientes y programas instalados.
- **Ver cambios** respecto del inventario anterior y **Buscar programa** en todos los equipos.
- **Encender** equipos con Wake-on-LAN.
- El inventario remoto puede generar una alerta de seguridad: hazlo con autorización de quien administra la red.

### 🆕 Perfil de usuario
- **Respaldo rápido** también guarda y restaura favoritos de Chrome y Edge, firmas de correo, unidades e impresoras de red.

### 🆕 Menú
- Buscador de herramientas y grupos que se pliegan.

## Correcciones
- En **Edge en modo IE**, las leyendas de los botones hablaban de Java.

## Requisitos
- Windows 10 (2004 o posterior) o Windows 11, de 64 bits.
- No hace falta instalar .NET ni nada más.
- La app se abre **como administrador** (Windows pedirá permiso).

## Actualizar desde una versión anterior
En **Acerca de la app**, pulsa **Comprobar actualizaciones** y luego **Actualizar**. La app descarga la versión, comprueba su huella y se reemplaza sola, sin borrar las carpetas `datos` ni `iconos`. Los módulos nuevos aparecen en el menú con la etiqueta «Nuevo».

## Instalación desde cero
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
| `JSCDevAsistente-win-x64.zip` | 92 MB | `EE431B5788EC9342382D29A35125CF924A520ABD60E346C2E0E7AB99A39217A5` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `DB89D736D4350C1602D07C8C625A23ED94D516B932C5905D6B1C4C8875A55BC6` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía informes ni archivos tuyos a ningún servidor. Sus conexiones a internet son las de winget, la comprobación de versiones en GitHub y, solo si pulsas «Medir velocidad», los servidores de Cloudflare. Las contraseñas que pide no se guardan. Los inventarios incluyen nombre, número de serie, direcciones IP y MAC, usuario y programas instalados de cada equipo.

## Licencia
MIT.
