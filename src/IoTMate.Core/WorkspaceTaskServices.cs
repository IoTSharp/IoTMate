using System.ComponentModel;
using IoTMate.Contracts;

namespace IoTMate.Core;

/// <summary>
/// Runs a small allowlisted set of local .NET tasks with bounded output and wall-clock limits.
/// </summary>
public sealed class WorkspaceTaskService
{
    private readonly string _dotnetExecutablePath;
    private readonly WorkspaceService _workspace;

    /// <summary>Creates a task service using the configured dotnet executable.</summary>
    public WorkspaceTaskService(string dotnetExecutablePath = "dotnet.exe", WorkspaceService? workspace = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dotnetExecutablePath);
        _dotnetExecutablePath = dotnetExecutablePath;
        _workspace = workspace ?? new WorkspaceService();
    }

    /// <summary>Builds a solution or project without implicit package restore.</summary>
    public Task<WorkspaceTaskReceipt> BuildAsync(
        string workspacePath,
        string? targetPath = null,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
        => RunDotnetAsync(
            WorkspaceTaskKind.Build,
            workspacePath,
            targetPath,
            ["build", "-c", "Release", "--no-restore", "--nologo"],
            timeout ?? TimeSpan.FromMinutes(5),
            cancellationToken);

    /// <summary>Runs tests for a solution or project without implicit package restore.</summary>
    public Task<WorkspaceTaskReceipt> TestAsync(
        string workspacePath,
        string? targetPath = null,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
        => RunDotnetAsync(
            WorkspaceTaskKind.Test,
            workspacePath,
            targetPath,
            ["test", "-c", "Release", "--no-restore", "--nologo"],
            timeout ?? TimeSpan.FromMinutes(10),
            cancellationToken);

    /// <summary>Reads `dotnet --info` as a bounded diagnostic receipt.</summary>
    public Task<WorkspaceTaskReceipt> DiagnosticAsync(
        string workspacePath,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
        => RunDotnetAsync(
            WorkspaceTaskKind.Diagnostic,
            workspacePath,
            null,
            ["--info"],
            timeout ?? TimeSpan.FromSeconds(30),
            cancellationToken);

    /// <summary>Returns a blocked receipt until a separately approved C# Script runner is configured.</summary>
    public WorkspaceTaskReceipt CSharpScriptBlocked(
        string workspacePath,
        string? targetPath,
        string detail = "C# Script execution is blocked until an allowlisted runner and approval contract are configured.")
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new WorkspaceTaskReceipt(
            Guid.NewGuid().ToString("N"),
            WorkspaceTaskKind.CSharpScript,
            workspacePath,
            targetPath,
            WorkspaceTaskState.Blocked,
            null,
            string.Empty,
            string.Empty,
            now,
            now,
            detail);
    }

    private async Task<WorkspaceTaskReceipt> RunDotnetAsync(
        WorkspaceTaskKind kind,
        string workspacePath,
        string? targetPath,
        IReadOnlyList<string> commandArguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        DateTimeOffset startedAt = DateTimeOffset.UtcNow;
        string taskId = Guid.NewGuid().ToString("N");
        string root;
        try
        {
            root = WorkspaceAuthorization.Normalize(workspacePath);
            if (!Directory.Exists(root))
                return Receipt(taskId, kind, workspacePath, targetPath, WorkspaceTaskState.Unavailable, null, string.Empty, string.Empty, startedAt, "Workspace does not exist.");
        }
        catch (Exception exception) when (exception is ArgumentException or IOException)
        {
            return Receipt(taskId, kind, workspacePath, targetPath, WorkspaceTaskState.Unavailable, null, string.Empty, string.Empty, startedAt, exception.Message);
        }

        string? resolvedTarget = null;
        if (kind is WorkspaceTaskKind.Build or WorkspaceTaskKind.Test)
        {
            resolvedTarget = ResolveTarget(root, targetPath);
            if (resolvedTarget is null)
                return Receipt(taskId, kind, root, targetPath, WorkspaceTaskState.Unavailable, null, string.Empty, string.Empty, startedAt, "No bounded .NET solution or project target was found.");
        }

        var arguments = new List<string>(commandArguments);
        if (resolvedTarget is not null)
            arguments.Insert(1, resolvedTarget);

        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(timeout);
            ProcessResult result = await ProcessRunner.RunAsync(
                _dotnetExecutablePath,
                arguments,
                root,
                timeout,
                deadline.Token).ConfigureAwait(false);
            WorkspaceTaskState state = result.ExitCode == 0 ? WorkspaceTaskState.Succeeded : WorkspaceTaskState.Failed;
            return Receipt(taskId, kind, root, resolvedTarget, state, result.ExitCode, result.StandardOutput, result.StandardError, startedAt, state == WorkspaceTaskState.Succeeded ? "Task completed." : "dotnet returned a non-zero exit code.");
        }
        catch (OperationCanceledException)
        {
            WorkspaceTaskState state = cancellationToken.IsCancellationRequested
                ? WorkspaceTaskState.Canceled
                : WorkspaceTaskState.TimedOut;
            return Receipt(taskId, kind, root, resolvedTarget, state, null, string.Empty, string.Empty, startedAt, state == WorkspaceTaskState.Canceled ? "Task canceled by caller." : "Task exceeded its wall-clock limit.");
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or IOException)
        {
            return Receipt(taskId, kind, root, resolvedTarget, WorkspaceTaskState.Unavailable, null, string.Empty, string.Empty, startedAt, exception.Message);
        }
    }

    private string? ResolveTarget(string root, string? targetPath)
    {
        if (!string.IsNullOrWhiteSpace(targetPath))
        {
            if (Path.IsPathRooted(targetPath))
                return null;
            string candidate = Path.GetFullPath(Path.Combine(root, targetPath));
            WorkspaceGrant grant = new(root, null, DateTimeOffset.MinValue);
            if (!WorkspaceAuthorization.Contains(grant, candidate) || !File.Exists(candidate))
                return null;
            string extension = Path.GetExtension(candidate);
            return extension.Equals(".slnx", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".sln", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase)
                ? Path.GetRelativePath(root, candidate)
                : null;
        }

        IReadOnlyList<WorkspaceProjectInfo> projects = _workspace.DiscoverProjects(root);
        return projects
            .OrderByDescending(static project => project.RelativePath.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(static project => project.RelativePath.EndsWith(".sln", StringComparison.OrdinalIgnoreCase))
            .ThenBy(static project => project.RelativePath, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(static project => project.ProjectType is "dotnet-solution" or "dotnet-csharp")
            ?.RelativePath;
    }

    private static WorkspaceTaskReceipt Receipt(
        string taskId,
        WorkspaceTaskKind kind,
        string workspacePath,
        string? targetPath,
        WorkspaceTaskState state,
        int? exitCode,
        string standardOutput,
        string standardError,
        DateTimeOffset startedAt,
        string detail)
        => new(
            taskId,
            kind,
            workspacePath,
            targetPath,
            state,
            exitCode,
            standardOutput,
            standardError,
            startedAt,
            DateTimeOffset.UtcNow,
            detail);
}
