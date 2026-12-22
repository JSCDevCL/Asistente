# JSCDev Asistente v1.2.0 - monitor en vivo, temperaturas y velocidad de Internet

Esta versión ayuda a ver de un vistazo cómo está el equipo: cuánto se está usando ahora mismo, a qué temperatura está y qué velocidad da la conexión.

> ⚠️ **Versión en desarrollo.** Algunas funciones pueden presentar problemas o necesitar mejoras, sobre todo las que modifican el sistema. Haz una copia de seguridad antes de cambios importantes.

## Novedades

### 🆕 Herramientas nuevas
- **Monitor en vivo** (Inicio): procesador, memoria, red y disco, actualizados cada segundo mientras estás en esa pantalla.
- **Temperaturas** (Salud del equipo): al pulsar «Leer temperaturas» muestra los discos, la gráfica NVIDIA y la zona térmica de la placa, según lo que el equipo entregue. No instala ningún controlador, así que el sensor del procesador casi nunca aparece.
- **Velocidad de Internet** (Diagnóstico de red): latencia, bajada y subida contra `speed.cloudflare.com`. Cloudflare ve tu dirección IP y la prueba puede gastar cientos de MB, así que evítala con datos móviles.
- **RustDesk** (Kit para PC nuevo): acceso a su página oficial de descarga, como alternativa libre para control remoto. No está en winget, por eso no se instala desde la app.

## Requisitos
- Windows 10 (2004 o posterior) o Windows 11, de 64 bits.
- No hace falta instalar .NET ni nada más.
- La app se abre **como administrador** (Windows pedirá permiso).

## Actualizar desde una versión anterior
En **Acerca de la app**, pulsa **Comprobar actualizaciones** y luego **Actualizar**. La app descarga la versión, comprueba su huella y se reemplaza sola. «Salud del equipo» y «Diagnóstico de red» aparecen en el menú con la etiqueta «Nuevo».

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
| `JSCDevAsistente-win-x64.zip` | 91 MB | `72C23AC4FFCB2801556ED9E83435C8152DB0C8636A9FF6728EC7B42C63BE73F1` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `8C7F5E95B00131808B408695C947618266634422C3674BB42B421B7FBFDDD92A` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía informes ni archivos tuyos a ningún servidor. Sus conexiones son las de winget, la comprobación de versiones en GitHub y, solo si pulsas «Medir velocidad», los servidores de Cloudflare.

## Licencia
MIT.
