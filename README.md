# JSCDev Asistente

**JSCDev Asistente** es una aplicación para Windows que junta en un solo lugar las tareas de mantenimiento y de soporte técnico que normalmente exigen abrir diez herramientas distintas: actualizar programas, revisar la salud del equipo, limpiar el disco, ver qué consume memoria, diagnosticar la red y más.

Está pensada para el uso diario y para quien da soporte a otras personas: todo está en español, con explicaciones breves en cada pantalla, y las acciones delicadas siempre piden confirmación antes de ejecutarse.

![Pantalla de inicio](docs/img/inicio.png)

---

## ¿Qué puedo hacer con ella?

La pantalla de inicio muestra en vivo el uso de **procesador, memoria, red y disco**.

Las funciones están agrupadas en el menú de la izquierda. Cada una explica en una línea qué hace y qué toca. El menú tiene un **buscador** y cada grupo se **pliega** al pulsar su nombre.

### Programas

| Módulo | Para qué sirve |
|---|---|
| **Actualizaciones** | Muestra qué programas tienen versión nueva (usa `winget`), con su icono. Puedes actualizar uno, varios o todos, y también omitir una versión o no actualizar nunca un programa. |
| **Instalar y desinstalar** | Busca programas en el catálogo de winget y los instala o los quita con casillas. Al desinstalar, avisa de las carpetas que el programa dejó atrás y te deja moverlas a la papelera. |
| **Apps preinstaladas** | Quita para tu usuario las aplicaciones que trae Windows (noticias, juegos, Clipchamp…), separando las que conviene revisar antes. Se reinstalan desde Microsoft Store. |
| **Kit para PC nuevo** | Perfiles de instalación listos (Gamer, Desarrollo, Oficina, Multimedia, o el tuyo). Eliges un perfil y se instala todo de una vez. Se pueden exportar para llevarlos a otro PC. Incluye un acceso a la descarga oficial de RustDesk, para control remoto. |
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
<summary><b>Apps preinstaladas</b></summary>

![Apps preinstaladas](docs/img/preinstaladas.png)

</details>

<details>
<summary><b>Kit para PC nuevo</b></summary>

![Kit para PC nuevo](docs/img/kit.png)

</details>

<details>
<summary><b>Programas de inicio</b></summary>

![Programas de inicio](docs/img/inicio-programas.png)

</details>


### Despliegue

Para preparar varios equipos escribiendo lo menos posible.

| Módulo | Para qué sirve |
|---|---|
| **Preparar este equipo** | Ejecuta en un solo paso lo ya guardado: impresoras y unidades, iconos, Java, Edge, kit y, al final, la unión al dominio. La contraseña se pide al empezar y no se guarda. |
| **Unir a un dominio** | Une equipos a un dominio de Active Directory uno tras otro: guarda dominio, unidad organizativa, DNS y kit, y pone el nombre que escribas, uno correlativo o el de una lista por número de serie. La contraseña se pide cada vez y no se guarda. Lleva un inventario en CSV. |
| **Iconos para usuarios** | Copia al escritorio los accesos directos preparados en la carpeta «iconos» o en una carpeta compartida, para todos los usuarios o para uno. |
| **Configurar Java** | Para Java 8: desactiva las actualizaciones automáticas y agrega sitios permitidos para todos los usuarios, conservando los que ya había. Se puede deshacer. |
| **Edge en modo IE** | Abre en modo Internet Explorer los sitios que indiques, para todos los usuarios, conservando los que ya había. Se puede deshacer. |
| **Impresoras y unidades** | Conecta impresoras compartidas para todos los usuarios y unidades de red al iniciar sesión. Una unidad marcada con `*` pide usuario y contraseña, que no se guardan. Se puede deshacer. |

<sub>Pulsa en el nombre para ver la captura.</sub>

<details>
<summary><b>Preparar este equipo</b></summary>

![Preparar este equipo](docs/img/preparar.png)

</details>

<details>
<summary><b>Unir a un dominio</b></summary>

![Unir a un dominio](docs/img/dominio.png)

</details>

<details>
<summary><b>Iconos para usuarios</b></summary>

