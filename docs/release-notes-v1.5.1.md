# JSCDev Asistente v1.5.1 - avance de los análisis

Mejora de «Virus y amenazas»: los análisis largos ya no parecen detenidos.

## Mejoras
- Mientras Defender trabaja se ve **qué está haciendo, cuánto tiempo lleva** y la actividad del motor (procesador y lectura de disco).
- Como referencia, indica cuánto tardó el análisis rápido o completo anterior.
- Botón **Cancelar análisis** en el rápido y el completo.
- Al terminar, el resultado queda a la vista con la hora y la duración.

Defender no informa de un porcentaje, así que la barra solo indica que hay actividad.

> ⚠️ **Versión en desarrollo.** La limpieza de avisos falsos se probó con datos de prueba, **no en un equipo infectado**.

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
| `JSCDevAsistente-win-x64.zip` | 92 MB | `6475F42BB76DC6F84BCCF2F9F43276F7232FB9553F9226CEE5ACB79044C82ADD` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `2E278968E329AE0C59094218BAA8A2398FE1919C8DBF4457BC871036615BA482` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía informes ni archivos tuyos a ningún servidor. Sus conexiones a internet son las de winget, la comprobación de versiones en GitHub y, solo si pulsas «Medir velocidad», los servidores de Cloudflare. Las contraseñas que pide no se guardan. Los inventarios incluyen nombre, número de serie, direcciones IP y MAC, usuario y programas instalados de cada equipo.

## Licencia
MIT.
