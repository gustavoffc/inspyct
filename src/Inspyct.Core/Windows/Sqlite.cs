using System.Runtime.InteropServices;

namespace Inspyct.Core.Windows;

/// <summary>Lo mínimo para leer una tabla con el SQLite que ya trae Windows. Solo lectura.</summary>
internal static class Sqlite
{
    public static List<string[]> Read(string file, string query)
    {
        // "immutable" lee sin pedir turno, así funciona con el navegador abierto.
        var address = "file:" + Uri.EscapeDataString(file.Replace('\\', '/')).Replace("%2F", "/").Replace("%3A", ":") + "?immutable=1";
        var rows = new List<string[]>();
        if (sqlite3_open_v2(address, out var database, 0x1 | 0x40, null) != 0)
        {
            sqlite3_close(database);
            throw new IOException($"SQLite: {file}");
        }
        try
        {
            if (sqlite3_prepare_v2(database, query, -1, out var statement, 0) != 0) throw new IOException($"SQLite: {query}");
            try
            {
                var columns = sqlite3_column_count(statement);
                while (sqlite3_step(statement) == 100)
                    rows.Add([.. Enumerable.Range(0, columns).Select(i => Marshal.PtrToStringUTF8(sqlite3_column_text(statement, i)) ?? "")]);
            }
            finally { sqlite3_finalize(statement); }
        }
        finally { sqlite3_close(database); }
        return rows;
    }

    internal static void Execute(string file, string command)
    {
        if (sqlite3_open_v2(file, out var database, 0x2 | 0x4, null) != 0) throw new IOException(file);
        try { if (sqlite3_exec(database, command, 0, 0, 0) != 0) throw new IOException(command); }
        finally { sqlite3_close(database); }
    }

    private const string Library = "winsqlite3.dll";
    [DllImport(Library)] private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string name, out nint database, int flags, string? vfs);
    [DllImport(Library)] private static extern int sqlite3_close(nint database);
    [DllImport(Library)] private static extern int sqlite3_prepare_v2(nint database, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int length, out nint statement, nint tail);
    [DllImport(Library)] private static extern int sqlite3_step(nint statement);
    [DllImport(Library)] private static extern int sqlite3_column_count(nint statement);
    [DllImport(Library)] private static extern nint sqlite3_column_text(nint statement, int column);
    [DllImport(Library)] private static extern int sqlite3_finalize(nint statement);
    [DllImport(Library)] private static extern int sqlite3_exec(nint database, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, nint callback, nint argument, nint error);
}
