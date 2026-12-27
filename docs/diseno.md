# inSPYct: diseño

Fecha: 2026-12-26. Versión 1, terminada.

## 1. Qué es y por qué

Una aplicación para Windows que revisa la seguridad de una computadora, explica cada resultado en palabras simples y ayuda a resolverlo sin salir de su ventana.

Ya hay herramientas que revisan mucho, pero muestran datos para gente técnica. inSPYct es para alguien que no sabe de seguridad y se pregunta: *¿alguien entra a mi computadora?, ¿me ven?, ¿estoy protegido?*

**Nombre:** inSPYct, que es *inspect* (inspeccionar) con *SPY* (espía) adentro.

**Eslogan:** *Who's watching?*, siempre debajo del nombre. En español, *¿Quién te está mirando?*.

**Cómo se escribe:** `inSPYct` en pantalla, con **SPY** en otro color. El archivo es `inSPYct.exe`, y la carpeta y el repositorio, `inspyct`.

### Objetivos
- Una persona sin conocimientos aprieta un botón y entiende el resultado.
- Todo en una sola ventana, incluido el antivirus de Windows.
- Cada problema trae una solución.
- Inglés por defecto y español. Tema claro y oscuro.

### Lo que no hace
- No es un antivirus propio: maneja el de Windows.
- No vigila en segundo plano: revisa cuando se lo piden.
- No lee documentos, historial de navegación, contraseñas ni cookies.
- No manda nada a internet. La única descarga posible es la actualización del antivirus, y la hace Windows.

### Lo que la haría un fracaso
- Decir "estás a salvo". Siempre dice "no encontré señales".
- Asustar con cosas normales: tener TeamViewer no es una alarma por sí solo.
- Ocultar lo que no pudo revisar.
- Romper algo al intentar arreglarlo.

## 2. Caminos que se compararon

| Camino | A favor | En contra |
|---|---|---|
| **Programa en C# (elegido)** | Lee Windows directamente, se entrega como un solo archivo, se parece a Java | Hay que instalar una herramienta de desarrollo nueva |
| Programa en Python | Lenguaje ya usado en Apuntero y Avisame | Los ejecutables hechos con Python tienen más riesgo de que un antivirus los marque por error |
| Juntar herramientas ajenas | Menos código | Cada una con su licencia, su idioma y su formato; no sería simple |

## 3. Cómo se ve

### Pantalla de bienvenida
Antes de empezar, un texto aclara para qué es la app y que todo es privado. Aparece la primera vez y se puede volver a abrir desde **Privacy**. Dice, en palabras simples:

1. **Para qué es:** buscar señales de que alguien entra a la computadora, te mira o te escucha, y ayudarte a resolverlo.
2. **Todo queda acá:** ningún dato sale de la computadora. La app no se conecta a internet, no pide cuenta y no comparte los resultados.
3. **Qué no lee:** documentos, mensajes, fotos, contraseñas ni historial de navegación.
4. **Nada cambia sin tu permiso.**
5. **Qué no puede prometer:** ningún programa puede asegurar que una computadora esté limpia.

Con una aclaración necesaria para que sea verdad: el antivirus es de Windows y sigue la configuración de Windows, que puede incluir mandarle a Microsoft archivos sospechosos.

### Ventana principal

```
+--------------------------------------------------------------+
|  inSPYct                                   EN | ES    (tema) |
|  Who's watching?                                             |
|  [ Check ]   [ Antivirus ]   [ Timeline ]                    |
|                                                              |
|   2 to fix   3 to look at   41 good   1 couldn't check       |
|   [####======......................................--]       |
|                                                              |
|   (x) Can someone get in?              1 to fix          >   |
|   (!) Can someone see or hear me?      2 to look at      >   |
|   (v) Is something hidden?             All good          >   |
|   (v) Is my browser clean?             All good          >   |
|   (!) Who is it talking to?            1 to look at      >   |
|   (x) Is it protected?                 1 to fix          >   |
|                                                              |
|                      [ Check again ]                         |
+--------------------------------------------------------------+
```

