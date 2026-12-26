using Inspyct.Core;
using Inspyct.Core.Windows;

namespace Inspyct.Tests;

/// <summary>Lectores contra esta computadora y contra archivos de ejemplo.</summary>
public sealed class ReaderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("inspyct ñandú ").FullName;
    public void Dispose() => Directory.Delete(_folder, true);
    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    [Fact]
    public void Signature_inside_a_catalog() => Assert.True(Signatures.Check(Path.Combine(Environment.SystemDirectory, "notepad.exe")).IsMicrosoft);

    [Fact]
    public void Signature_inside_the_file()
    {
        var signature = Signatures.Check(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe"));
        Assert.True(signature.IsMicrosoft, $"{signature}");
    }

    [Fact]
    public void Own_program_is_unsigned() => Assert.Equal(SignatureState.Unsigned, Signatures.Check(typeof(ReaderTests).Assembly.Location).State);

    [Fact]
    public void Tampered_program_is_not_trusted()
    {
        var copy = Path.Combine(_folder, "dotnet.exe");
        var bytes = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe"));
        bytes[bytes.Length / 3] ^= 0xFF;
        File.WriteAllBytes(copy, bytes);
        Assert.Equal(SignatureState.Invalid, Signatures.Check(copy).State);
    }

    [Theory]
    [InlineData(@"C:\no\existe.exe", SignatureState.Missing)]
    [InlineData("", SignatureState.Missing)]
    [InlineData("a|b<>.exe", SignatureState.Missing)]
    public void Odd_paths_do_not_break(string path, SignatureState expected) => Assert.Equal(expected, Signatures.Check(path).State);

    [Fact]
    public void Locked_file_is_unreadable()
    {
        var path = Write("ocupado.exe", "x");
        using var _ = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.False(Signatures.Check(path).IsDoubtful);
    }

    [Theory]
    [InlineData("\"C:\\Mi App\\app.exe\" -x -y", @"C:\Mi App\app.exe", "-x -y")]
    [InlineData(@"C:\Mi App\app.exe -x", @"C:\Mi App\app.exe", "-x")]
    [InlineData(@"C:\Mi App\app -x", @"C:\Mi App\app.exe", "-x")]
    [InlineData(@"C:\Nadie\falta.exe /s algo", @"C:\Nadie\falta.exe", "/s algo")]
    [InlineData(@"\??\C:\Mi App\app.exe", @"C:\Mi App\app.exe", "")]
    [InlineData("", "", "")]
    [InlineData(null, "", "")]
    public void Command_lines(string? command, string program, string arguments) =>
        Assert.Equal((program, arguments), CommandLine.Parse(command, p => p.Equals(@"C:\Mi App\app.exe", StringComparison.OrdinalIgnoreCase)));

    [Fact]
    public void Command_line_finds_windows_programs()
    {
        var expected = Path.Combine(Environment.SystemDirectory, "rundll32.exe");
        Assert.Equal((expected, "a.dll,Entry"), CommandLine.Parse("rundll32.exe a.dll,Entry"), Ignore);
        Assert.Equal((expected, ""), CommandLine.Parse(@"%SystemRoot%\system32\rundll32.exe"), Ignore);
        Assert.Equal((expected, ""), CommandLine.Parse(@"\SystemRoot\system32\rundll32.exe"), Ignore);
        static bool Ignore((string, string) a, (string, string) b) =>
            a.Item1.Equals(b.Item1, StringComparison.OrdinalIgnoreCase) && a.Item2 == b.Item2;
    }

    [Fact]
    public void TeamViewer_log()
    {
        var sessions = RemoteAccess.ParseTeamViewer("123456789\tpc-ejemplo\t22-08-2022 14:50:52\t22-08-2022 14:51:09\tlab\tRemoteControl\t{5a0ba592}\r\nlínea rota\r\n");
        var session = Assert.Single(sessions);
        Assert.Equal("pc-ejemplo (123456789)", session.Who);
        Assert.Equal(new DateTime(2022, 8, 22, 14, 50, 52, DateTimeKind.Utc).ToLocalTime(), session.Start);
        Assert.Equal(17, (session.End!.Value - session.Start).TotalSeconds);
    }

    [Fact]
    public void AnyDesk_log()
    {
        var sessions = RemoteAccess.ParseAnyDesk("Incoming    2022-08-23, 10:23    Passwd    987654321    987654321\r\nIncoming    2022-08-23, 11:00    REJECTED    111    111\r\nOutgoing 2022-08-23, 12:00 User 1 1\r\n");
        Assert.Equal("987654321", Assert.Single(sessions).Who);
    }

    private const string Preferences = """
        {"profile":{"content_settings":{"exceptions":{
          "notifications":{"https://ads.example:443,*":{"setting":1},"https://no.example:443,*":{"setting":2}},
          "media_stream_camera":{"https://meet.example:443,*":{"setting":1}}}}}}
        """;

    private const string Secure = """
        {"extensions":{"settings":{
          "aaa":{"location":1,"from_webstore":true,"state":1,"manifest":{"name":"Buena","permissions":["storage"],"update_url":"https://clients2.google.com/service/update2/crx"}},
          "bbb":{"location":4,"state":1,"path":"C:\\x","manifest":{"name":"Suelta","host_permissions":["<all_urls>"]}},
          "ccc":{"location":7,"state":1,"manifest":{"name":"Forzada"}},
          "ddd":{"location":1,"from_webstore":true,"disable_reasons":[1],"manifest":{"name":"Apagada","permissions":["*://*/*"]}},
          "eee":{"location":5,"manifest":{"name":"Del navegador"}},
          "fff":{"location":1,"from_webstore":true,"path":"fff\\1.0_0"},
          "ggg":{"location":1,"from_webstore":true,"manifest":{"name":"Un tema","theme":{}}}}}}
        """;

    [Fact]
    public void Chrome_profile()
    {
        Write(@"Default\Preferences", Preferences);
        Write(@"Default\Secure Preferences", Secure);
        Write(@"Default\Extensions\fff\1.0_0\manifest.json", """{"name":"__MSG_appName__","default_locale":"en","content_scripts":[{"matches":["https://*/*"]}]}""");
        Write(@"Default\Extensions\fff\1.0_0\_locales\en\messages.json", """{"appname":{"message":"Traducida"}}""");
        Write(@"Profile 2\Preferences", "{ esto no es json");

        // Abierto por otro programa, como pasa con el navegador andando.
        using var _ = new FileStream(Path.Combine(_folder, "Default", "Preferences"), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        var data = new Browsers.Collector();
        Browsers.Chromium(data, "Chrome", _folder);

        Assert.Equal(["Chrome"], data.Browsers);
        Assert.Equal(["Chrome (Profile 2)"], data.Unreadable);
        Assert.Equal([("ads.example", SitePermissionKind.Notifications), ("meet.example", SitePermissionKind.Camera)], data.Permissions.Select(p => (p.Site, p.Kind)));
        Assert.Equal(
            [("Apagada", false, ExtensionOrigin.Store, true), ("Buena", true, ExtensionOrigin.Store, false), ("Forzada", true, ExtensionOrigin.Forced, false),
             ("Suelta", true, ExtensionOrigin.Folder, true), ("Traducida", true, ExtensionOrigin.Store, true)],
            data.Extensions.OrderBy(e => e.Name).Select(e => (e.Name, e.Enabled, e.Origin, e.ReadsEverySite)));
    }

    [Fact]
    public void Firefox_profile()
    {
        Write(@"abc.default\extensions.json", """
            {"addons":[
              {"id":"u@x","type":"extension","location":"app-profile","active":true,"signedState":2,"defaultLocale":{"name":"uBlock"},"userPermissions":{"origins":["<all_urls>"]}},
              {"id":"m@x","type":"extension","location":"app-profile","active":true,"signedState":0,"defaultLocale":{"name":"Mala"}},
              {"id":"i@x","type":"extension","location":"app-builtin","active":true,"defaultLocale":{"name":"Interna"}}]}
            """);
        Sqlite.Execute(Path.Combine(_folder, "abc.default", "permissions.sqlite"),
            "CREATE TABLE moz_perms(origin TEXT, type TEXT, permission INTEGER); INSERT INTO moz_perms VALUES('https://ads.example','desktop-notification',1),('https://no.example','camera',2),('https://meet.example','camera',1);");
        var data = new Browsers.Collector();
        Browsers.Firefox(data, _folder);
        Assert.Empty(data.Unreadable);
        Assert.Equal([("uBlock", ExtensionOrigin.Store, true), ("Mala", ExtensionOrigin.OutsideStore, false)], data.Extensions.Select(e => (e.Name, e.Origin, e.ReadsEverySite)));
        Assert.Equal([("ads.example", SitePermissionKind.Notifications), ("meet.example", SitePermissionKind.Camera)], data.Permissions.Select(p => (p.Site, p.Kind)));
    }

    [Fact]
    public void Hosts_file()
    {
        var entries = Network.Hosts(["# comentario", "127.0.0.1 localhost", "1.2.3.4\tbanco.com  www.banco.com # nota", "", "basura"]);
        Assert.Equal([new HostsEntry("1.2.3.4", "banco.com"), new HostsEntry("1.2.3.4", "www.banco.com")], entries);
    }

    [Fact]
    public void Disguised_files_are_found_by_name()
    {
        Write("factura.pdf.exe", "x"); Write(@"sub\foto.jpg .scr", "x"); Write("informe.pdf", "x"); Write("instalador.exe", "x"); Write("version.1.2.exe", "x");
        Assert.Equal(["factura.pdf.exe", "foto.jpg .scr"], Autoruns.Disguised([_folder]).Select(f => Path.GetFileName(f.Path)).Order());
    }

    [Theory]
    [InlineData(397568u, true, true)]   // Defender prendido y al día, visto en esta computadora.
    [InlineData(393472u, false, true)]  // Apagado.
    [InlineData(397584u, true, false)]  // Prendido y desactualizado.
    public void Antivirus_state(uint state, bool active, bool upToDate)
    {
        var product = Protection.Decode("Windows Defender", state);
        Assert.Equal((active, upToDate), (product.Active, product.UpToDate));
    }

    [Fact]
    public void Real_computer_answers()
    {
        Assert.NotEmpty(Programs.Installed());
        Assert.NotEmpty(Programs.Running());
        Assert.DoesNotContain(Programs.Running(), p => p.Pid == Environment.ProcessId);
        Assert.NotEmpty(Autoruns.Read());
        Assert.Contains(Network.Endpoints(), e => e.Listening && e.LocalPort is > 0 and <= 65535);
        Assert.Contains(Accounts.Users(), u => u is { Enabled: true });
        Assert.Contains(Accounts.Users(), u => u.IsGuest);
        Assert.Equal(3, Network.FirewallProfiles().Count);
        Assert.NotEmpty(Network.FirewallRules());
        Assert.True(Protection.Version().Build > 10000);
        Assert.NotNull(Protection.LastUpdate());
        Assert.NotEmpty(Events.Power());
        Assert.NotEmpty(Protection.AntivirusProducts());
        Autoruns.Odd(); Privacy.Uses(); Browsers.Read(); Network.Wifi(); Accounts.Shares(); RemoteAccess.RemoteDesktop(); RemoteAccess.RemoteServices(); Protection.Hardening();
    }
}
