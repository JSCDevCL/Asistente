# JSCDev Asistente v1.5.2 - Defender desactivado y errores claros

Arreglos en «Virus y amenazas» para equipos con otro antivirus.

## Mejoras
- Nuevo botón **Activar Defender** cuando está apagado:
  - Con otro antivirus instalado (por ejemplo McAfee), Windows no permite forzarlo: la app explica cómo activar el **examen periódico** y abre Seguridad de Windows. Así se analiza con Defender sin quitar el otro.
  - Sin otro antivirus, quita las directivas locales que lo apagan, arranca el servicio y enciende la protección en tiempo real.
- Botón **Volver a comprobar** para actualizar el estado.

## Correcciones
- Los errores ya no aparecen como `#< CLIXML`: se muestra el motivo real y queda escrito en el panel. Afecta también a otros módulos que usan PowerShell.

> ⚠️ **Versión en desarrollo.** La activación directa de Defender (sin otro antivirus) no se ha probado en un equipo real.

## Requisitos
- Windows 10 (2004 o posterior) o Windows 11, de 64 bits.
- No hace falta instalar .NET ni nada más.
- La app se abre **como administrador** (Windows pedirá permiso).

## Actualizar desde una versión anterior
En **Acerca de la app**, pulsa **Comprobar actualizaciones** y luego **Actualizar**. La app descarga la versión, comprueba su huella y se reemplaza sola, sin borrar las carpetas `datos` ni `iconos`.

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
| `JSCDevAsistente-win-x64.zip` | 92 MB | `522C326284790E47601B04AEFEFD97F5F23BE5C4E7946AE7A385734177C50882` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `85A2145EF4A3973795E0FFB6AAE878F726024D8D6B17F365D49E8B3AC6C257AC` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía informes ni archivos tuyos a ningún servidor. Sus conexiones a internet son las de winget, la comprobación de versiones en GitHub y, solo si pulsas «Medir velocidad», los servidores de Cloudflare. Las contraseñas que pide no se guardan. Los inventarios incluyen nombre, número de serie, direcciones IP y MAC, usuario y programas instalados de cada equipo.

## Licencia
MIT.
