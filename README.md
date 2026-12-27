<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/logo-oscuro.svg">
  <img src="docs/img/logo-claro.svg" alt="inSPYct" width="300">
</picture>

<h3>Who's watching?</h3>

inSPYct looks for signs that someone can get into your computer, watch you or listen to you.<br>It explains each one in plain words and helps you fix it.

<a href="https://github.com/gustavoffc/inspyct/releases/latest/download/inSPYct.exe">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/img/descarga-en-oscuro.svg">
    <img src="docs/img/descarga-en-claro.svg" alt="Download for Windows 11" height="56">
  </picture>
</a>

Free and open source. One 157 MB file, nothing to install.

English | [Español](README.es.md)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/img/resultado-en-dark.png">
  <img src="docs/img/resultado-en-light.png" alt="Result of a check: 3 things to fix, 8 to look at and 28 good, grouped into six questions" width="860">
</picture>

</div>

## Six questions about your computer

| Question | What inSPYct looks at |
| --- | --- |
| **Can someone get in?** | Remote access programs (TeamViewer, AnyDesk and 12 more) and who used them, Remote Desktop, sign-ins from other computers, users, shared folders |
| **Can someone see or hear me?** | Which programs and sites used the camera, the microphone and the location, and when |
| **Is something hidden?** | Programs that start by themselves, unusual startup tricks, disguised files, recent installs |
| **Is my browser clean?** | Extensions, notifications and outside rules in Chrome, Edge and Firefox |
| **Who is it talking to?** | Open ports, connections, proxy, DNS, redirected sites, firewall rules, wifi |
| **Is it protected?** | Antivirus and what it ignores, firewall, Windows updates, Secure Boot, disk encryption |

## How it works

1. **Open it and press Check this computer.** It takes less than a minute. Windows asks for permission once, and if you say no, the rest is still checked.
2. **Read the answers.** Start with what is marked to fix. Each result says what it means and what to do.
3. **Fix it right there.** You see what will change before it happens, and you can undo it later.

<table>
  <tr>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/entrar-en-dark.png">
        <img src="docs/img/entrar-en-light.png" alt="A result that explains that TeamViewer lets people in without asking, with four steps to follow">
      </picture>
      <br><b>Explained step by step</b><br>What was found, why it matters and what to do.
    </td>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/cambios-en-dark.png">
        <img src="docs/img/cambios-en-light.png" alt="List of changes made by inSPYct, with an Undo button">
      </picture>
      <br><b>Every fix can be undone</b><br>The list of changes, with a button to go back.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/linea-de-tiempo-en-dark.png">
        <img src="docs/img/linea-de-tiempo-en-light.png" alt="Timeline with the days when the camera, the microphone and TeamViewer were used">
      </picture>
      <br><b>What happened and when</b><br>Remote connections, camera, microphone, installs and restarts.
    </td>
    <td width="50%" valign="top">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/img/antivirus-en-dark.png">
        <img src="docs/img/antivirus-en-light.png" alt="Antivirus page with four kinds of scan">
      </picture>
      <br><b>The Windows antivirus, simpler</b><br>Quick, full, one folder, or before Windows starts.
    </td>
  </tr>
</table>

<sub>The screenshots use made-up data.</sub>

## Privacy

**Nothing leaves your computer.**

- inSPYct doesn't connect to the internet and has no account.
- It doesn't open your documents, messages, photos, passwords or browsing history.
- The antivirus belongs to Windows and follows your Windows settings, which may include sending suspicious files to Microsoft.

## Questions

<details>
<summary><b>Windows shows a warning when I open it. Is that normal?</b></summary>
<br>

Yes. The program isn't signed, because that requires a paid certificate. If you downloaded it from this page, press **More info** and then **Run anyway**.

Smart App Control may block it completely. Windows has no button to allow a single program, and turning that protection off just for this isn't worth it.

</details>

<details>
<summary><b>Why does it ask for administrator permission?</b></summary>
<br>

To see past sign-ins and what the antivirus ignores, and to make some of the fixes. Without permission, those checks are shown as not checked and everything else works.

</details>

<details>
<summary><b>If everything is good, is my computer clean?</b></summary>
<br>

It means no signs were found. No program can guarantee that a computer is clean. Windows also deletes old records, only keeps the last camera or microphone use by each program, and someone with administrator permission could have erased their tracks.

</details>

<details>
<summary><b>Does it replace my antivirus?</b></summary>
<br>

No. It uses the one that comes with Windows, and checks things an antivirus usually ignores, such as a remote access program that someone left installed.

</details>

<details>
<summary><b>Can I undo the changes?</b></summary>
<br>

Yes, from **Changes**. The exception is removing a virus, which the Windows antivirus does.

</details>

<details>
<summary><b>How do I remove it?</b></summary>
<br>

Close it and delete the file. The fixes you made stay, so undo any you don't want first. It leaves two small folders that you can also delete: `%LocalAppData%\inSPYct` (your settings) and `%TEMP%\.net\inSPYct`.

</details>

<details>
<summary><b>Why is it 157 MB?</b></summary>
<br>

It includes everything it needs, so you don't have to install anything else.

</details>

Did something fail? [Open an issue](https://github.com/gustavoffc/inspyct/issues).

## Build it yourself

You need Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet test tests/Inspyct.Tests
dotnet publish src/Inspyct.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist
```

It is written in C# with WPF. The checks are in [`src/Inspyct.Core`](src/Inspyct.Core), the window is in [`src/Inspyct.App`](src/Inspyct.App), and the [design document](docs/diseno.md) (in Spanish) explains how each check decides.

## License

[MIT](LICENSE)
