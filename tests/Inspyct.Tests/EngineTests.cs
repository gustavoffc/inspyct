using System.IO.Pipes;
using System.Text.Json;
using Inspyct.Core;
using Inspyct.Core.Rules;
using Inspyct.Core.Windows;
using Microsoft.Win32;
using Xunit.Abstractions;

namespace Inspyct.Tests;

public sealed class EngineTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("inspyct").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private static Finding Sample(Status status = Status.Look, string print = "a") => Make.One("x", Area.Access, status, "shares.none") with { Fingerprint = print };

    [Fact]
    public async Task A_broken_or_slow_check_does_not_stop_the_rest()
    {
        CheckSpec[] checks =
        [
            new("users", Area.Access, _ => throw new UnauthorizedAccessException("no")),
            new("wifi", Area.Network, _ => { Thread.Sleep(3000); return []; }),
            new("shares", Area.Access, _ => [Sample(Status.Good)]),
        ];
        var steps = new List<int>();
        var report = await Checker.RunAsync(null, new Direct(p => { lock (steps) steps.Add(p.Done); }), checks, TimeSpan.FromMilliseconds(300));
        Assert.Equal([("check.failed.t", "users"), ("check.timeout.t", "wifi"), ("shares.none.t", "shares")], report.Findings.Select(f => (f.Title.Key, f.Check)));
        Assert.Equal(2, report.Count(Status.Unknown));
        Assert.Equal([1, 2, 3], steps.Order());
    }

    private sealed class Direct(Action<(int Done, int Total)> action) : IProgress<(int Done, int Total)> { public void Report((int Done, int Total) value) => action(value); }

    [Fact]
    public async Task Real_check_is_complete_and_quick()
    {
        var report = await Checker.RunAsync(null);
        foreach (var f in report.Findings.OrderBy(f => f.Area).ThenBy(f => f.Status))
            output.WriteLine($"{f.Area,-10} {f.Status,-8} {Texts.Get("es", f.Title)} | {Texts.Get("es", f.Explain)}");
        output.WriteLine($"{report.Took.TotalSeconds:0.0} s, {report.Timeline.Count} en la línea de tiempo");
        if (Environment.GetEnvironmentVariable("INSPYCT_DUMP") is { } dump)
            File.WriteAllText(dump, JsonSerializer.Serialize(report.Findings.Select(f => new { Area = f.Area.ToString(), Status = f.Status.ToString(), Title = Texts.Get("es", f.Title), Explain = Texts.Get("es", f.Explain), f.Details, f.Id })));

        Assert.True(report.Took < TimeSpan.FromMinutes(1), $"{report.Took}");
        Assert.Equal(Checker.All.Select(c => c.Id).Order(), report.Findings.Select(f => f.Check).Distinct().Order());
        Assert.DoesNotContain(report.Findings, f => f.Title.Key is "check.failed.t" or "check.timeout.t");
        Assert.Equal(report.Findings.Count, report.Findings.Select(f => f.Id).Distinct().Count());
        Assert.Equal(["remote.signins", "protection.exclusions"], report.Findings.Where(f => f.NeedsAdmin).Select(f => f.Id));
        foreach (var text in report.Findings.SelectMany(f => new[] { f.Title, f.Explain }.Concat(f.Steps)).Concat(report.Timeline.Select(t => t.Title)))
            foreach (var language in Texts.Languages) Assert.False(Texts.Get(language, text).StartsWith('['), text.Key);
    }

    [Fact]
    public void Acknowledged_only_while_it_stays_the_same()
    {
        var store = new Store(_folder);
        store.Acknowledge(Sample(), true);
        store = new Store(_folder);
        Assert.True(store.Apply(Sample()) is { Status: Status.Good, Acknowledged: true });
        Assert.Equal(Status.Look, store.Apply(Sample(print: "b")).Status);
        Assert.Equal(Status.Unknown, store.Apply(Sample(Status.Unknown)).Status);
        store.Acknowledge(Sample(), false);
        Assert.Equal(Status.Look, store.Apply(Sample()).Status);
    }

    [Fact]
    public void Damaged_files_start_over()
    {
        File.WriteAllText(Path.Combine(_folder, "settings.json"), "{ roto");
        File.WriteAllText(Path.Combine(_folder, "known.json"), "");
        var store = new Store(_folder);
        Assert.Equal(new Settings("en", ThemeChoice.System, false), store.Settings);
        store.Save(store.Settings with { Language = "es", Theme = ThemeChoice.Dark });
        store.Add(new Change("1", DateTime.Now, new FixRequest(FixKind.Proxy), "0|", "k", [], "proxy"));
        store.MarkUndone("1");
        store = new Store(_folder);
        Assert.Equal(("es", ThemeChoice.Dark, true), (store.Settings.Language, store.Settings.Theme, store.Changes.Single().Undone));
    }

    [Fact]
    public void Startup_item_goes_off_and_back_on()
    {
        var name = $"inSPYct-prueba-{Guid.NewGuid():N}";
        using var run = Registry.CurrentUser.CreateSubKey(Autoruns.RunPath);
        run.SetValue(name, $"\"{Environment.SystemDirectory}\\where.exe\"");
        try
        {
            bool Enabled() => Autoruns.Read().Single(a => a.Name == name).Enabled;
            var request = new FixRequest(FixKind.StartupItem, nameof(StartSource.RunUser), name);
            Assert.False(Fixes.NeedsAdmin(request));
            Assert.True(Enabled());
            var before = Fixes.Apply(request);
            Assert.False(Enabled());
            Fixes.Undo(request, before);
            Assert.True(Enabled());
        }
        finally
        {
            run.DeleteValue(name, false);
            using var approved = Registry.CurrentUser.OpenSubKey(Autoruns.ApprovedPath + "Run", true);
            approved?.DeleteValue(name, false);
        }
    }

    [Fact]
    public void Scheduled_task_goes_off_and_back_on()
    {
        var name = $"inSPYct-prueba-{Guid.NewGuid():N}";
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        var root = service.GetFolder("\\");
        dynamic definition = service.NewTask(0);
        definition.Actions.Create(0).Path = Path.Combine(Environment.SystemDirectory, "where.exe");
        root.RegisterTaskDefinition(name, definition, 2, null, null, 3);
        try
        {
            bool Enabled() => root.GetTask(name).Enabled;
            var request = new FixRequest(FixKind.ScheduledTask, "\\" + name);
            var before = Fixes.Apply(request);
            Assert.False(Enabled());
            Fixes.Undo(request, before);
            Assert.True(Enabled());
        }
        finally { root.DeleteTask(name, 0); }
        Assert.Throws<FixTargetGoneException>(() => Fixes.Undo(new FixRequest(FixKind.ScheduledTask, "\\" + name), "True"));
    }

    [Fact]
    public void Proxy_comes_back_as_it_was()
    {
        var original = Network.Proxy();
        var before = Fixes.Apply(new FixRequest(FixKind.Proxy));
        try { Assert.True(Network.Proxy() is { Enabled: false, AutoConfigUrl: "" }); }
        finally { Fixes.Undo(new FixRequest(FixKind.Proxy), before); }
        Assert.Equal(original, Network.Proxy());
    }

    [Theory]
    [InlineData("no es json")]
    [InlineData("""{"Task":99}""")]
    [InlineData("""{"Task":1}""")]
    [InlineData("""{"Task":1,"Fix":{"Kind":77,"Target":"x","Extra":""}}""")]
    public void Helper_rejects_what_is_not_on_the_list(string line) => Assert.False(HelperServer.Answer(line).Ok);

    [Fact]
    public async Task Helper_ends_quietly_when_the_window_closes()
    {
        var name = $"inspyct-prueba-{Guid.NewGuid():N}";
        var window = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var helper = Task.Run(() => HelperServer.Run(name, Environment.ProcessId));
        await window.WaitForConnectionAsync();
        var writer = new StreamWriter(window) { AutoFlush = true };
        await writer.WriteLineAsync("no es json");
        Assert.Contains("JsonException", await new StreamReader(window).ReadLineAsync());
        await window.DisposeAsync();
        Assert.Equal(0, await helper.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Helper_never_turns_off_a_windows_service()
    {
        var reply = HelperServer.Answer(JsonSerializer.Serialize(new HelperRequest(HelperTask.Apply, new FixRequest(FixKind.Service, "EventLog"))));
        Assert.False(reply.Ok);
        Assert.Contains("Windows service", reply.Error);
    }

    [Fact]
    public void Helper_says_when_the_target_is_gone()
    {
        var reply = HelperServer.Answer(JsonSerializer.Serialize(new HelperRequest(HelperTask.Apply, new FixRequest(FixKind.Service, "no-existe-esto"))));
        Assert.True(reply is { Ok: false, Gone: true });
    }

    [Fact]
    public async Task Antivirus_scans_a_folder()
    {
        if (!AntivirusProbe.DefenderInUse) return;
        File.WriteAllText(Path.Combine(_folder, "nota.txt"), "hola");
        await Antivirus.ScanAsync(ScanKind.Folder, _folder);
        await Assert.ThrowsAsync<FileNotFoundException>(() => Antivirus.ScanAsync(ScanKind.Folder, Path.Combine(_folder, "no")));
        var state = Antivirus.State();
        Assert.True(state.Enabled);
        Assert.NotNull(state.SignaturesUpdated);
        Antivirus.Threats();
    }

    [Fact, Trait("Speed", "Slow")]
    public async Task Antivirus_quick_scan_finishes()
    {
        if (!AntivirusProbe.DefenderInUse) return;
        var start = DateTime.Now.AddSeconds(-1);
        var quick = Antivirus.ScanAsync(ScanKind.Quick);
        await Task.Delay(3000);
        // Windows hace un análisis a la vez: el segundo se rechaza con un motivo que se entiende.
        var busy = await Assert.ThrowsAsync<InvalidOperationException>(() => Antivirus.ScanAsync(ScanKind.Folder, _folder));
        output.WriteLine(busy.Message);
        await quick;
        Assert.True(Antivirus.State().QuickScanEnd >= start);
    }

    [Fact]
    public void Threat_files_are_readable()
    {
        Assert.Equal(@"C:\a b.exe", Antivirus.CleanResource(@"file:_C:\a b.exe"));
        Assert.Equal(@"C:\a.exe", Antivirus.CleanResource(@"C:\a.exe"));
    }
}
