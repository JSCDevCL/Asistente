# JSCDev Asistente v1.0.1 — apps preinstaladas, privacidad y más control

Segunda versión de **JSCDev Asistente**: dos herramientas nuevas, más control sobre las actualizaciones y ayuda en pantalla para saber qué hace cada cosa.

> ⚠️ **Versión en desarrollo.** Algunas funciones pueden presentar problemas o necesitar mejoras, sobre todo las que modifican el sistema. Esta versión añade herramientas que cambian Windows: por eso crean un punto de restauración antes del primer cambio.

## Novedades

### 🆕 Herramientas nuevas
- **Apps preinstaladas:** quita para tu usuario las aplicaciones que trae Windows (noticias, juegos de cartas, Clipchamp, Dev Home…), con su icono. Las que conviene revisar antes, como Xbox, Teams o Asistencia rápida, aparecen aparte con un aviso. Solo ofrece las de una lista fija, nunca componentes del sistema, y se pueden reinstalar desde Microsoft Store.
- **Privacidad y ajustes:** botones para crear un **punto de restauración**, activar la protección del sistema y abrir «Restaurar». Incluye nueve ajustes con interruptor, todos reversibles: identificador de publicidad, datos de diagnóstico, experiencias personalizadas, sugerencias y consejos de Windows, búsqueda web en Inicio, extensiones de archivo, archivos ocultos y menú contextual clásico. Al apagar un ajuste vuelve al valor que tenías antes.

### Mejoras
- **Ignorar actualizaciones:** en *Actualizaciones*, el botón **⋯** de cada programa permite omitir una versión o no actualizarlo nunca (también lo fija en winget, para que la tarea programada lo respete). Se revierte desde el enlace «actualización ignorada».
- **Ayuda en pantalla:** símbolo **ⓘ** junto al título de cada pantalla y de muchas acciones, y leyendas al pasar el ratón sobre los botones.
- **Etiqueta «Nuevo»** en el menú lateral para las herramientas de cada versión; desaparece al abrir la herramienta.
- **Punto de restauración automático** antes del primer cambio delicado de cada sesión.

## Requisitos
- Windows 10 (2004 o posterior) o Windows 11, de 64 bits.
- No hace falta instalar .NET ni nada más.
- La app se abre **como administrador** (Windows pedirá permiso).

## Actualizar desde la versión 1.0.0
En **Acerca de la app**, pulsa **Comprobar actualizaciones** y luego **Actualizar**. La app descarga la versión, comprueba su huella y se reemplaza sola.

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
| `JSCDevAsistente-win-x64.zip` | 91 MB | `41A0A5ADBB361FBF9A354CD35CDBA4643E129C74B10596D17189490015EEC23E` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `F45C5CFAB61B654929F9D3B08EB87E64416696D9454BF2B5423575D9186B4066` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía datos tuyos a ningún servidor. Sus únicas conexiones son las de winget y la comprobación de versiones en GitHub.

## Licencia
MIT.
