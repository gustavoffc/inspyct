namespace Inspyct.Core;

/// <summary>Los cuatro estados que ve la persona, del más urgente al menos.</summary>
public enum Status { Fix, Look, Unknown, Good }

/// <summary>Las seis preguntas en las que se agrupa la revisión.</summary>
public enum Area { Access, Privacy, Hidden, Browser, Network, Protection }

/// <summary>Un texto sin traducir: la clave y sus datos. Se traduce recién al mostrarlo.</summary>
public sealed record Text(string Key, params object[] Args);

/// <summary>Lugares de Windows o del navegador que la app sabe abrir. Lista cerrada.</summary>
public enum OpenTarget
{
    Apps, WindowsUpdate, CameraPrivacy, MicrophonePrivacy, LocationPrivacy, WindowsSecurity, RemoteDesktop,
    UserAccountControl, SharedFolders, Users, Wifi, Encryption, FirewallRules, Proxy, FileLocation,
    BrowserExtensions, BrowserNotifications, BrowserSitePermissions,
}

/// <summary>Cambios que la app sabe hacer y deshacer. Lista cerrada.</summary>
public enum FixKind { StartupItem, ScheduledTask, Service, RemoteDesktop, RemoteAssistance, Guest, Firewall, Exclusion, Proxy }

public sealed record FixRequest(FixKind Kind, string Target = "", string Extra = "");

/// <summary>Un resultado de la revisión.</summary>
public sealed record Finding(string Id, Area Area, Status Status, Text Title, Text Explain)
{
    /// <summary>Chequeo que lo produjo; permite repetir solo ese después de un arreglo.</summary>
    public string Check { get; init; } = "";
    /// <summary>Datos técnicos, siempre plegados en pantalla.</summary>
    public IReadOnlyList<string> Details { get; init; } = [];
    /// <summary>Cambia si cambia lo observado: así "I know about it" deja de valer si el archivo es otro.</summary>
    public string Fingerprint { get; init; } = "";
    public FixRequest? Fix { get; init; }
    public IReadOnlyList<Text> Steps { get; init; } = [];
    public OpenTarget? Open { get; init; }
    public string OpenArgument { get; init; } = "";
    /// <summary>Archivo que se puede analizar con el antivirus desde el resultado.</summary>
    public string? ScanPath { get; init; }
    /// <summary>Registro de conexiones que conviene copiar antes de desinstalar.</summary>
    public string? LogPath { get; init; }
    /// <summary>Quedó sin revisar porque hace falta permiso de administrador.</summary>
    public bool NeedsAdmin { get; init; }
    /// <summary>La persona ya dijo "I know about it".</summary>
    public bool Acknowledged { get; init; }
}

public enum TimelineKind { Remote, SignIn, Installed, Camera, Microphone, Threat, Power, User }

public sealed record TimelineEvent(DateTime When, TimelineKind Kind, Text Title, string Detail = "", bool DateOnly = false);

public sealed record Report(
    DateTime When,
    TimeSpan Took,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<TimelineEvent> Timeline,
    IReadOnlyDictionary<TimelineKind, DateTime> Since)
{
    public int Count(Status status) => Findings.Count(f => f.Status == status);
}
