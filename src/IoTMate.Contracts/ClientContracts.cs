namespace IoTMate.Contracts;

/// <summary>
/// User-controlled local client preferences. Secrets and access tokens are intentionally absent.
/// </summary>
public sealed record ClientPreferences
{
    /// <summary>Last workspace selected by the user.</summary>
    public string? WorkspacePath { get; init; }

    /// <summary>Last visible client section.</summary>
    public string ActiveSection { get; init; } = "workspace";

    /// <summary>Whether closing the main window should hide it when a tray adapter is available.</summary>
    public bool MinimizeToTray { get; init; }

    /// <summary>Whether local in-window notifications are enabled.</summary>
    public bool NotificationsEnabled { get; init; } = true;

    /// <summary>OS bookmark for the last selected workspace, when the platform provides one.</summary>
    public string? WorkspaceBookmark { get; init; }

    /// <summary>Local engineering projects, never included in cloud requests.</summary>
    public EngineeringProject[] Projects
    {
        get;
        init => field = value is { Length: > 0 } ? value : [];
    } = [];

    /// <summary>Preferred industry for new projects and offline use.</summary>
    public string DefaultDomain { get; init; } = "general";
}

/// <summary>
/// Local directories owned by the IoTMate client.
/// </summary>
public sealed record ClientPaths(
    string RootDirectory,
    string ConfigDirectory,
    string DataDirectory,
    string CacheDirectory,
    string LogDirectory,
    string PreferencesFile);

/// <summary>
/// A workspace directory granted by the user through the native folder picker.
/// </summary>
public sealed record WorkspaceGrant(
    string RootPath,
    string? Bookmark,
    DateTimeOffset GrantedAt);

/// <summary>
/// The kind of item returned by the bounded workspace browser.
/// </summary>
public enum WorkspaceItemKind
{
    /// <summary>A directory.</summary>
    Directory,

    /// <summary>A regular file.</summary>
    File,
}

/// <summary>
/// One item in a workspace directory listing.
/// </summary>
public sealed record WorkspaceItem(
    string RelativePath,
    string Name,
    WorkspaceItemKind Kind,
    long? SizeBytes,
    DateTimeOffset LastWriteTimeUtc);

/// <summary>
/// A bounded text-file read with its content hash.
/// </summary>
public sealed record WorkspaceFileSnapshot(
    string RelativePath,
    long SizeBytes,
    string Sha256,
    string Text,
    bool Truncated);

/// <summary>
/// A recognized local project file.
/// </summary>
public sealed record WorkspaceProjectInfo(
    string RelativePath,
    string ProjectType,
    string? TargetFramework);

/// <summary>
/// One package reference discovered from a local .NET project.
/// </summary>
public sealed record WorkspacePackageReference(
    string Name,
    string? Version,
    bool VersionFromCentralManagement);

/// <summary>
/// Detailed local .NET project metadata discovered without executing project code.
/// </summary>
public sealed record WorkspaceProjectDetails(
    string RelativePath,
    string ProjectType,
    IReadOnlyList<string> TargetFrameworks,
    IReadOnlyList<WorkspacePackageReference> PackageReferences,
    bool UsesCentralPackageManagement);

/// <summary>
/// Read-only Git facts used by the M2 workspace surface.
/// </summary>
public sealed record GitWorkspaceDetails(
    string WorkspacePath,
    string? RootPath,
    string? Branch,
    string? Revision,
    IReadOnlyList<string> ChangedPaths,
    string? DiffStat,
    string State,
    string? Detail,
    DateTimeOffset CheckedAt);

/// <summary>
/// A bounded read-only Git diff.
/// </summary>
public sealed record WorkspaceGitDiff(
    string WorkspacePath,
    string? RelativePath,
    string Patch,
    string State,
    string? Detail,
    DateTimeOffset CreatedAt);

/// <summary>
/// A commit plan that has not been applied to the repository.
/// </summary>
public sealed record GitCommitPreview(
    string WorkspacePath,
    string Message,
    string? Branch,
    string? HeadRevision,
    IReadOnlyList<string> IncludedPaths,
    IReadOnlyList<string> ExcludedPaths,
    int PendingChanges,
    string? DiffStat,
    string State,
    string? Detail,
    DateTimeOffset CreatedAt);

/// <summary>
/// The bounded local task kinds exposed by M2.
/// </summary>
public enum WorkspaceTaskKind
{
    /// <summary>Build a selected .NET target without implicit restore.</summary>
    Build,

    /// <summary>Run tests for a selected .NET target without implicit restore.</summary>
    Test,

    /// <summary>Read bounded .NET diagnostic information.</summary>
    Diagnostic,

    /// <summary>A C# Script request that is blocked until an approved runner exists.</summary>
    CSharpScript,
}

/// <summary>
/// The terminal state of a bounded local task.
/// </summary>
public enum WorkspaceTaskState
{
    /// <summary>The process completed with exit code zero.</summary>
    Succeeded,

    /// <summary>The process completed with a non-zero exit code.</summary>
    Failed,

    /// <summary>The task exceeded its wall-clock budget.</summary>
    TimedOut,

    /// <summary>The caller canceled the task.</summary>
    Canceled,

    /// <summary>The requested executable or target was unavailable.</summary>
    Unavailable,

    /// <summary>The task is intentionally blocked by the current approval boundary.</summary>
    Blocked,
}

/// <summary>
/// A bounded build, test or diagnostic task receipt.
/// </summary>
public sealed record WorkspaceTaskReceipt(
    string TaskId,
    WorkspaceTaskKind Kind,
    string WorkspacePath,
    string? TargetPath,
    WorkspaceTaskState State,
    int? ExitCode,
    string StandardOutput,
    string StandardError,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    string? Detail);
