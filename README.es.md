<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/logo-oscuro.svg">
  <img src="docs/img/logo-claro.svg" alt="inSPYct" width="300">
</picture>

<h3>¿Quién te está mirando?</h3>

inSPYct busca señales de que alguien pueda entrar a tu computadora, mirarte o escucharte.<br>Te explica cada una en palabras simples y te ayuda a resolverla.

<a href="https://github.com/gustavoffc/inspyct/releases/latest/download/inSPYct.exe">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/img/descarga-es-oscuro.svg">
    <img src="docs/img/descarga-es-claro.svg" alt="Descargar para Windows 11" height="56">
  </picture>
</a>

Gratis y de código abierto. Un solo archivo de 157 MB, sin instalar nada.

[English](README.md) | Español

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/resultado-es-dark.png">
  <img src="docs/img/resultado-es-light.png" alt="Resultado de una revisión: 3 cosas para resolver, 8 para mirar y 28 bien, agrupadas en seis preguntas" width="860">
</picture>

</div>

## Seis preguntas sobre tu computadora

| Pregunta | Qué mira inSPYct |
| --- | --- |
| **¿Puede entrar alguien?** | Programas de acceso remoto (TeamViewer, AnyDesk y 12 más) y quién los usó, Escritorio remoto, inicios de sesión desde otras computadoras, usuarios, carpetas compartidas |
| **¿Me ven o me escuchan?** | Qué programas y sitios usaron la cámara, el micrófono y la ubicación, y cuándo |
| **¿Hay algo escondido?** | Programas que arrancan solos, arranques poco comunes, archivos disfrazados, instalaciones recientes |
| **¿El navegador está limpio?** | Extensiones, notificaciones y reglas puestas desde afuera en Chrome, Edge y Firefox |
| **¿Con quién se conecta?** | Puertos abiertos, conexiones, proxy, DNS, sitios desviados, reglas del firewall, wifi |
| **¿Está protegida?** | Antivirus y qué ignora, firewall, actualizaciones de Windows, arranque seguro, cifrado del disco |

## Cómo se usa

1. **Abrilo y apretá Check this computer.** Arranca en inglés; el español se elige abajo a la izquierda. Tarda menos de un minuto. Windows pide permiso una vez y, si decís que no, revisa igual todo lo demás.
2. **Leé las respuestas.** Empezá por lo que está para resolver. Cada resultado dice qué significa y qué hacer.
3. **Resolvelo ahí mismo.** Antes de cambiar algo te muestra qué va a pasar, y después lo podés deshacer.

<table>
  <tr>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/entrar-es-dark.png">
        <img src="docs/img/entrar-es-light.png" alt="Un resultado que explica que TeamViewer deja entrar sin preguntar, con cuatro pasos para seguir">
      </picture>
      <br><b>Explicado paso a paso</b><br>Qué encontró, por qué importa y qué hacer.
    </td>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/cambios-es-dark.png">
        <img src="docs/img/cambios-es-light.png" alt="Lista de cambios hechos por inSPYct, con un botón para deshacer">
      </picture>
      <br><b>Cada arreglo se puede deshacer</b><br>La lista de cambios, con un botón para volver atrás.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/linea-de-tiempo-es-dark.png">
        <img src="docs/img/linea-de-tiempo-es-light.png" alt="Línea de tiempo con los días en que se usaron la cámara, el micrófono y TeamViewer">
      </picture>
      <br><b>Qué pasó y cuándo</b><br>Conexiones remotas, cámara, micrófono, instalaciones y reinicios.
    </td>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/antivirus-es-dark.png">
        <img src="docs/img/antivirus-es-light.png" alt="Página del antivirus con cuatro tipos de análisis">
      </picture>
      <br><b>El antivirus de Windows, más simple</b><br>Rápido, completo, una carpeta o antes de que arranque Windows.
    </td>
  </tr>
</table>

<sub>Las capturas usan datos inventados.</sub>

## Privacidad

**Nada sale de tu computadora.**

- inSPYct no se conecta a internet y no pide una cuenta.
- No abre tus documentos, mensajes, fotos, contraseñas ni historial de navegación.
- El antivirus es de Windows y sigue la configuración de Windows, que puede incluir mandarle archivos sospechosos a Microsoft.

## Preguntas

<details>
<summary><b>Windows me muestra un aviso al abrirlo. ¿Es normal?</b></summary>
<br>

Sí. El programa no está firmado, porque para eso hace falta un certificado pago. Si lo bajaste de esta página, apretá **Más información** y después **Ejecutar de todas formas**.

El Control inteligente de aplicaciones puede bloquearlo del todo. Windows no tiene un botón para permitir un solo programa, y no vale la pena apagar esa protección solo por esto.

</details>

<details>
<summary><b>¿Por qué pide permiso de administrador?</b></summary>
<br>

Para ver los inicios de sesión anteriores y lo que ignora el antivirus, y para hacer algunos de los arreglos. Sin permiso, esos chequeos figuran como no revisados y lo demás funciona igual.

</details>

<details>
<summary><b>Si está todo bien, ¿mi computadora está limpia?</b></summary>
<br>

Quiere decir que no se encontraron señales. Ningún programa puede asegurar que una computadora esté limpia. Además, Windows borra los registros viejos, guarda solo el último uso de la cámara o el micrófono por programa, y alguien con permiso de administrador pudo haber borrado sus rastros.

</details>

<details>
<summary><b>¿Reemplaza a mi antivirus?</b></summary>
<br>

No. Usa el que viene con Windows y revisa cosas que un antivirus suele pasar por alto, como un programa de acceso remoto que alguien dejó instalado.

</details>

<details>
<summary><b>¿Puedo deshacer los cambios?</b></summary>
<br>

Sí, desde **Cambios**. La excepción es quitar un virus, que lo hace el antivirus de Windows.

</details>

<details>
<summary><b>¿Cómo lo elimino?</b></summary>
<br>

Cerralo y borrá el archivo. Los arreglos que hiciste quedan, así que antes deshacé los que no quieras. Deja dos carpetas chicas que también podés borrar: `%LocalAppData%\inSPYct` (tu configuración) y `%TEMP%\.net\inSPYct`.

</details>

<details>
<summary><b>¿Por qué pesa 157 MB?</b></summary>
<br>

Porque trae todo lo que necesita, así no tenés que instalar nada más.

</details>

¿Algo falló? [Avisá acá](https://github.com/gustavoffc/inspyct/issues).

## Compilarlo

Hace falta Windows 11 y el [SDK de .NET 10](https://dotnet.microsoft.com/download).

```powershell
dotnet test tests/Inspyct.Tests
dotnet publish src/Inspyct.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist
```

Está hecho en C# con WPF. Los chequeos están en [`src/Inspyct.Core`](src/Inspyct.Core), la ventana en [`src/Inspyct.App`](src/Inspyct.App), y el [documento de diseño](docs/diseno.md) explica cómo decide cada chequeo.

## Licencia

[MIT](LICENSE)
