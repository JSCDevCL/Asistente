# JSCDev Asistente

**JSCDev Asistente** es una aplicación para Windows que junta en un solo lugar las tareas de mantenimiento y de soporte técnico que normalmente exigen abrir diez herramientas distintas: actualizar programas, revisar la salud del equipo, limpiar el disco, ver qué consume memoria, diagnosticar la red y más.

Está pensada para el uso diario y para quien da soporte a otras personas: todo está en español, con explicaciones breves en cada pantalla, y las acciones delicadas siempre piden confirmación antes de ejecutarse.

![Pantalla de inicio](docs/img/inicio.png)

---

## ¿Qué puedo hacer con ella?

Las funciones están agrupadas en el menú de la izquierda. Cada una explica en una línea qué hace y qué toca.

### Programas

| Módulo | Para qué sirve |
|---|---|
| **Actualizaciones** | Muestra qué programas tienen versión nueva (usa `winget`), con su icono. Puedes actualizar uno, varios o todos. |
| **Instalar y desinstalar** | Busca programas en el catálogo de winget y los instala o los quita con casillas. |
| **Kit para PC nuevo** | Perfiles de instalación listos (Gamer, Desarrollo, Oficina, Multimedia, o el tuyo). Eliges un perfil y se instala todo de una vez. Se pueden exportar para llevarlos a otro PC. |
| **Programas de inicio** | Qué arranca con Windows, con su icono; permite activar o desactivar cada programa. |

<sub>Pulsa en el nombre para ver la captura.</sub>

<details>
<summary><b>Actualizaciones</b></summary>

![Actualizaciones](docs/img/actualizaciones.png)

</details>

<details>
<summary><b>Instalar y desinstalar</b></summary>

![Instalar y desinstalar](docs/img/instalar.png)

</details>

<details>
<summary><b>Kit para PC nuevo</b></summary>

![Kit para PC nuevo](docs/img/kit.png)

</details>

<details>
<summary><b>Programas de inicio</b></summary>

![Programas de inicio](docs/img/inicio-programas.png)

</details>


### Diagnóstico

| Módulo | Para qué sirve |
|---|---|
| **Información del equipo** | Los datos que suele pedir soporte (modelo, procesador, memoria, discos, direcciones IP), con botón para copiar o guardar el informe. |
| **Informe para soporte** | Todo el equipo en un solo texto, con un botón «Copiar para IA» que añade un prompt para consultar a un asistente. |
| **Salud del equipo** | Estado del disco, espacio, batería, antivirus, reinicios pendientes y los errores del sistema con su detalle. |
| **Fallos y pantallazos azules** | Apagados inesperados y BSOD de los últimos meses, con el significado de cada código de error. |
| **Controladores** | Dispositivos con problemas y drivers antiguos; permite respaldar los drivers. |

<sub>Pulsa en el nombre para ver la captura.</sub>

<details>
<summary><b>Información del equipo</b></summary>

![Información del equipo](docs/img/info.png)

</details>

<details>
<summary><b>Informe para soporte</b></summary>

![Informe para soporte](docs/img/informe.png)

</details>

<details>
<summary><b>Salud del equipo</b></summary>

![Salud del equipo](docs/img/salud.png)

</details>

<details>
<summary><b>Fallos y pantallazos azules</b></summary>

![Fallos y pantallazos azules](docs/img/fallos.png)

</details>

<details>
<summary><b>Controladores</b></summary>

![Controladores](docs/img/controladores.png)

</details>


### Mantenimiento

| Módulo | Para qué sirve |
|---|---|
| **Limpieza de disco** | Primero calcula cuánto se puede liberar; no borra nada sin tu confirmación. |
| **Reparación de Windows** | SFC, DISM y reparación de impresión, entre otras. |
| **Windows Update** | Actualizaciones pendientes, historial y reparación del servicio. |
| **Impresoras** | Reiniciar la cola, vaciar trabajos atascados, página de prueba y cambiar la predeterminada. |
| **Procesos y puertos** | Qué programa gasta memoria (con su icono) y qué puertos tiene abiertos; indica si un puerto es visible desde la red. |
| **Respaldo rápido** | Copia tus carpetas importantes a otro disco o a un pendrive. |
| **Tareas programadas** | Programa mantenimiento automático y consulta **todas** las tareas del equipo: puedes ejecutarlas, deshabilitarlas o eliminarlas. |

<sub>Pulsa en el nombre para ver la captura.</sub>

<details>
<summary><b>Limpieza de disco</b></summary>

![Limpieza de disco](docs/img/limpieza.png)

</details>

<details>
<summary><b>Reparación de Windows</b></summary>

![Reparación de Windows](docs/img/reparacion.png)

</details>

<details>
<summary><b>Windows Update</b></summary>

![Windows Update](docs/img/winupdate.png)

</details>

<details>
<summary><b>Impresoras</b></summary>

![Impresoras](docs/img/impresoras.png)

</details>

<details>
<summary><b>Procesos y puertos</b></summary>

![Procesos y puertos](docs/img/procesos.png)

</details>

<details>
<summary><b>Respaldo rápido</b></summary>

![Respaldo rápido](docs/img/respaldo.png)

</details>

<details>
<summary><b>Tareas programadas</b></summary>

