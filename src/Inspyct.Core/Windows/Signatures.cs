using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32.SafeHandles;

namespace Inspyct.Core.Windows;

/// <summary>
/// Dice quién firmó un programa. Windows guarda la firma adentro del archivo o en un catálogo aparte,
/// así que hay que mirar los dos lugares. Nunca sale a internet: usa solo lo que Windows ya tiene.
/// </summary>
public static class Signatures
{
    private static readonly ConcurrentDictionary<string, Program> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string StoreApps =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps") + "\\";

    public static void ClearCache() => Cache.Clear();

    public static Program Describe(string path) => Cache.GetOrAdd(path, p => new Program(p, Check(p), Stamp(p)));

    /// <summary>Huella barata: cambia si el archivo se reemplaza.</summary>
    public static string Stamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? $"{info.Length}-{info.LastWriteTimeUtc.Ticks}" : "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return "";
        }
    }

    public static Signature Check(string path)
    {
        try
        {
            // Windows no deja escribir en esta carpeta y exige firma para instalar algo ahí.
            if (path.StartsWith(StoreApps, StringComparison.OrdinalIgnoreCase))
                return new Signature(SignatureState.Signed, "Microsoft Store");
            if (!File.Exists(path)) return new Signature(SignatureState.Missing);

            var embedded = VerifyFile(path);
            if (embedded == 0) return Signed(SignatureState.Signed, path);
            if (embedded is TrustNoSignature or TrustSubjectFormUnknown or TrustProviderUnknown)
                return VerifyCatalog(path) ?? new Signature(SignatureState.Unsigned);
            return VerifyCatalog(path) ?? Signed(SignatureState.Invalid, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new Signature(SignatureState.Unreadable);
        }
    }

    private static Signature Signed(SignatureState state, string signedFile)
    {
        try
        {
#pragma warning disable SYSLIB0057 // No hay reemplazo para leer el firmante de un ejecutable.
            using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(signedFile));
#pragma warning restore SYSLIB0057
            var organization = certificate.SubjectName.EnumerateRelativeDistinguishedNames()
                .FirstOrDefault(n => !n.HasMultipleElements && n.GetSingleElementType().Value == "2.5.4.10")?.GetSingleElementValue();
            return new Signature(state, certificate.GetNameInfo(X509NameType.SimpleName, false), organization ?? "");
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return new Signature(state);
        }
    }

    private static uint VerifyFile(string path)
    {
        var file = new FileInfoNative { Size = (uint)Marshal.SizeOf<FileInfoNative>(), Path = path };
        return Verify(file, 1);
    }

    private static Signature? VerifyCatalog(string path)
    {
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        foreach (var algorithm in (string[])["SHA256", "SHA1"])
        {
            if (!CryptCATAdminAcquireContext2(out var admin, 0, algorithm, 0, 0)) continue;
            try
            {
                uint size = 0;
                CryptCATAdminCalcHashFromFileHandle2(admin, handle, ref size, null, 0);
                if (size == 0) continue;
                var hash = new byte[size];
                if (!CryptCATAdminCalcHashFromFileHandle2(admin, handle, ref size, hash, 0)) continue;

                nint previous = 0;
                var context = CryptCATAdminEnumCatalogFromHash(admin, hash, size, 0, ref previous);
                if (context == 0) continue;
                try
                {
                    var info = new CatalogInfoNative { Size = (uint)Marshal.SizeOf<CatalogInfoNative>() };
                    if (!CryptCATCatalogInfoFromContext(context, ref info, 0)) continue;
                    var pinned = GCHandle.Alloc(hash, GCHandleType.Pinned);
                    try
                    {
                        var member = new CatalogMemberNative
                        {
                            Size = (uint)Marshal.SizeOf<CatalogMemberNative>(),
                            CatalogPath = info.CatalogFile,
                            MemberTag = Convert.ToHexString(hash),
                            MemberPath = path,
                            MemberHash = pinned.AddrOfPinnedObject(),
                            MemberHashSize = size,
                            Admin = admin,
                        };
                        if (Verify(member, 2) == 0) return Signed(SignatureState.Signed, info.CatalogFile);
                    }
                    finally { pinned.Free(); }
                }
                finally { CryptCATAdminReleaseCatalogContext(admin, context, 0); }
            }
            finally { CryptCATAdminReleaseContext(admin, 0); }
        }
        return null;
    }

    private static uint Verify<T>(T subject, uint kind) where T : struct
    {
        var subjectPointer = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
        Marshal.StructureToPtr(subject, subjectPointer, false);
        try
        {
            var data = new TrustDataNative
            {
                Size = (uint)Marshal.SizeOf<TrustDataNative>(),
                UiChoice = 2,
                UnionChoice = kind,
                Subject = subjectPointer,
                StateAction = 1,
                // Sin consultar revocaciones y sin salir a internet.
                ProviderFlags = 0x10 | 0x1000,
            };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var result = WinVerifyTrust(-1, ref action, ref data);
            data.StateAction = 2;
            WinVerifyTrust(-1, ref action, ref data);
            return result;
        }
        finally
        {
            Marshal.DestroyStructure<T>(subjectPointer);
            Marshal.FreeHGlobal(subjectPointer);
        }
    }

    private const uint TrustNoSignature = 0x800B0100;
    private const uint TrustSubjectFormUnknown = 0x800B0003;
    private const uint TrustProviderUnknown = 0x800B0001;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfoNative
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Path;
        public nint File;
        public nint KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CatalogMemberNative
    {
        public uint Size;
        public uint CatalogVersion;
        [MarshalAs(UnmanagedType.LPWStr)] public string CatalogPath;
        [MarshalAs(UnmanagedType.LPWStr)] public string MemberTag;
        [MarshalAs(UnmanagedType.LPWStr)] public string MemberPath;
        public nint MemberFile;
        public nint MemberHash;
        public uint MemberHashSize;
        public nint CatalogContext;
        public nint Admin;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CatalogInfoNative
    {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string CatalogFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustDataNative
    {
        public uint Size;
        public nint PolicyCallback;
        public nint SipClient;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public nint Subject;
        public uint StateAction;
        public nint StateData;
        public nint UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public nint SignatureSettings;
    }

    [DllImport("wintrust.dll")]
    private static extern uint WinVerifyTrust(nint window, ref Guid action, ref TrustDataNative data);

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptCATAdminAcquireContext2(out nint admin, nint subsystem, string algorithm, nint policy, uint flags);

    [DllImport("wintrust.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptCATAdminCalcHashFromFileHandle2(nint admin, SafeFileHandle file, ref uint size, byte[]? hash, uint flags);

    [DllImport("wintrust.dll", SetLastError = true)]
    private static extern nint CryptCATAdminEnumCatalogFromHash(nint admin, byte[] hash, uint size, uint flags, ref nint previous);

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptCATCatalogInfoFromContext(nint context, ref CatalogInfoNative info, uint flags);

    [DllImport("wintrust.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptCATAdminReleaseCatalogContext(nint admin, nint context, uint flags);

    [DllImport("wintrust.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptCATAdminReleaseContext(nint admin, uint flags);
}
