namespace IoTMate.Contracts;

/// <summary>
/// Stable public identity for the IoTMate product family.
/// </summary>
public static class ProductIdentity
{
    /// <summary>Display name used by clients and the portal.</summary>
    public const string Name = "IoTMate";

    /// <summary>Public product domain.</summary>
    public const string Domain = "iotmate.net";

    /// <summary>Current development version.</summary>
    public const string Version = "0.1.0-dev";
}

/// <summary>
/// Product maturity labels returned by the portal and client diagnostics.
/// </summary>
public enum ProductMaturity
{
    /// <summary>The capability is described and planned.</summary>
    Planned,

    /// <summary>A working prototype exists.</summary>
    Prototype,

    /// <summary>The capability is available for preview use.</summary>
    Preview,

    /// <summary>The capability passed its stable release gates.</summary>
    Stable
}

/// <summary>
/// Minimal product information shared by the portal and native clients.
/// </summary>
public sealed record ProductInfo(
    string Name,
    string Domain,
    string Version,
    ProductMaturity Maturity,
    string ClientRole,
    string PortalRole);

/// <summary>
/// A workspace selected by the local client.
/// </summary>
public sealed record WorkspaceDescriptor(
    string RootPath,
    string DisplayName,
    string? GitRemote,
    string? Revision,
    bool HasLocalIndex,
    bool SyncEnabled);

/// <summary>
/// Current local or remote synchronization state.
/// </summary>
public sealed record SyncState(
    string WorkspaceId,
    string Provider,
    string Status,
    string? LocalRevision,
    string? RemoteRevision,
    int PendingChanges,
    int Conflicts,
    DateTimeOffset? LastCompletedAt);