Al abrir una pregunta se ven sus resultados, los problemas primero:

```
(x) AnyDesk lets people in without asking
    Anyone with the password can control this computer,
    even when nobody is here.
    [ Turn it off ]   [ I know about it ]   [ Details ]
```

- **Estados:** resolver (rojo), mirar (amarillo), bien (verde) y no se pudo revisar (gris). Cada uno tiene ícono y texto además del color, para quien no distingue colores.
- **Detalle técnico:** siempre plegado. Ahí van rutas, puertos y fechas exactas.

### Gráficos
Solo dos, porque ayudan a entender:
1. **El ojo**, que es también el logo. Mientras revisa, mira de un lado a otro. Al terminar, el anillo del iris se divide según cuánto hay para resolver, para mirar, bien y sin revisar, con los números al lado. Reemplaza a la barra del dibujo de arriba.
2. **Línea de tiempo**, que ordena por fecha lo que pasó.

No habrá puntaje del tipo "87 de 100": parece exacto y no significa nada.

### Idioma y tema
- Arranca en inglés. El selector `EN | ES` está siempre a la vista y el cambio es inmediato.
- Tema claro, oscuro o igual que Windows. Por defecto, igual que Windows.
- La elección se recuerda.

## 4. Qué revisa

**Admin** indica que Windows exige permiso de administrador. Comprobado en Windows 11 la lectura de cámara, micrófono, sesiones de Escritorio remoto, tareas, puertos, firewall, usuarios, arranques WMI, arranque seguro y notificaciones de Chrome y Edge. También que las exclusiones del antivirus y los inicios de sesión no se pueden leer sin administrador.

### ¿Puede entrar alguien?
| Chequeo | Admin | Cuándo avisa |
|---|---|---|
| Programas de acceso remoto: TeamViewer, AnyDesk, RustDesk, ScreenConnect, UltraViewer, Supremo, VNC, Chrome Remote Desktop, Splashtop, LogMeIn, Radmin, Ammyy | No | Mirar si hay alguno; resolver si permite entrar sin nadie presente |
| Conexiones pasadas de TeamViewer y AnyDesk | No | Mirar, con fecha y quién |
| Escritorio remoto encendido, y sesiones anteriores | No | Mirar; resolver si no exige identificarse antes de conectar |
| Asistencia remota | No | Bien: Windows la trae prendida y pide una invitación. Se puede apagar |
| Administración remota (WinRM) y servidor SSH | No | Mirar si están encendidos |
| Inicios de sesión remotos y rachas de claves erradas | Sí | Resolver si hubo una entrada después de una racha |
| Usuarios: administradores, invitado, creados hace poco | No | Mirar; resolver si el invitado está activo |
| Carpetas compartidas | No | Resolver si cualquiera puede escribir |

### ¿Me ven o me escuchan?
| Chequeo | Admin | Cuándo avisa |
|---|---|---|
| Quién usó la cámara, el micrófono y la ubicación, y cuándo | No | Mirar si el programa no tiene firma o ya no existe |
| Quién los está usando ahora | No | Mirar siempre |
| Páginas con permiso de cámara o micrófono en el navegador | No | Mirar |

Windows guarda solo el último uso de cada programa. La app lo aclara en pantalla.

### ¿Hay algo escondido?
| Chequeo | Admin | Cuándo avisa |
|---|---|---|
| Programas que arrancan solos: registro, carpeta de inicio, servicios | No | Mirar si no tiene firma; resolver si además está en una carpeta temporal |
| Tareas programadas ajenas a Windows | No | Igual que arriba |
| Arranques poco comunes: WMI, reemplazo de programas, Winlogon | No | Resolver si no es uno conocido de Windows |
| Programas abiertos sin firma desde carpetas temporales o Descargas | No | Mirar |
| Archivos disfrazados, como `factura.pdf.exe`, en Descargas, Escritorio y temporales | No | Resolver |
| Programas instalados en los últimos 30 días | No | Informativo, en la línea de tiempo |

