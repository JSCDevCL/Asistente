namespace AsistenteWindows.Ui;

/// <summary>
/// Textos de ayuda que salen al dejar el ratón encima del símbolo ⓘ o de un botón.
/// Están todos aquí para poder revisarlos y mantenerlos juntos.
/// </summary>
public static class Help
{
    public static string? Module(string title) => ModuleTexts.GetValueOrDefault(title);

    public static string? Card(string title) => CardTexts.GetValueOrDefault(title);

    public static string? Button(string label) => ButtonTexts.GetValueOrDefault(label);

    private static readonly Dictionary<string, string> ModuleTexts = new()
    {
        ["Actualizaciones"] = "Busca los programas instalados que tienen una versión más nueva (usa winget, el instalador de Microsoft). Marca los que quieras y pulsa «Actualizar seleccionados». Con el botón ⋯ de cada fila puedes omitir una versión o no actualizar nunca ese programa.",
        ["Instalar y desinstalar"] = "Busca programas en el catálogo de winget para instalarlos, o elige «Desinstalar» para ver los que ya tienes y quitarlos. Siempre se pide confirmación.",
        ["Apps preinstaladas"] = "Muestra las aplicaciones que vienen con Windows y que se pueden quitar, por ejemplo juegos de cartas o noticias. Se quitan solo para tu usuario y se pueden reinstalar desde Microsoft Store.",
        ["Kit para PC nuevo"] = "Instala de una vez los programas de un perfil (Gamer, Desarrollo, Oficina, Multimedia o el tuyo). Puedes añadir o quitar programas y exportar el perfil para llevarlo a otro equipo.",
        ["Programas de inicio"] = "Los programas con el interruptor activado se abren solos al iniciar sesión y pueden retrasar el arranque. Desactivar uno no lo desinstala y se puede revertir en cualquier momento.",
        ["Información del equipo"] = "Reúne los datos que suele pedir soporte técnico: nombre del equipo, Windows, procesador, memoria, discos y direcciones IP. Puedes copiarlos o guardarlos en un informe.",
        ["Informe para soporte"] = "Junta todo el equipo en un solo texto: hardware, discos, red, drivers con problemas, actualizaciones y errores recientes. Revísalo antes de compartirlo, porque incluye el nombre del equipo y del usuario.",
        ["Salud del equipo"] = "Revisión rápida que no modifica nada: estado del disco, espacio libre, batería, antivirus, reinicios pendientes y errores del sistema de las últimas 24 horas.",
        ["Fallos y pantallazos azules"] = "Muestra los apagados inesperados y pantallazos azules (BSOD) de los últimos 90 días, con el significado del código de error. Úsalo para saber por qué se reinició el equipo.",
        ["Controladores (drivers)"] = "Lista los dispositivos con problemas y los controladores de fabricantes más antiguos. Un driver antiguo no siempre es un problema: actualízalo solo si el dispositivo falla. También puedes respaldarlos.",
        ["Limpieza de disco"] = "Primero calcula cuánto espacio se puede liberar y no borra nada sin tu confirmación. Los archivos temporales son restos de programas que ya no se necesitan.",
        ["Reparación de Windows"] = "Herramientas oficiales de Windows para reparar archivos dañados, la imagen del sistema, Windows Update, la impresión y la hora. Cada acción abre una consola de administrador donde ves el resultado.",
        ["Windows Update"] = "Muestra las actualizaciones pendientes y el historial reciente, e indica si Windows necesita reiniciar. Aquí también puedes reparar Windows Update si se queda atascado.",
        ["Impresoras"] = "Muestra las impresoras instaladas y sus trabajos en cola. Sirve cuando algo se queda «imprimiendo» para siempre: puedes vaciar la cola, enviar una página de prueba o cambiar la predeterminada.",
        ["Procesos y puertos"] = "«Programas en uso» muestra qué programa gasta memoria. «Puertos abiertos» muestra qué programas esperan conexiones: «Visible en la red» significa que otros equipos podrían conectarse.",
        ["Respaldo rápido"] = "Copia tus carpetas importantes y algunos ajustes a otro disco antes de formatear. Lo ideal es un disco externo o un pendrive, no el mismo disco de Windows.",
        ["Tareas programadas"] = "«Mantenimiento automático» programa trabajos que se ejecutan solos, incluso con la app cerrada. «Todas las tareas del equipo» lista las que ya existen en Windows para ejecutarlas, deshabilitarlas o eliminarlas.",
        ["Diagnóstico de red"] = "Comprueba la conexión y corrige los fallos más comunes: caché DNS, dirección IP y pila de red. También muestra las claves de las redes Wi-Fi guardadas.",
        ["Hosts y DNS"] = "El servidor DNS traduce nombres de páginas en direcciones: uno público puede ser más rápido. El archivo hosts asocia nombres con direcciones antes de consultar el DNS. Siempre se guarda una copia antes de modificarlo.",
        ["Seguridad"] = "Revisión básica que solo lee: antivirus, protección en tiempo real, firewall, BitLocker y control de cuentas (UAC). No cambia nada salvo que pulses los botones de Defender.",
        ["Equipos remotos"] = "Consulta y administra otros PC de tu red con tu cuenta de Windows. Necesitas ser administrador del otro equipo y que permita la administración remota.",
        ["Accesos rápidos"] = "Atajos a herramientas de administración de Windows que están difíciles de encontrar. Cada botón abre la herramienta oficial.",
        ["Equipo ASUS"] = "Solo aparece en equipos ASUS. Muestra datos de la placa y la BIOS, los programas de ASUS instalados y sus servicios, y enlaces oficiales de soporte.",
        ["Acerca de la app"] = "Versión de la aplicación, comprobación de actualizaciones y apariencia. La app busca versiones nuevas en las Releases de GitHub del proyecto.",
        ["Registro de actividad"] = "Anota lo que hace la herramienta: sirve para adjuntarlo a un ticket de soporte o para saber qué se hizo y cuándo.",
        ["Privacidad y ajustes"] = "Crea puntos de restauración y activa ajustes de privacidad y del Explorador. Cada interruptor se puede apagar para volver a como estaba. Antes del primer cambio de la sesión se crea un punto de restauración.",
    };

