# JSCDev Asistente v1.5.0 - virus y avisos falsos

Una herramienta nueva para el equipo que muestra ventanas del tipo «tiene virus, haga clic para examinar».

> ⚠️ **Versión en desarrollo.** La limpieza se probó con datos de prueba, **no en un equipo infectado**. Los análisis y la eliminación de amenazas con Defender tampoco se han probado desde la app.

## Novedades

### 🆕 Virus y amenazas
- **Análisis con Microsoft Defender:** rápido, completo, de una carpeta o pendrive, y sin conexión. Muestra las amenazas detectadas y permite eliminarlas.
- **Revisar avisos falsos:** páginas con permiso de notificación (Chrome, Edge y Brave), arranques y tareas sospechosos, accesos directos que abren una web y exclusiones de Defender. Solo quita lo que marques; las tareas se desactivan y todo queda anotado en `amenazas-quitadas.json`.
- Muestra además extensiones, página de inicio, buscador, proxy, archivo `hosts` y directivas del navegador, para revisarlos a mano.
- Lo que señala son **indicios**, no un veredicto. Si el equipo usa otro antivirus, analiza con ese programa. Firefox no está incluido.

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
| `JSCDevAsistente-win-x64.zip` | 92 MB | `5827B91F49141295911882A5A62F29E313E53D6BA48BA088101BB6617C6219B6` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `35DB2C272EA6237D191C9699A7565E13089AEF6F35134A1C8F9C5AE587810673` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía informes ni archivos tuyos a ningún servidor. Sus conexiones a internet son las de winget, la comprobación de versiones en GitHub y, solo si pulsas «Medir velocidad», los servidores de Cloudflare. Las contraseñas que pide no se guardan. Los inventarios incluyen nombre, número de serie, direcciones IP y MAC, usuario y programas instalados de cada equipo.

## Licencia
MIT.