### ¿El navegador está limpio?
Para Chrome, Edge y Firefox. Ninguno pide administrador.
- Extensiones instaladas por fuera de la tienda o forzadas por otro programa: resolver.
- Extensiones que pueden leer todas las páginas: mirar.
- Sitios autorizados a mandar notificaciones, una vía común de publicidad engañosa: mirar.
- Reglas que controlan el navegador en una computadora que no es de una empresa: mirar.

### ¿Con quién se conecta?
| Chequeo | Admin | Cuándo avisa |
|---|---|---|
| Puertos abiertos hacia la red y qué programa los usa | No | Mirar si el programa no tiene firma |
| Conexiones activas por programa | No | Mirar si no tiene firma |
| Servidor DNS, proxy y archivo hosts | No | Mirar si hay proxy; resolver si hosts desvía sitios conocidos |
| Reglas del firewall para programas sin firma o que ya no existen | No | Mirar |
| Wifi sin clave o con cifrado viejo | No | Resolver |

### ¿Está protegida?
| Chequeo | Admin | Cuándo avisa |
|---|---|---|
| Antivirus activo, protección en tiempo real, actualización | No | Resolver si está apagado o tiene más de 7 días |
| Carpetas, programas y tipos de archivo que el antivirus ignora | Sí | Mirar; resolver si es el disco entero o una carpeta temporal |
| Amenazas encontradas antes | No | Resolver si alguna sigue activa |
| Firewall en cada tipo de red | No | Resolver si está apagado |
| Actualizaciones de Windows y versión con soporte | No | Mirar a los 45 días; resolver si ya no tiene soporte |
| Aviso antes de cambios de administrador (UAC), SmartScreen, arranque seguro | No | Mirar o resolver según cuál |
| Cifrado del disco | No | Mirar |

## 5. Permisos de administrador

La app abre sin permisos especiales. Al apretar **Check**, Windows pregunta una sola vez si autoriza la revisión completa. Si la persona dice que no, la revisión sigue igual y lo que faltó queda en gris con un botón para completarlo.

Por dentro, la ventana nunca corre como administrador. Una segunda copia del programa, con permiso, hace solo tareas de una lista cerrada, y la ventana no puede pedirle comandos libres. Esto también evita revisar al usuario equivocado cuando el administrador es otra cuenta.

## 6. Antivirus dentro de la app

Probado en Windows 11 el 26/12/2026:

| Prueba | Resultado |
|---|---|
| Analizar una carpeta sin administrador | Funciona, 0,3 segundos |
| Análisis rápido sin administrador | Funciona, unos 19 segundos |
| Leer amenazas encontradas sin administrador | Funciona |
| Empezar un análisis completo y detenerlo con administrador | Funciona |
| Cancelar un análisis sin administrador | **Windows lo niega** |
| Dos análisis a la vez | **Windows rechaza el segundo** |
| Porcentaje de avance | **Windows no lo informa** |

| Opción | Qué hace | Permiso |
|---|---|---|
| **Quick** | Lugares donde suelen esconderse los virus | No |
| **Full** | Todo el disco; puede tardar horas | No (falta probarlo hasta el final) |
| **Folder** | La carpeta que elija la persona | No |
| **Offline** | Reinicia y analiza antes de que arranque Windows | Sí, y avisa que guarde todo antes |

- **Durante el análisis:** tiempo transcurrido y cuánto tardó el anterior, sin inventar un porcentaje. Se puede seguir usando la app.
- **Cancelar:** pide permiso de administrador en ese momento.
- **Resultados:** nombre, gravedad en palabras simples, archivo y qué hizo Windows. El botón **Remove active threats** quita las que sigan activas y pide permiso.
- **Lista de virus:** muestra de cuándo es y tiene un botón para actualizarla.
- **Con otro antivirus instalado:** muestra cuál es y explica que hay que usarlo a él. Las opciones de análisis no aparecen.
- La app no permite restaurar ni autorizar una amenaza. Para eso, abre Seguridad de Windows.