    private static readonly Dictionary<string, string> CardTexts = new()
    {
        ["Apariencia"] = "«Sistema» copia el modo claro u oscuro de Windows y cambia solo cuando tú lo cambias. «Oscuro» y «Claro» lo fijan a mano.",
        ["Consultar garantía"] = "Abre la página oficial de ASUS para consultar la garantía. Copia antes el número de serie de la tarjeta de arriba y pégalo allí.",
        ["Controladores y BIOS"] = "Abre la búsqueda de soporte de ASUS para tu modelo. Descarga los controladores solo de ahí.",
        ["Detectar en ASUS"] = "Abre el centro de descargas de ASUS, que puede detectar tu producto con su agente de soporte. Pide permiso para leer el número de serie.",
        ["Reiniciar en la BIOS"] = "Reinicia el equipo y entra directo a la configuración de la BIOS. Guarda tu trabajo antes: el equipo se reinicia de inmediato.",
        ["Temporales de Windows"] = "Vacía la carpeta de archivos temporales del propio Windows. Es seguro: Windows los vuelve a crear cuando los necesita. Pide administrador.",
        ["Caché de Windows Update"] = "Borra las descargas de actualizaciones que ya se instalaron y siguen ocupando espacio. Pide administrador.",
        ["Liberador de espacio de Windows"] = "Abre la herramienta oficial de Windows, que tiene más categorías, como archivos de instalaciones anteriores.",
        ["Volcados (.dmp)"] = "Son archivos que Windows guarda cuando hay un pantallazo azul. Un técnico puede analizarlos con WinDbg para saber qué falló.",
        ["Copia de seguridad de los drivers"] = "Exporta todos los controladores de terceros instalados a una carpeta del Escritorio, para poder reinstalarlos sin internet tras formatear.",
        ["Administrador de dispositivos"] = "Abre la herramienta de Windows donde puedes actualizar, desactivar o volver atrás un controlador. «Buscar cambios» obliga a Windows a detectar el hardware de nuevo.",
        ["Limpiar caché DNS"] = "Borra la memoria de direcciones que guarda Windows. Úsalo cuando una página no abre o apunta a una dirección antigua. No corta la conexión.",
        ["Renovar la dirección IP"] = "Pide al router una dirección nueva. La red se corta unos segundos. Pide administrador.",
        ["Restablecer la red"] = "Reinicia los componentes de red de Windows (Winsock y TCP/IP). Es el último recurso: se pierden ajustes de red personalizados y exige reiniciar el equipo.",
        ["Mantenimiento de Defender"] = "«Actualizar firmas» descarga la lista más nueva de virus conocidos. «Análisis rápido» revisa las zonas más comunes y tarda unos minutos.",
        ["Instalar actualizaciones"] = "Abre Windows Update para buscar e instalar lo pendiente. «Buscar ahora» lo comprueba sin salir de la app.",
        ["Reparar Windows Update"] = "Cuando se queda atascado o falla siempre: reinicia sus servicios y renombra las carpetas de caché. Es seguro, pero conviene reiniciar después.",
        ["Comprobar archivos del sistema (SFC)"] = "Busca archivos de Windows dañados y los repara con copias guardadas. Puede tardar varios minutos.",
        ["Reparar la imagen de Windows (DISM)"] = "Repara el almacén de copias que usa SFC. Úsalo si SFC no consigue reparar. Necesita internet.",
        ["Analizar el disco del sistema (CHKDSK)"] = "Solo revisa el disco en caliente: no repara nada ni reinicia el equipo.",
        ["Reiniciar Windows Update"] = "Detiene y vuelve a iniciar los servicios de actualización. Útil para actualizaciones atascadas.",
        ["Reiniciar la cola de impresión"] = "Detiene el servicio de impresión, borra los trabajos pendientes de todas las impresoras y lo vuelve a iniciar.",
        ["Sincronizar la hora"] = "Ajusta el reloj con un servidor de internet. Corrige errores de certificados o de inicio de sesión causados por un reloj desfasado.",
        ["Actualizar directivas de grupo"] = "Vuelve a aplicar las reglas que impone una empresa o un dominio. Solo tiene efecto en equipos unidos a un dominio.",
        ["Servicios"] = "Abre la lista de servicios de Windows, programas que corren en segundo plano. Ten cuidado al detenerlos.",
        ["Visor de eventos"] = "Abre el registro de Windows con avisos y errores del sistema y de los programas.",
        ["Administración de discos"] = "Abre la herramienta de particiones y unidades. Ten cuidado: desde ahí se puede formatear.",
        ["Administrador de tareas"] = "Muestra los procesos, el rendimiento y los programas de inicio en tiempo real.",
        ["Conexiones de red"] = "Abre la lista de adaptadores de red, donde se pueden desactivar o cambiar sus propiedades.",
        ["Programas y características"] = "Abre el panel de control clásico para desinstalar programas y activar características de Windows.",
        ["Propiedades del sistema"] = "Abre el nombre del equipo, el dominio, el acceso remoto y la protección del sistema.",
        ["Firewall de Windows"] = "Abre las reglas del firewall, que decide qué conexiones pueden entrar y salir del equipo.",
    };

