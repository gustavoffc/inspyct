using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Inspyct.Core;
using Inspyct.Core.Windows;

namespace Inspyct.App;

/// <summary>Lo que la app sabe en cada momento. Las páginas solo lo muestran.</summary>
/// <param name="startHelper">Cómo se abre la copia con permiso. Las pruebas la reemplazan para no pedirle nada a nadie.</param>
public sealed class AppState(Store store, Func<Task<HelperClient?>>? startHelper = null)
{
    private readonly Func<Task<HelperClient?>> _startHelper = startHelper ?? (() => HelperClient.StartAsync(Environment.ProcessPath!));
    private HelperClient? _helper;
    private AdminData? _admin;
    private Report? _raw;

    public Store Store { get; } = store;
    /// <summary>Último resultado, con lo que la persona ya reconoció pasado a "bien".</summary>
    public Report? Report { get; private set; }
    public bool IsChecking { get; private set; }
    public bool IsWaitingForPermission { get; private set; }
    public (int Done, int Total) Progress { get; private set; }

    public ScanKind? Scanning { get; private set; }
    public DateTime ScanStarted { get; private set; }
    public bool IsStopping { get; private set; }
    public Text? ScanMessage { get; private set; }

    public event Action? Changed;
    private void Notify() => Changed?.Invoke();

    // Para sacar fotos de cada pantalla sin tener que revisar ni analizar de verdad.
    internal void Show(Report report) { _raw = report; IsChecking = IsWaitingForPermission = false; Refresh(); }
    internal void ShowProgress(bool waiting, int done) { (IsChecking, IsWaitingForPermission, Progress) = (true, waiting, (done, Checker.All.Count)); Notify(); }
    internal void ShowScan(ScanKind? kind, DateTime started) { (Scanning, ScanStarted) = (kind, started); Notify(); }

    private void Refresh()
    {
        Report = _raw is null ? null : _raw with { Findings = [.. _raw.Findings.Select(Store.Apply)] };
        Notify();
    }

    public async Task CheckAsync()
    {
        if (IsChecking) return;
        IsChecking = IsWaitingForPermission = true;
        Progress = (0, Checker.All.Count);
        Notify();
        try
        {
            _admin = await ReadAdminAsync();
            IsWaitingForPermission = false;
            Notify();
            Signatures.ClearCache();
            _raw = await Checker.RunAsync(_admin, new Progress<(int, int)>(p => { if (!IsChecking) return; Progress = p; Notify(); }));
        }
        finally
        {
            IsChecking = IsWaitingForPermission = false;
            Refresh();
        }
    }

    private async Task<AdminData?> ReadAdminAsync()
    {
        if (await HelperAsync() is not { } helper) return null;
        var reply = await helper.SendAsync(new HelperRequest(HelperTask.ReadAdminData));
        return reply.Ok ? JsonSerializer.Deserialize<AdminData>(reply.Value) : null;
    }

    /// <summary>Pide permiso una sola vez mientras la ventana esté abierta. Null si la persona dice que no.</summary>
    private async Task<HelperClient?> HelperAsync()
    {
        if (_helper is { IsConnected: true }) return _helper;
        if (_helper is not null) await _helper.DisposeAsync();
        try { return _helper = await _startHelper(); }
        catch (Exception e) when (e is OperationCanceledException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Debug.WriteLine(e);
            return _helper = null;
        }
    }

    public bool HasPermission => _helper is { IsConnected: true };

    public void Acknowledge(Finding finding, bool known) { Store.Acknowledge(finding, known); Refresh(); }

