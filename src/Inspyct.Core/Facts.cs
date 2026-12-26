namespace Inspyct.Core;

// Lo que traen los lectores. Las reglas solo conocen estos datos, nunca Windows.

public enum SignatureState { Signed, Unsigned, Invalid, Missing, Unreadable }

/// <param name="Signer">Nombre del certificado, como "Google LLC".</param>
/// <param name="Organization">Empresa dueña del certificado; a veces no es igual al nombre.</param>
public sealed record Signature(SignatureState State, string Signer = "", string Organization = "")
{
    public bool IsTrusted => State == SignatureState.Signed;
    /// <summary>Sin firma o con la firma rota. "No se pudo leer" no cuenta como sospecha.</summary>
    public bool IsDoubtful => State is SignatureState.Unsigned or SignatureState.Invalid;
    public bool IsMicrosoft => IsTrusted && Organization.Equals("Microsoft Corporation", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Un archivo de programa, con su firma y una huella que cambia si cambia el archivo.</summary>
public sealed record Program(string Path, Signature Signature, string Stamp = "")
{
    public string FileName => System.IO.Path.GetFileName(Path);
}

public sealed record InstalledApp(string Name, string Publisher, string Version, DateTime? InstalledOn, string Location);

public sealed record RemoteSession(string Tool, DateTime Start, DateTime? End, string Who);
public sealed record RemoteTool(string Id, string Name, bool Running, bool Unattended, string? Path, string? LogPath, IReadOnlyList<RemoteSession> Sessions);
public sealed record RemoteDesktopState(bool Enabled, bool RequiresSignInFirst, IReadOnlyList<RemoteSession> Sessions);
public sealed record ServiceState(string Name, string DisplayName, bool Running, bool AutoStart);
public sealed record LocalUser(string Name, bool Enabled, bool IsAdmin, bool IsGuest);
public sealed record Share(string Name, string Path, bool? EveryoneCanWrite);

public sealed record SignIn(DateTime When, string User, string From, bool Success, bool RemoteDesktop);
/// <param name="Property">ExclusionPath, ExclusionProcess o ExclusionExtension, como los llama Windows.</param>
public sealed record AntivirusExclusion(string Property, string Value);
public sealed record UserCreated(DateTime When, string Name, string By);

/// <summary>Lo único que Windows no deja leer sin permiso de administrador.</summary>
public sealed record AdminData(
    IReadOnlyList<SignIn> SignIns,
    DateTime? SignInsSince,
    IReadOnlyList<UserCreated> UsersCreated,
    IReadOnlyList<AntivirusExclusion> Exclusions);

public enum DeviceKind { Camera, Microphone, Location }
public sealed record DeviceUse(DeviceKind Device, string App, Program? Program, DateTime Start, DateTime? End)
{
    public bool InUse => End is null;
}

public enum StartSource { RunUser, RunMachine, RunMachine32, RunOnce, StartupUser, StartupMachine, Service, Task }
public sealed record Autorun(StartSource Source, string Name, string Command, string Arguments, Program Program, bool Enabled);

public enum OddKind { Wmi, Debugger, Winlogon, AppInit }
public sealed record OddStart(OddKind Kind, string Name, string Command);

public sealed record RunningProgram(int Pid, Program Program);
public sealed record DisguisedFile(string Path, string LooksLike);

public enum ExtensionOrigin { Store, OutsideStore, Folder, Forced }
public sealed record BrowserExtension(string Browser, string Profile, string Id, string Name, bool Enabled, ExtensionOrigin Origin, bool ReadsEverySite);
public enum SitePermissionKind { Notifications, Camera, Microphone }
public sealed record SitePermission(string Browser, string Profile, SitePermissionKind Kind, string Site);
public sealed record BrowserPolicy(string Browser, string Name, string Value, bool ForcesExtension);
public sealed record BrowserData(
    IReadOnlyList<string> Browsers,
    IReadOnlyList<BrowserExtension> Extensions,
    IReadOnlyList<SitePermission> Permissions,
    IReadOnlyList<BrowserPolicy> Policies,
    IReadOnlyList<string> Unreadable);

public sealed record Endpoint(string LocalAddress, int LocalPort, string RemoteAddress, int RemotePort, bool Listening, int Pid, Program? Program, string ProcessName);
public sealed record ProxyState(bool Enabled, string Server, string AutoConfigUrl);
public sealed record HostsEntry(string Address, string Host);
public sealed record FirewallRule(string Name, Program Program);
public enum WifiSecurity { NotWifi, Open, Old, Good, Unknown }

public sealed record AntivirusProduct(string Name, bool Active, bool UpToDate, bool IsDefender);
public sealed record DefenderState(bool Enabled, bool RealTime, DateTime? SignaturesUpdated, DateTime? QuickScanEnd, TimeSpan? QuickScanTook, DateTime? FullScanEnd, TimeSpan? FullScanTook);
public sealed record Threat(long Id, string Name, int Severity, bool Active, IReadOnlyList<string> Files, DateTime? When);
public sealed record WindowsVersion(string Name, int Build, bool LongSupport);
public sealed record HardeningState(bool UacEnabled, bool UacPrompts, bool SmartScreen, bool? SecureBoot, bool? DiskEncrypted);
