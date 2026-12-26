using System.Runtime.InteropServices;

namespace Inspyct.Core;

public static class KnownFolders
{
    /// <summary>Descargas, aunque la persona la haya movido a otro disco.</summary>
    public static readonly string Downloads = FindDownloads();

    private static string FindDownloads()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(ref id, 0, 0, out var pointer) != 0)
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        try { return Marshal.PtrToStringUni(pointer)!; }
        finally { Marshal.FreeCoTaskMem(pointer); }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, nint token, out nint path);
}
