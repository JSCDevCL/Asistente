# JSCDev Asistente v1.3.0 - preparar equipos en serie

Esta versión está pensada para quien deja listos muchos equipos: unirlos al dominio, copiarles los accesos directos y configurar Java y Edge, escribiendo lo menos posible.

> ⚠️ **Versión en desarrollo.** Las herramientas de despliegue modifican el sistema. La unión a un dominio todavía **no se ha probado contra un dominio real**, y tampoco la conexión a carpetas compartidas. Pruébalas primero en un equipo de ensayo.

## Novedades

### 🆕 Despliegue
- **Unir a un dominio:** guarda dominio, unidad organizativa, DNS, usuario y kit. El nombre del equipo puede ser escrito a mano, correlativo o tomado de una lista `serie;nombre`. La contraseña se pide cada vez y no se guarda. Cada equipo queda anotado en `inventario.csv`. Después de reiniciar, abre la app para instalar el kit pendiente. No funciona en Windows Home.
- **Iconos para usuarios:** copia al escritorio los accesos directos de la carpeta `iconos` o de una carpeta compartida, para todos los usuarios o para uno. Recuerda la selección y avisa si el programa no está en ese equipo.
- **Configurar Java:** para Java 8, desactiva las actualizaciones automáticas (también las de seguridad) y agrega sitios permitidos para todos los usuarios, conservando los que ya había. Se puede deshacer.
- **Edge en modo IE:** abre con Internet Explorer los sitios que indiques, para todos los usuarios, conservando los que ya había. Se puede deshacer.

### 🆕 Modo portátil
- En **Acerca de la app**, **Activar modo portátil** crea la carpeta `datos` junto al programa para llevar ajustes, perfiles e inventario en un pendrive.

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
| `JSCDevAsistente-win-x64.zip` | 91 MB | `53644234BB63B647516D4477F81C62BA48A76836F63531CF978924F5E0D638BA` |
| `AsistenteWindows.exe` (dentro del zip) | 309 KB | `DEED84B0B79D57789B6084D7DA51F5908846316694CAE03EF8B9E9AF09B063BB` |

Si no coincide, no lo ejecutes y vuelve a descargarlo. La app, al actualizarse sola, hace esta misma comprobación antes de instalar.

> Windows SmartScreen puede mostrar un aviso al abrirla por primera vez, porque el programa aún no está firmado digitalmente. Pulsa «Más información» → «Ejecutar de todas formas» solo si descargaste el archivo desde esta página.

## Privacidad
La app no envía informes ni archivos tuyos a ningún servidor. Sus conexiones a internet son las de winget, la comprobación de versiones en GitHub y, solo si pulsas «Medir velocidad», los servidores de Cloudflare. Las contraseñas que pide no se guardan. El inventario incluye nombre, número de serie y dirección MAC de cada equipo.

## Licencia
MIT.
