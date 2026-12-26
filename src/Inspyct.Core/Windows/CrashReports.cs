using System.Runtime.InteropServices;

namespace Inspyct.Core.Windows;

/// <summary>
/// Cuando un programa se cae, Windows puede mandarle a Microsoft un informe con parte de su memoria.
/// Acá la memoria tiene los resultados de la revisión, así que si inSPYct se cae, se cierra sin informe.
/// </summary>
public static class CrashReports
{
    private const uint FailCriticalErrors = 1, NoFaultErrorBox = 2;

    public static void Disable()
    {
        SetErrorMode(GetErrorMode() | FailCriticalErrors | NoFaultErrorBox);
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Environment.Exit(1);
    }

    [DllImport("kernel32.dll")] private static extern uint GetErrorMode();
    [DllImport("kernel32.dll")] private static extern uint SetErrorMode(uint mode);
}
