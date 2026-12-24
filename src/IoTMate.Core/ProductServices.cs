using IoTMate.Contracts;

namespace IoTMate.Core;

/// <summary>
/// Provides the immutable product metadata used by local hosts.
/// </summary>
public static class ProductMetadata
{
    /// <summary>Creates the current product information record.</summary>
    public static ProductInfo Current => new(
        ProductIdentity.Name,
        ProductIdentity.Domain,
        ProductIdentity.Version,
        ProductMaturity.Planned,
        "The native client is the primary engineering workspace.",
        "The portal provides downloads, documentation, selected sync and backup controls.");
}

/// <summary>
/// Policy values that keep cloud synchronization explicit and bounded.
/// </summary>
public sealed record SyncPolicy
{
    /// <summary>Whether the user has explicitly enabled synchronization.</summary>
    public bool Enabled { get; init; }

    /// <summary>Whether source content can be pushed without a preview.</summary>
    public bool RequirePreview { get; init; } = true;

    /// <summary>Whether credentials and local model assets are always excluded.</summary>
    public bool ExcludeSecretsAndModels { get; init; } = true;

    /// <summary>Default policy for a newly opened workspace.</summary>
    public static SyncPolicy Default { get; } = new();
}