![Iconos para usuarios](docs/img/iconos.png)

</details>

<details>
<summary><b>Configurar Java</b></summary>

![Configurar Java](docs/img/java.png)

</details>

<details>
<summary><b>Edge en modo IE</b></summary>

![Edge en modo IE](docs/img/edge-ie.png)

</details>

<details>
<summary><b>Impresoras y unidades</b></summary>

![Impresoras y unidades](docs/img/recursos.png)

</details>


### Diagnóstico

| Módulo | Para qué sirve |
|---|---|
| **Información del equipo** | Los datos que suele pedir soporte (modelo, procesador, memoria, discos, direcciones IP), con botón para copiar o guardar el informe. |
| **Informe para soporte** | Todo el equipo en un solo texto, con un botón «Copiar para IA» que añade un prompt para consultar a un asistente. |
| **Salud del equipo** | Estado del disco, espacio, batería, antivirus, reinicios pendientes y los errores del sistema con su detalle. También lee las temperaturas que el equipo entrega (discos, gráfica NVIDIA y placa). |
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
| **Privacidad y ajustes** | Crea puntos de restauración y activa o deshace ajustes de privacidad y del Explorador (publicidad, diagnóstico, extensiones de archivo, menú contextual clásico). |
| **Limpieza de disco** | Primero calcula cuánto se puede liberar; no borra nada sin tu confirmación. Ahora también limpia la caché de Chrome, Edge, Brave, Vivaldi y Firefox, sin tocar contraseñas, sesiones ni historial. |
| **Archivos grandes y duplicados** | Encuentra lo que más espacio ocupa y los archivos repetidos en una carpeta o en todo el disco. Lo que borres va a la papelera, y nunca deja eliminar todas las copias de un archivo. |
| **Reparación de Windows** | SFC, DISM y reparación de impresión, entre otras. |
| **Windows Update** | Actualizaciones pendientes, historial y reparación del servicio. |
| **Impresoras** | Reiniciar la cola, vaciar trabajos atascados, página de prueba y cambiar la predeterminada. |
| **Procesos y puertos** | Qué programa gasta memoria (con su icono) y qué puertos tiene abiertos; indica si un puerto es visible desde la red. |
| **Respaldo rápido** | Copia tus carpetas importantes a otro disco o a un pendrive. También respalda y restaura favoritos de Chrome y Edge, firmas de correo, unidades e impresoras de red. |
| **Tareas programadas** | Programa mantenimiento automático y consulta **todas** las tareas del equipo: puedes ejecutarlas, deshabilitarlas o eliminarlas. |

<sub>Pulsa en el nombre para ver la captura.</sub>

<details>
<summary><b>Privacidad y ajustes</b></summary>

![Privacidad y ajustes](docs/img/ajustes.png)

</details>

<details>
<summary><b>Limpieza de disco</b></summary>

![Limpieza de disco](docs/img/limpieza.png)

</details>

<details>
<summary><b>Archivos grandes y duplicados</b></summary>

![Archivos grandes y duplicados](docs/img/duplicados.png)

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
| **Diagnóstico de red** | Prueba la conexión, limpia el caché DNS, renueva la IP, restablece la red y muestra las redes Wi-Fi guardadas (con código QR para compartirlas). Mide además la velocidad de Internet: latencia, bajada y subida. |
| **Hosts y DNS** | Cambia el servidor DNS con un clic y edita el archivo `hosts` con copia de seguridad automática. |
| **Seguridad** | Revisa Defender, firewall, BitLocker y UAC; permite actualizar firmas o lanzar un análisis. |
| **Equipos remotos** | Consulta, abre y reinicia otros equipos de tu red. Trae la lista del dominio, saca un inventario a CSV, compara con el anterior, busca un programa en todos y enciende equipos con Wake-on-LAN. |
| **Virus y amenazas** | Analiza con Microsoft Defender (rápido, completo, una carpeta o sin conexión) y revisa lo que causa los avisos falsos de «tu equipo tiene virus»: notificaciones de páginas, extensiones, arranques, accesos directos y exclusiones. Solo quita lo que marques. Mientras analiza muestra el tiempo, la actividad de Defender y permite cancelar. Si Defender está desactivado, ayuda a activarlo, también junto a otro antivirus. 🆕 *Nuevo en v1.5.2: activar Defender* |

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