    private static readonly Dictionary<string, string> ButtonTexts = new()
    {
        ["Volver a leer"] = "Vuelve a consultar el equipo y actualiza los datos de esta pantalla.",
        ["Volver a generar"] = "Genera el informe de nuevo con los datos actuales.",
        ["Revisar de nuevo"] = "Repite la revisión. No modifica nada.",
        ["Copiar informe para IA"] = "Copia el informe con un texto de ayuda para pegarlo en un asistente de IA. Revísalo antes: puede incluir el nombre del equipo.",
        ["Copiar para IA"] = "Copia un resumen de esta pantalla con un texto de ayuda para pegarlo en un asistente de IA. Revísalo antes: puede incluir el nombre del equipo.",
        ["Copiar informe"] = "Copia el informe como texto, para pegarlo en un correo o un ticket.",
        ["Guardar informe"] = "Guarda el informe como archivo de texto en tu Escritorio.",
        ["Guardar en el Escritorio"] = "Guarda el informe como archivo de texto en tu Escritorio.",
        ["Instalar seleccionados"] = "Instala los programas marcados, de uno en uno. Se pide confirmación antes.",
        ["Quitar seleccionadas"] = "Quita las aplicaciones marcadas para tu usuario. Se pide confirmación y se crea un punto de restauración.",
        ["Añadir"] = "Agrega a la lista lo que escribiste en la caja.",
        ["Exportar"] = "Guarda este perfil en un archivo del Escritorio para llevarlo a otro PC.",
        ["Importar"] = "Reemplaza este perfil con el archivo exportado que está en tu Escritorio.",
        ["Restablecer perfil"] = "Devuelve este perfil a la lista de programas con la que viene de fábrica.",
        ["Probar conexión"] = "Hace ping al router y a internet y comprueba que el DNS resuelve nombres. Te dice en qué punto falla.",
        ["Ver redes guardadas"] = "Lista las redes Wi-Fi que este equipo recuerda. La clave solo se muestra cuando la pides.",
        ["Código QR"] = "Genera un código QR de la red para que otro dispositivo se conecte escaneándolo con la cámara.",
        ["Mostrar clave"] = "Muestra la contraseña de esa red Wi-Fi. No se guarda en el registro de la app.",
        ["Vaciar cola"] = "Quita los trabajos pendientes de esta impresora.",
        ["Reiniciar cola"] = "Reinicia el servicio de impresión y cancela los trabajos pendientes de todas las impresoras.",
        ["Prueba"] = "Envía una página de prueba a esta impresora.",
        ["Predeterminada"] = "Hace que Windows use esta impresora por defecto.",
        ["Impresoras de Windows"] = "Abre la pantalla de impresoras de Configuración de Windows.",
        ["Buscar ahora"] = "Pide a Windows Update que busque actualizaciones sin salir de la app.",
        ["Abrir Windows Update"] = "Abre Windows Update en Configuración.",
        ["Respaldar"] = "Exporta los controladores a una carpeta del Escritorio.",
        ["Buscar cambios"] = "Obliga a Windows a detectar de nuevo el hardware conectado.",
        ["Seguridad de Windows"] = "Abre la aplicación Seguridad de Windows.",
        ["Análisis rápido"] = "Lanza un análisis rápido de virus con Microsoft Defender. Tarda unos minutos.",
        ["Actualizar firmas"] = "Descarga la lista más reciente de virus conocidos para Defender.",
        ["Actualizar discos"] = "Vuelve a buscar los discos y pendrives conectados.",
        ["Hacer el respaldo"] = "Copia lo marcado al destino elegido. Los archivos del destino no se borran.",
        ["Guardar cambios"] = "Guarda el archivo hosts. Antes se hace una copia para poder restaurarlo.",
        ["Recargar"] = "Descarta lo que escribiste y vuelve a leer el archivo hosts.",
        ["Restaurar la copia"] = "Devuelve el archivo hosts a como estaba antes de tu último guardado.",
        ["Automático (DHCP)"] = "Usa el servidor DNS que entrega tu router. Es la configuración normal.",
        ["Cloudflare 1.1.1.1"] = "Usa el DNS público de Cloudflare, rápido y centrado en la privacidad. Se aplica a todos los adaptadores conectados.",
        ["Google 8.8.8.8"] = "Usa el DNS público de Google. Se aplica a todos los adaptadores conectados.",
        ["Quad9 9.9.9.9"] = "Usa el DNS público de Quad9, que bloquea sitios maliciosos conocidos. Se aplica a todos los adaptadores conectados.",
        ["Consultar"] = "Pregunta al otro equipo por su sistema, modelo, usuario, disco y tiempo encendido.",
        ["Carpeta C$"] = "Abre el disco C: del otro equipo por la red. Necesitas ser administrador de él.",
        ["Asistencia remota"] = "Abre la Asistencia remota de Windows para ver o controlar el otro equipo.",
        ["Cancelar reinicio"] = "Cancela un reinicio programado en el otro equipo, si aún está en cuenta atrás.",
        ["Ejecutar ahora"] = "Lanza este trabajo ahora mismo, sin esperar a su horario.",
        ["Comprobar actualizaciones"] = "Busca si hay una versión nueva de JSCDev Asistente en GitHub.",
        ["Cerrar"] = "Cierra todos los procesos de este programa. Guarda tu trabajo antes: se pierde lo que no esté guardado.",
        ["Eliminar"] = "Elimina esta tarea de Windows. Se pide confirmación.",
        ["Analizar"] = "Calcula cuánto espacio se puede liberar sin borrar nada.",
        ["Limpiar lo marcado"] = "Borra lo que marcaste. Primero conviene pulsar «Analizar».",
    };
}
