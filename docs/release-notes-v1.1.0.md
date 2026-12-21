# JSCDev Asistente v1.1.0 - archivos grandes, caché de navegadores y restos de programas

Esta versión ayuda a recuperar espacio en disco: encuentra lo que más pesa y lo repetido, limpia la caché de los navegadores y avisa de lo que los programas dejan al desinstalarse.

> ⚠️ **Versión en desarrollo.** Algunas funciones pueden presentar problemas o necesitar mejoras, sobre todo las que modifican el sistema. Haz una copia de seguridad antes de cambios importantes.

## Novedades

### 🆕 Herramientas nuevas
- **Archivos grandes y duplicados** (Mantenimiento): elige una carpeta (Descargas, Escritorio, Documentos, tu carpeta de usuario o todo el disco) y busca los archivos que más ocupan o los que están repetidos. En los duplicados viene marcada cada copia salvo la más antigua, y la app no te deja eliminar todas las copias de un mismo archivo. Lo que borres va a la **papelera**, así que se puede recuperar.
- **Caché de navegadores** (dentro de Limpieza de disco): calcula y limpia la caché de Chrome, Edge, Brave, Vivaldi y Firefox. No toca contraseñas, sesiones ni historial. Si el navegador está abierto, avisa y conserva lo que esté en uso.
- **Restos de programas desinstalados** (dentro de Instalar y desinstalar): al quitar un programa, la app busca las carpetas que dejó en tus datos y te las muestra. Solo viene marcada la que se llama igual que el programa, y todo va a la papelera. Puedes elegir «Conservar» para no tocar nada.

## Requisitos
- Windows 10 (2004 o posterior) o Windows 11, de 64 bits.
- No hace falta instalar .NET ni nada más.
- La app se abre **como administrador** (Windows pedirá permiso).

## Actualizar desde la versión 1.0.2 o anteriores
En **Acerca de la app**, pulsa **Comprobar actualizaciones** y luego **Actualizar**. La app descarga la versión, comprueba su huella y se reemplaza sola. Los módulos nuevos aparecen en el menú con la etiqueta «Nuevo».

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
| `JSCDevAsistente-win-x64.zip` | 91 MB | `26ADBA9202962434FA31EE5C2031982A2F5316A335370E9DE2AE89B154055948` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `AF58D3495A4AF91D27F15889C404966B154A86CE6DE1D4B124E12064E93A9829` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía datos tuyos a ningún servidor. Sus únicas conexiones son las de winget y la comprobación de versiones en GitHub.

## Licencia
MIT.