<details>
<summary><b>Virus y amenazas</b> 🆕</summary>

![Virus y amenazas](docs/img/amenazas.png)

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

### Modo portátil

En **Acerca de la app** pulsa **Activar modo portátil**: se crea la carpeta `datos` junto al programa y ahí quedan ajustes, perfiles, kit e inventario, para llevarlos en un pendrive. El registro y los valores originales de cada equipo se guardan en una subcarpeta propia. Para volver atrás, borra la carpeta `datos`.

### Novedades de cada versión

Las herramientas nuevas llevan una etiqueta **Nuevo** en el menú lateral. Desaparece cuando abres la herramienta por primera vez, y así con cada versión.

### Ayuda en pantalla

Junto al título de cada pantalla y de muchas acciones hay un símbolo **ⓘ**: deja el ratón encima un momento y se explica para qué sirve. Los botones también muestran una leyenda al pasar el ratón.

### Avisos y confirmaciones

- Tras cada acción aparece un **aviso breve** arriba (verde si salió bien, naranja o rojo si hubo problema) que se cierra solo.
- Antes de algo que no se puede deshacer, como eliminar tareas o cerrar programas, la app pide **confirmación**.
- Todo lo que hace la app queda anotado en **Registro de actividad** (menú inferior).

### Tema claro u oscuro

Por defecto la app **sigue el modo de Windows**: si cambias Windows a claro u oscuro, la app lo copia, incluso con ella abierta. En **Acerca de la app** también puedes fijar el tema en Oscuro o Claro.

### Ignorar actualizaciones

En **Actualizaciones**, el botón **⋯** de cada programa permite **omitir esa versión** o **no actualizarlo nunca** (también lo fija en winget). Para arrepentirte, pulsa el enlace «actualización ignorada» que aparece arriba y elige «Volver a mostrar».

### Actualizar la propia aplicación

Al abrir la app, si hay una versión nueva, aparece un **aviso** (una sola vez por versión; «Más tarde» no vuelve a molestar).

<details>
<summary><b>Aviso de versión nueva</b></summary>

![Aviso de versión nueva](docs/img/aviso-version.png)

</details>

En **Acerca de la app** pulsa **Comprobar actualizaciones**. Si hay una versión nueva, la app muestra sus **novedades con formato** y un botón **Actualizar**: descarga la versión, comprueba su integridad, se reemplaza a sí misma y se vuelve a abrir. No tienes que configurar nada. Las versiones se publican en las [Releases del proyecto](https://github.com/JSCDevCL/Asistente/releases), y cuando hay una nueva el menú lo marca con «(nueva versión)».

<details>
<summary><b>Novedades de la versión en la app</b></summary>

![Novedades de la versión](docs/img/notas-version.png)

</details>

---

## Privacidad

- La app **no envía datos tuyos a ningún servidor**. Los informes y copias para IA solo se copian a tu portapapeles o se guardan en tu Escritorio, y tú decides qué hacer con ellos.
- Las conexiones a internet son las de `winget` (para buscar y descargar programas), la comprobación de versiones nuevas en GitHub y, solo si pulsas «Medir velocidad», los servidores de Cloudflare (`speed.cloudflare.com`), que ven tu dirección IP.
- **Virus y amenazas** lee en tu equipo los permisos y extensiones de los navegadores de todos los usuarios. No los envía a ningún sitio; el informe solo se copia si pulsas «Copiar para IA».
- Sus ajustes se guardan en `%LOCALAPPDATA%\JSCDevAsistente`, o en la carpeta `datos` junto al programa en modo portátil.
- Las contraseñas que pide (dominio, carpeta compartida o unidad de red) se usan en el momento y **no se guardan**.
- Los inventarios incluyen nombre, número de serie, direcciones IP y MAC, usuario y programas instalados de cada equipo: trata esos archivos como documentos internos.
- El inventario de otros equipos puede generar una alerta de seguridad: hazlo con autorización de quien administra la red.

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
