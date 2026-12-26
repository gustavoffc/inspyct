# inSPYct

**Who's watching?** A Windows app that looks for signs that someone can get into your computer, watch you or listen to you, explains each result in plain words, and helps you fix it.

[Versión en español](README.es.md)

![Check result, with sample data](docs/img/result.png)

## Download

**[Download inSPYct.exe](https://github.com/gustavoffc/inspyct/releases/latest/download/inSPYct.exe)** (68 MB, 64-bit Windows 10 or 11). There is nothing to install: open it and press **Check this computer**.

## What it checks

- **Can someone get in?** Remote access programs (TeamViewer, AnyDesk and 12 more) and who used them, Remote Desktop, sign-ins from other computers, users, shared folders.
- **Can someone see or hear me?** Which programs and sites used the camera, the microphone and the location, and when.
- **Is something hidden?** Programs that start by themselves, unusual startup tricks, disguised files, recent installs.
- **Is my browser clean?** Extensions, notifications and outside rules in Chrome, Edge and Firefox.
- **Who is it talking to?** Open ports, connections, proxy, DNS, redirected sites, firewall rules, wifi.
- **Is it protected?** Antivirus and what it ignores, firewall, Windows updates, Secure Boot, disk encryption.

It can also run the Windows antivirus (quick, full, one folder, or before Windows starts) and show a timeline of what happened on the computer. Changes it makes can be undone.

## Privacy

Nothing leaves your computer. inSPYct doesn't connect to the internet, has no account and doesn't open your documents, messages, photos, passwords or browsing history. The antivirus belongs to Windows and follows your Windows settings, which may include sending suspicious files to Microsoft.

## Limits

- No program can guarantee that a computer is clean. If nothing shows up, it means no signs were found.
- Windows only keeps the last camera or microphone use by each program, and deletes old records.
- Past sign-ins and antivirus exclusions need administrator permission. Without it, they are shown as not checked.
- The program isn't signed. Windows may show a warning the first time you open a downloaded copy, and Smart App Control may block it.

## Not tested yet

Everything runs on one Windows 11 computer so far. These parts are written but haven't been tried for real:

- **Windows 10.**
- **TeamViewer and AnyDesk logs, and Firefox:** tested with sample files, not with the programs installed. AnyDesk times are assumed to be UTC.
- **Another antivirus installed:** tested with made-up data.
- **Full scan to the end** (starting and stopping it works) and the **scan before Windows starts**.
- **Removing an active threat.**
- **Some fixes that need administrator permission:** turning off Remote Desktop, the guest account or a service, turning on the firewall, and removing an antivirus exclusion. Turning off Remote Assistance and undoing it works, and so do startup programs, scheduled tasks and the proxy.

If something fails, please [open an issue](https://github.com/gustavoffc/inspyct/issues).

## Build it

You need Windows 10 or 11 and the .NET 10 SDK.

```powershell
dotnet test tests/Inspyct.Tests
dotnet publish src/Inspyct.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
```

## License

[MIT](LICENSE)
