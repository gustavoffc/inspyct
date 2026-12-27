# inSPYct

**¿Quién te está mirando?** Una app para Windows que busca señales de que alguien pueda entrar a tu computadora, mirarte o escucharte, explica cada resultado en palabras simples y te ayuda a resolverlo.

[English version](README.md)

![Resultado de una sección, con datos inventados](docs/img/oculto.png)

## Descarga

**[Descargar inSPYct.exe](https://github.com/gustavoffc/inspyct/releases/latest/download/inSPYct.exe)** (157 MB, Windows 11 de 64 bits). No hay que instalar nada: abrilo y apretá **Check this computer**. Arranca en inglés; el español se elige abajo a la izquierda.

## Qué revisa

- **¿Puede entrar alguien?** Programas de acceso remoto (TeamViewer, AnyDesk y 12 más) y quién los usó, Escritorio remoto, inicios de sesión desde otras computadoras, usuarios, carpetas compartidas.
- **¿Me ven o me escuchan?** Qué programas y sitios usaron la cámara, el micrófono y la ubicación, y cuándo.
- **¿Hay algo escondido?** Programas que arrancan solos, arranques poco comunes, archivos disfrazados, instalaciones recientes.
- **¿El navegador está limpio?** Extensiones, notificaciones y reglas puestas desde afuera en Chrome, Edge y Firefox.
- **¿Con quién se conecta?** Puertos abiertos, conexiones, proxy, DNS, sitios desviados, reglas del firewall, wifi.
- **¿Está protegida?** Antivirus y qué ignora, firewall, actualizaciones de Windows, arranque seguro, cifrado del disco.

También puede usar el antivirus de Windows (rápido, completo, una carpeta o antes de que arranque Windows) y mostrar una línea de tiempo con lo que pasó en la computadora. Los cambios que hace se pueden deshacer.

## Privacidad

Nada sale de tu computadora. inSPYct no se conecta a internet, no pide una cuenta y no abre tus documentos, mensajes, fotos, contraseñas ni historial de navegación. El antivirus es de Windows y sigue la configuración de Windows, que puede incluir mandarle archivos sospechosos a Microsoft.

## Límites

- Ningún programa puede asegurar que una computadora esté limpia. Si no aparece nada, quiere decir que no se encontraron señales.
- Windows guarda solo el último uso de la cámara o el micrófono por programa, y borra los registros viejos.
- Los inicios de sesión anteriores y las exclusiones del antivirus necesitan permiso de administrador. Sin él, figuran como no revisados.
- El programa no está firmado. Windows puede mostrar un aviso la primera vez que abras una copia bajada de internet, y el Control inteligente de aplicaciones puede bloquearlo.

Si algo falla, [avisá acá](https://github.com/gustavoffc/inspyct/issues).

## Compilarlo

Hace falta Windows 11 y el SDK de .NET 10.

```powershell
dotnet test tests/Inspyct.Tests
dotnet publish src/Inspyct.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist
```

## Licencia

[MIT](LICENSE)