![Tareas programadas](docs/img/tareas.png)

</details>


### Red y seguridad

| Módulo | Para qué sirve |
|---|---|
| **Diagnóstico de red** | Prueba la conexión, limpia el caché DNS, renueva la IP, restablece la red y muestra las redes Wi-Fi guardadas (con código QR para compartirlas). |
| **Hosts y DNS** | Cambia el servidor DNS con un clic y edita el archivo `hosts` con copia de seguridad automática. |
| **Seguridad** | Revisa Defender, firewall, BitLocker y UAC; permite actualizar firmas o lanzar un análisis. |
| **Equipos remotos** | Consulta, abre y reinicia otros equipos de tu red. |

<sub>Pulsa en el nombre para ver la captura.</sub>

<details>
<summary><b>Diagnóstico de red</b></summary>

![Diagnóstico de red](docs/img/red.png)

</details>

<details>
<summary><b>Hosts y DNS</b></summary>

![Hosts y DNS](docs/img/hosts.png)

</details>

<details>
<summary><b>Seguridad</b></summary>

![Seguridad](docs/img/seguridad.png)

</details>

<details>
<summary><b>Equipos remotos</b></summary>

![Equipos remotos](docs/img/remotos.png)

</details>


### Herramientas

- **Accesos rápidos** a herramientas de Windows.
- **Equipo ASUS** (aparece solo en equipos ASUS): número de serie, garantía, versión de BIOS, servicios y buscadores de drivers.

<sub>Pulsa en el nombre para ver la captura.</sub>

<details>
<summary><b>Accesos rápidos</b></summary>

![Accesos rápidos](docs/img/accesos.png)

</details>

<details>
<summary><b>Equipo ASUS</b></summary>

![Equipo ASUS](docs/img/asus.png)

</details>


---

## Cómo usarla

1. Descarga el archivo `JSCDevAsistente-win-x64.zip` desde la sección **Releases**.
2. Descomprímelo en cualquier carpeta (puede ser un pendrive: es portátil y no necesita instalación).
3. Abre `AsistenteWindows.exe`. Windows pedirá **permisos de administrador**; son necesarios para actualizar programas sin interrupciones y para varias funciones de mantenimiento.
4. Elige un módulo en el menú o en la pantalla de inicio.

**Requisitos:** Windows 10 (versión 2004 o posterior) o Windows 11, de 64 bits. No hace falta instalar .NET ni nada adicional.

### Avisos y confirmaciones

- Tras cada acción aparece un **aviso breve** arriba (verde si salió bien, naranja o rojo si hubo problema) que se cierra solo.
- Antes de algo que no se puede deshacer, como eliminar tareas o cerrar programas, la app pide **confirmación**.
- Todo lo que hace la app queda anotado en **Registro de actividad** (menú inferior).

### Tema claro u oscuro

Por defecto la app **sigue el modo de Windows**: si cambias Windows a claro u oscuro, la app lo copia, incluso con ella abierta. En **Acerca de la app** también puedes fijar el tema en Oscuro o Claro.

### Actualizar la propia aplicación

En **Acerca de la app** pulsa **Comprobar actualizaciones**. Si hay una versión nueva, la app te lo indica con sus novedades y un botón **Actualizar**: descarga la versión, comprueba su integridad, se reemplaza a sí misma y se vuelve a abrir. No tienes que configurar nada. Las versiones se publican en las [Releases del proyecto](https://github.com/JSCDevCL/Asistente/releases), y cuando hay una nueva el menú lo marca con «(nueva versión)».

---

## Privacidad

- La app **no envía datos tuyos a ningún servidor**. Los informes y copias para IA solo se copian a tu portapapeles o se guardan en tu Escritorio, y tú decides qué hacer con ellos.
- Las únicas conexiones a internet son las de `winget` (para buscar y descargar programas) y la comprobación de versiones nuevas en GitHub.
- Sus ajustes se guardan en `%LOCALAPPDATA%\JSCDevAsistente`.

---

## Compilar desde el código

Requiere el SDK de .NET 10 y Windows App SDK. Para generar la versión portátil:

```powershell
.\Publicar.ps1
```

El resultado queda en `publicar\JSCDevAsistente-win-x64.zip`.

---

## ⚠️ Aviso: fase de desarrollo

JSCDev Asistente **está en fase de desarrollo**. Algunas funciones podrían tener problemas, comportarse de forma inesperada o requerir mejoras, sobre todo las que modifican el sistema (tareas programadas, cambios de DNS o del archivo `hosts`, cierre de procesos, respaldos, reparaciones y acciones sobre equipos remotos).

- Úsala bajo tu propia responsabilidad y, antes de hacer cambios importantes, **haz una copia de seguridad** de tus datos.
- La app se ofrece «tal cual», sin garantía de ningún tipo.
- Si encuentras un fallo o tienes una idea de mejora, avisa para poder corregirlo.

Las capturas de este documento fueron editadas para ocultar datos personales.

## Licencia

Este proyecto se distribuye bajo la [licencia MIT](LICENSE): puedes usarlo, copiarlo y modificarlo libremente, conservando el aviso de copyright.

---

<sub>© JSCDevCL. «Windows», «ASUS» y los demás nombres citados pertenecen a sus respectivos dueños.</sub>
