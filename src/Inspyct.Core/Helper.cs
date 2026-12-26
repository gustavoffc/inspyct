using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;

namespace Inspyct.Core;

/// <summary>Lo único que se le puede pedir a la copia con permiso de administrador.</summary>
public enum HelperTask { ReadAdminData, Apply, Undo, CancelScan, RemoveThreats, OfflineScan }

public sealed record HelperRequest(HelperTask Task, FixRequest? Fix = null, string Before = "");
public sealed record HelperReply(bool Ok, string Value = "", string Error = "", bool Gone = false);

/// <summary>
/// La ventana nunca corre como administrador. Cuando hace falta, abre una segunda copia del programa con permiso,
/// que solo entiende las tareas de <see cref="HelperTask"/>. Se hablan por un canal con un nombre al azar,
/// y cada lado verifica que el otro sea quien dice ser.
/// </summary>
public sealed class HelperClient : IAsyncDisposable
{
    private readonly NamedPipeServerStream _pipe;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _turn = new(1, 1);

    private HelperClient(NamedPipeServerStream pipe)
    {
        _pipe = pipe;
        _reader = new StreamReader(pipe);
        _writer = new StreamWriter(pipe) { AutoFlush = true };
    }

    public bool IsConnected => _pipe.IsConnected;

    /// <summary>Devuelve null si la persona no da permiso.</summary>
    public static async Task<HelperClient?> StartAsync(string program, bool elevated = true)
    {
        var name = $"inspyct-{Guid.NewGuid():N}";
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        // El administrador puede ser otra cuenta de la misma computadora.
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        var pipe = NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
        try
        {
            var start = new ProcessStartInfo(program) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
            foreach (var argument in new[] { HelperServer.Argument, name, $"{Environment.ProcessId}" }) start.ArgumentList.Add(argument);
            if (elevated) start.Verb = "runas";
            using var process = await Task.Run(() => Process.Start(start)) ?? throw new InvalidOperationException(program);
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await pipe.WaitForConnectionAsync(limit.Token);
            if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var client) || client != process.Id) throw new UnauthorizedAccessException("pipe");
            return new HelperClient(pipe);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) // La persona dijo que no.
        {
            await pipe.DisposeAsync();
            return null;
        }
        catch
        {
            await pipe.DisposeAsync();
            throw;
        }
    }

    public async Task<HelperReply> SendAsync(HelperRequest request)
    {
        await _turn.WaitAsync();
        try
        {
            await _writer.WriteLineAsync(JsonSerializer.Serialize(request));
            return await _reader.ReadLineAsync() is { } line ? JsonSerializer.Deserialize<HelperReply>(line)! : new HelperReply(false, Error: "closed");
        }
        catch (IOException e) { return new HelperReply(false, Error: e.Message); }
        finally { _turn.Release(); }
    }

    public async ValueTask DisposeAsync() => await _pipe.DisposeAsync();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint process);
}

public static class HelperServer
{
    public const string Argument = "--helper";

    /// <summary>Atiende pedidos hasta que la ventana se cierra.</summary>
    public static int Run(string pipeName, int parent)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut);
        pipe.Connect(10000);
        // Del otro lado tiene que estar la ventana que lo abrió, y ser este mismo programa.
        if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var server) || server != parent) return 2;
        if (!string.Equals(Windows.Programs.PathOf(parent), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return 3;

        // Sin "using": al cerrarse la ventana el canal ya está roto, y despedirse por él daría error.
        var reader = new StreamReader(pipe);
        var writer = new StreamWriter(pipe) { AutoFlush = true };
        try
        {
            while (reader.ReadLine() is { } line) writer.WriteLine(JsonSerializer.Serialize(Answer(line)));
        }
        catch (IOException) { /* Cerraron la ventana mientras se hacía algo: no queda a quién contestarle. */ }
        return 0;
    }

    public static HelperReply Answer(string line)
    {
        try
        {
            var request = JsonSerializer.Deserialize<HelperRequest>(line) ?? throw new JsonException();
            return new HelperReply(true, request.Task switch
            {
                HelperTask.ReadAdminData => JsonSerializer.Serialize(Fixes.ReadAdminData()),
                HelperTask.Apply => Fixes.Apply(request.Fix!),
                HelperTask.Undo => Do(() => Fixes.Undo(request.Fix!, request.Before)),
                HelperTask.CancelScan => Do(Antivirus.Cancel),
                HelperTask.RemoveThreats => Do(() => Antivirus.RemoveThreatsAsync().GetAwaiter().GetResult()),
                HelperTask.OfflineScan => Do(() => Antivirus.OfflineScanAsync().GetAwaiter().GetResult()),
                _ => throw new ArgumentOutOfRangeException(nameof(line), request.Task, null),
            });
        }
        catch (FixTargetGoneException e) { return new HelperReply(false, Error: e.Message, Gone: true); }
        catch (Exception e) { return new HelperReply(false, Error: $"{e.GetType().Name}: {e.Message}"); }
    }

    private static string Do(Action action) { action(); return ""; }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint process);
}
