using System.Diagnostics;
using Inspyct.App;
using Inspyct.Core;
using Inspyct.Core.Windows;
using Microsoft.Win32;

namespace Inspyct.Tests;

/// <summary>El recorrido de una persona, sin la ventana y sin dar permiso de administrador.</summary>
public sealed class AppTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("inspyct").FullName;
    public void Dispose() => Directory.Delete(_folder, true);
    private AppState State() => new(new Store(_folder), () => Task.FromResult<HelperClient?>(null));

    [Fact]
    public async Task Find_turn_off_undo_and_recognize()
    {
        // Un programa sin firma que arranca solo: el propio archivo de pruebas.
        var name = $"inSPYct-prueba-{Guid.NewGuid():N}";
        using var run = Registry.CurrentUser.CreateSubKey(Autoruns.RunPath);
        run.SetValue(name, $"\"{Path.ChangeExtension(typeof(AppState).Assembly.Location, "exe")}\"");
        try
        {
            var state = State();
            Finding? Mine() => state.Report!.Findings.SingleOrDefault(f => f.Title.Args.Contains(name));

            await state.CheckAsync();
            Assert.False(state.IsChecking);
            Assert.Equal(2, state.Report!.Findings.Count(f => f.NeedsAdmin)); // Dijo que no: queda gris y el resto está.
            // "Mirar", o "resolver" si el proyecto está en una carpeta temporal: ahí es sospechoso de verdad.
            var status = Mine()!.Status;
            Assert.True(status is Status.Look or Status.Fix, $"{status}");

            Assert.Equal("fix.done", (await state.FixAsync(Mine()!)).Key);
            Assert.Null(Mine());
            Assert.False(Autoruns.Read().Single(a => a.Name == name).Enabled);

            Assert.Equal("changes.back", (await state.UndoAsync(state.Store.Changes.Single())).Key);
            Assert.True(state.Store.Changes.Single().Undone);
            Assert.Equal(status, Mine()!.Status);

            state.Acknowledge(Mine()!, true);
            Assert.True(Mine() is { Status: Status.Good, Acknowledged: true });
        }
        finally
        {
            run.DeleteValue(name, false);
            using var approved = Registry.CurrentUser.OpenSubKey(Autoruns.ApprovedPath + "Run", true);
            approved?.DeleteValue(name, false);
        }
    }

    [Fact]
    public async Task Without_permission_nothing_changes()
    {
        var state = State();
        var finding = new Finding("x", Area.Access, Status.Good, new Text("remote.assistance.on.t"), new Text("remote.assistance.on.d")) { Fix = new FixRequest(FixKind.RemoteAssistance) };
        Assert.Equal("fix.denied", (await state.FixAsync(finding)).Key);
        Assert.Empty(state.Store.Changes);
    }

    [Fact]
    public async Task Helper_refuses_a_stranger()
    {
        // Lo abre el programa de pruebas y no inSPYct: tiene que cerrarse sin atender nada.
        var program = Path.ChangeExtension(typeof(AppState).Assembly.Location, "exe");
        await using var helper = await HelperClient.StartAsync(program, elevated: false);
        Assert.False((await helper!.SendAsync(new HelperRequest(HelperTask.ReadAdminData))).Ok);
        Assert.Equal("", (await helper.SendAsync(new HelperRequest(HelperTask.CancelScan))).Value);
    }

    /// <summary>Abre la ventana de verdad. Si la dibuja la placa de video, su controlador ocupa más de 100 MB en este proceso.</summary>
    [Fact, Trait("Speed", "Slow")]
    public async Task Window_uses_little_memory()
    {
        using var app = Process.Start(Path.ChangeExtension(typeof(AppState).Assembly.Location, "exe"));
        try
        {
            for (var i = 0; i < 100 && app.MainWindowHandle == 0; i++) { await Task.Delay(100); app.Refresh(); }
            Assert.NotEqual(0, app.MainWindowHandle);
            await Task.Delay(2000);
            app.Refresh();
            Assert.InRange(app.PrivateMemorySize64 / 1048576, 1, 100);
        }
        finally
        {
            app.CloseMainWindow();
            if (!app.WaitForExit(5000)) app.Kill();
        }
    }

    [Fact]
    public void Same_shutdown_shows_once()
    {
        var at = new DateTime(2026, 1, 1, 3, 7, 0);
        TimelineEvent Off(int seconds, string who) => new(at.AddSeconds(seconds), TimelineKind.Power, new Text("timeline.power.restart"), who);
        Assert.Equal(["Explorer.EXE"], Events.WithoutRepeats([Off(5, "winlogon.exe"), Off(0, "Explorer.EXE")]).Select(e => e.Detail));
        Assert.Equal(2, Events.WithoutRepeats([Off(0, "a"), Off(600, "b")]).Count);
    }
}