## 7. Soluciones

Cada botón de arreglo dice lo que hace (**Turn it off**, **Turn it on**, **Stop ignoring it**) y sigue los mismos pasos: muestra qué va a cambiar, pide confirmación, guarda el estado anterior, cambia, vuelve a revisar y muestra el resultado real.

| Tipo | Ejemplos | ¿Se deshace? |
|---|---|---|
| **La app lo hace** | Desactivar un arranque o una tarea, apagar Escritorio remoto o el invitado, encender el firewall, quitar una exclusión | Sí, desde la lista de cambios |
| **La app te lleva** | Desinstalar un programa, actualizar Windows, quitar permisos o extensiones del navegador | Lo maneja cada programa |
| **La app te guía** | Cambiar claves desde otro dispositivo, avisar al banco | No aplica |

- No borra archivos: desactiva, o los deja en manos del antivirus.
- En los casos de acceso remoto, primero ofrece guardar una copia del registro de conexiones, porque desinstalar puede borrarlo.
- **I know about it** deja de avisar por eso. Si el archivo cambia, vuelve a avisar.

## 8. Línea de tiempo

Junta conexiones remotas, inicios de sesión, instalaciones, usos de cámara y micrófono, amenazas, reinicios y usuarios creados. Se filtra por tipo y por fecha, para responder "¿qué pasó el martes a las 15:40?".

Los registros de Windows se van borrando con el tiempo, así que muestra desde qué fecha hay datos de cada tipo.

## 9. Cómo está armado

- **C# con WPF y .NET 10**, en un solo archivo, sin instalar nada. Pesa unos 157 MB porque lleva todo adentro.
- **Partes separadas:**
  - *Lectores*: traen datos de Windows.
  - *Reglas*: deciden el estado. No tocan Windows, así que se prueban con datos inventados.
  - *Soluciones*: aplican y deshacen.
  - *Ventana*: solo muestra.
- **La lista de programas de acceso remoto** es un archivo de datos, para agregar otros sin tocar el código.
- **Los textos** están en un archivo por idioma, fuera del código.
- **Lo que guarda:** preferencias, "I know about it" y cambios hechos, en la carpeta del usuario.

### Si algo falla
- Los chequeos corren en paralelo, con un límite de 20 segundos cada uno.
- El que falla queda gris con el motivo y no frena a los demás.
- Meta: revisión completa en menos de un minuto, sin contar el antivirus.

## 10. Cómo se prueba

- Cada regla, con datos inventados de un caso bueno, uno dudoso y uno malo.
- Que ningún texto falte en alguno de los dos idiomas.
- Cada solución, sobre algo creado por la propia prueba, que después se deshace.
- Revisión real en una computadora con Windows 11.
- Ventana completa en los dos idiomas y los dos temas.
- **Pendiente:** lo que figura como no probado en el [README](../README.es.md#todavía-sin-probar).

## 11. Entregas

1. **Versión 1:** todo lo de este documento.
2. **Versión 2:** la red de la casa, con aparatos en el wifi, cámaras con accesos abiertos y router expuesto a internet. Va aparte porque revisa aparatos ajenos a la computadora y necesita su propio diseño.

Quedan para más adelante: exportar un informe y avisar qué cambió desde la última revisión.

## 12. Límites conocidos

- Ningún programa puede asegurar que una computadora esté limpia.
- Sin un certificado pago, Windows mostrará una advertencia la primera vez que se abra.
- Un atacante con permisos de administrador puede haber borrado los registros.
- Solo se probó en Windows 11. Windows 10 queda como "debería andar" hasta probarlo.
- El caso de otro antivirus instalado se probó solo con datos inventados.