    /// <summary>Hace el cambio, vuelve a revisar y devuelve qué decirle a la persona.</summary>
    public async Task<Text> FixAsync(Finding finding)
    {
        var request = finding.Fix!;
        var reply = await SendAsync(new HelperRequest(HelperTask.Apply, request), Fixes.NeedsAdmin(request));
        if (reply is null) return new Text("fix.denied");
        if (reply.Gone) return new Text("fix.gone");
        if (!reply.Ok) return new Text("fix.error", reply.Error);

        var args = finding.Title.Args.Select(a => a is Text t ? Loc.Get(t) : a.ToString() ?? "").ToArray();
        Store.Add(new Change(Guid.NewGuid().ToString("N"), DateTime.Now, request, reply.Value, finding.Title.Key, args, finding.Check));
        await RepeatAsync(finding.Check);
        var still = _raw!.Findings.Any(f => f.Id == finding.Id && f.Status == finding.Status && f.Title.Key == finding.Title.Key);
        return new Text(still ? "fix.still" : "fix.done");
    }

    public async Task<Text> UndoAsync(Change change)
    {
        var reply = await SendAsync(new HelperRequest(HelperTask.Undo, change.Request, change.Before), Fixes.NeedsAdmin(change.Request));
        if (reply is null) return new Text("fix.denied");
        if (!reply.Ok && !reply.Gone) return new Text("fix.error", reply.Error);
        Store.MarkUndone(change.Id);
        if (_raw is not null) await RepeatAsync(change.Check);
        Notify();
        return new Text(reply.Gone ? "fix.gone" : "changes.back");
    }

    private async Task<HelperReply?> SendAsync(HelperRequest request, bool needsAdmin)
    {
        if (!needsAdmin) return await Task.Run(() => HelperServer.Answer(JsonSerializer.Serialize(request)));
        return await HelperAsync() is { } helper ? await helper.SendAsync(request) : null;
    }

    private async Task RepeatAsync(string check)
    {
        // Lo que lee el administrador también pudo cambiar.
        if (HasPermission) _admin = await ReadAdminAsync() ?? _admin;
        var fresh = await Checker.RepeatAsync(check, _admin);
        var findings = _raw!.Findings.ToList();
        var at = findings.FindIndex(f => f.Check == check);
        findings.RemoveAll(f => f.Check == check);
        findings.InsertRange(Math.Max(0, at), fresh);
        _raw = _raw with { Findings = findings };
        Refresh();
    }

    public async Task ScanAsync(ScanKind kind, string? path = null)
    {
        if (Scanning is not null) return;
        (Scanning, ScanStarted, IsStopping, ScanMessage) = (kind, DateTime.Now, false, null);
        Notify();
        try
        {
            await Antivirus.ScanAsync(kind, path);
            var took = Loc.Duration(DateTime.Now - ScanStarted);
            var found = await Task.Run(() => Antivirus.Threats().Count(t => t.When >= ScanStarted));
            ScanMessage = IsStopping ? new Text("av.stopped") : found == 0 ? new Text("av.clean", took) : new Text("av.found", took, found);
        }
        catch (Exception e) { ScanMessage = IsStopping ? new Text("av.stopped") : new Text("av.failed", e.Message); }
        finally
        {
            (Scanning, IsStopping) = (null, false);
            if (_raw is not null) await RepeatAsync("threats"); else Notify();
        }
    }

    public async Task StopScanAsync()
    {
        IsStopping = true;
        ScanMessage = null;
        Notify();
        var reply = await SendAsync(new HelperRequest(HelperTask.CancelScan), true);
        if (reply is { Ok: true }) return;
        IsStopping = false;
        if (Scanning is not null) ScanMessage = reply is null ? new Text("av.stop.denied") : new Text("av.stop.failed", reply.Error);
        Notify();
    }

    public async Task<Text?> OfflineScanAsync() => await SendAsync(new HelperRequest(HelperTask.OfflineScan), true) switch
    {
        null => new Text("fix.denied"),
        { Ok: false } reply => new Text("av.failed", reply.Error),
        _ => null,
    };

    public async Task<Text> RemoveThreatsAsync()
    {
        var reply = await SendAsync(new HelperRequest(HelperTask.RemoveThreats), true);
        if (_raw is not null) await RepeatAsync("threats");
        return reply is null ? new Text("fix.denied") : reply.Ok ? new Text("av.removed") : new Text("fix.error", reply.Error);
    }
}
