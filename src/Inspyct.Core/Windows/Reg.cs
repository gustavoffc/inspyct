using System.Security;
using Microsoft.Win32;

namespace Inspyct.Core.Windows;

/// <summary>Lectura del registro que no se cae si falta una clave o Windows no deja leerla.</summary>
internal static class Reg
{
    public static readonly RegistryKey Machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
    public static readonly RegistryKey Machine32 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
    public static readonly RegistryKey User = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);

    public static RegistryKey? Open(RegistryKey root, string path)
    {
        try { return root.OpenSubKey(path); }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }

    public static object? Value(RegistryKey root, string path, string name)
    {
        using var key = Open(root, path);
        return key?.GetValue(name);
    }

    public static int? Number(RegistryKey root, string path, string name) => Value(root, path, name) as int?;
    public static string String(RegistryKey root, string path, string name) => Value(root, path, name) as string ?? "";
}
