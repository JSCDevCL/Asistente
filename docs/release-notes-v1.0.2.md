# JSCDev Asistente v1.0.2 - novedades con formato y aviso de versión nueva

Versión pequeña centrada en el proceso de actualización: ahora te enteras de que hay una versión nueva y ves sus novedades bien presentadas.

> ⚠️ **Versión en desarrollo.** Algunas funciones pueden presentar problemas o necesitar mejoras, sobre todo las que modifican el sistema. Haz una copia de seguridad antes de cambios importantes.

## Novedades

### 🆕 Mejoras
- **Aviso de versión nueva:** al abrir la app, si hay una versión más reciente, aparece un cuadro con los botones **Ver novedades** y **Más tarde**. Sale una sola vez por versión: si eliges «Más tarde», no vuelve a molestar con esa versión, y el punto del menú «Acerca de la app» sigue indicándola.
- **Novedades con formato:** en *Acerca de la app*, las notas de la versión se muestran con títulos, listas, negrita, citas y enlaces, en lugar de texto plano. Las notas largas se desplazan dentro de la tarjeta y ya no se cortan.

## Requisitos
- Windows 10 (2004 o posterior) o Windows 11, de 64 bits.
- No hace falta instalar .NET ni nada más.
- La app se abre **como administrador** (Windows pedirá permiso).

## Actualizar desde la versión 1.0.1 o 1.0.0
En **Acerca de la app**, pulsa **Comprobar actualizaciones** y luego **Actualizar**. La app descarga la versión, comprueba su huella y se reemplaza sola.

Las versiones anteriores a esta todavía muestran estas notas como texto sin formato y no avisan con el cuadro emergente: es normal, esas mejoras empiezan a funcionar una vez que tienes la 1.0.2.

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
| `JSCDevAsistente-win-x64.zip` | 91 MB | `8CFB622BA0C4D7FD568A35DD1737F2730ECD83C69C1A94B90257FB59E86DE371` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `8159BBBD3C3DFA62E7319F25E66901C3AF2D7B757C7E32A5FD0E64AC3DA2336D` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía datos tuyos a ningún servidor. Sus únicas conexiones son las de winget y la comprobación de versiones en GitHub.

## Licencia
MIT.
