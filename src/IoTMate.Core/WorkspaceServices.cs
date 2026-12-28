using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using IoTMate.Contracts;

namespace IoTMate.Core;

/// <summary>
/// Provides bounded local workspace listing, text reads, hash-protected writes and project discovery.
/// </summary>
public sealed class WorkspaceService
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly string[] IgnoredDirectoryNames = [".git", "bin", "obj", "artifacts", "node_modules"];

    /// <summary>Lists one directory without following reparse-point directories.</summary>
    public Task<IReadOnlyList<WorkspaceItem>> ListAsync(
        string rootPath,
        string relativePath = "",
        int maxItems = 250,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxItems, 0);
        string directoryPath = ResolveInside(rootPath, relativePath);
        if (!Directory.Exists(directoryPath))
            throw new DirectoryNotFoundException(directoryPath);

        var items = new List<WorkspaceItem>();
        foreach (string path in Directory.EnumerateDirectories(directoryPath, "*", SearchOption.TopDirectoryOnly)
            .OrderBy(static value => value, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            DirectoryInfo directory = new(path);
            if (IsIgnoredDirectory(directory.Name) || IsReparsePoint(directory.Attributes))
                continue;
            items.Add(new WorkspaceItem(
                Path.GetRelativePath(rootPath, path).Replace('\\', '/'),
                directory.Name,
                WorkspaceItemKind.Directory,
                null,
                directory.LastWriteTimeUtc));
            if (items.Count >= maxItems)
                return Task.FromResult<IReadOnlyList<WorkspaceItem>>(items);
        }

        foreach (string path in Directory.EnumerateFiles(directoryPath, "*", SearchOption.TopDirectoryOnly)
            .OrderBy(static value => value, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            FileInfo file = new(path);
            items.Add(new WorkspaceItem(
                Path.GetRelativePath(rootPath, path).Replace('\\', '/'),
                file.Name,
                WorkspaceItemKind.File,
                file.Length,
                file.LastWriteTimeUtc));
            if (items.Count >= maxItems)
                break;
        }

        return Task.FromResult<IReadOnlyList<WorkspaceItem>>(items);
    }

    /// <summary>Reads a UTF-8 text file and returns its SHA-256 hash.</summary>
    public async Task<WorkspaceFileSnapshot> ReadTextAsync(
        string rootPath,
        string relativePath,
        long maxBytes = 4 * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxBytes, 0);
        string fullPath = ResolveInside(rootPath, relativePath);
        FileInfo file = new(fullPath);
        if (!file.Exists)
            throw new FileNotFoundException("Workspace file does not exist.", fullPath);
        if (IsReparsePoint(file.Attributes))
            throw new UnauthorizedAccessException("Reparse-point files are not accepted by the workspace boundary.");
        if (file.Length > maxBytes)
            throw new InvalidDataException($"Workspace file exceeds the {maxBytes} byte limit.");

        byte[] bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
        string text = StrictUtf8.GetString(bytes);
        return new WorkspaceFileSnapshot(
            Path.GetRelativePath(rootPath, fullPath).Replace('\\', '/'),
            bytes.LongLength,
            Convert.ToHexString(SHA256.HashData(bytes)),
            text,
            false);
    }

    /// <summary>Writes UTF-8 text only when the optional expected hash still matches.</summary>
    public async Task<WorkspaceFileSnapshot> WriteTextAsync(
        string rootPath,
        string relativePath,
        string content,
        string? expectedSha256 = null,
        long maxBytes = 4 * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        byte[] bytes = StrictUtf8.GetBytes(content);
        if (bytes.LongLength > maxBytes)
            throw new InvalidDataException($"Workspace content exceeds the {maxBytes} byte limit.");

        string fullPath = ResolveInside(rootPath, relativePath);
        if (File.Exists(fullPath))
        {
            FileAttributes attributes = File.GetAttributes(fullPath);
            if (IsReparsePoint(attributes))
                throw new UnauthorizedAccessException("Reparse-point files are not accepted by the workspace boundary.");

            if (expectedSha256 is not null)
            {
                await using FileStream currentStream = File.OpenRead(fullPath);
                string current = Convert.ToHexString(await SHA256.HashDataAsync(
                    currentStream, cancellationToken).ConfigureAwait(false));
                if (!string.Equals(current, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Workspace file changed since the expected hash was read.");
            }
        }

        string? parent = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(parent))
            throw new InvalidOperationException("Workspace file has no parent directory.");
        Directory.CreateDirectory(parent);
        string temporaryPath = fullPath + ".iotmate-tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            await File.WriteAllBytesAsync(temporaryPath, bytes, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }

        return await ReadTextAsync(rootPath, relativePath, maxBytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Finds C# and .NET project descriptors with bounded depth and file count.</summary>
    public IReadOnlyList<WorkspaceProjectInfo> DiscoverProjects(
        string rootPath,
        int maxFiles = 2_000,
        int maxDepth = 8)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxFiles, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxDepth, 0);
        string root = WorkspaceAuthorization.Normalize(rootPath);
        if (!Directory.Exists(root))
            return [];

        var projects = new List<WorkspaceProjectInfo>();
        var pending = new Stack<(string Path, int Depth)>();
        pending.Push((root, 0));
        int visited = 0;
        while (pending.Count > 0 && visited < maxFiles)
        {
            (string directoryPath, int depth) = pending.Pop();
            foreach (string child in Directory.EnumerateDirectories(directoryPath, "*", SearchOption.TopDirectoryOnly))
            {
                DirectoryInfo directory = new(child);
                if (depth < maxDepth && !IsIgnoredDirectory(directory.Name) && !IsReparsePoint(directory.Attributes))
                    pending.Push((child, depth + 1));
            }

            foreach (string path in Directory.EnumerateFiles(directoryPath, "*", SearchOption.TopDirectoryOnly))
            {
                if (visited++ >= maxFiles)
                    break;
                string name = Path.GetFileName(path);
                string extension = Path.GetExtension(name);
                string? type = extension.ToLowerInvariant() switch
                {
                    ".csproj" => "dotnet-csharp",
                    ".sln" or ".slnx" => "dotnet-solution",
                    _ when name.Equals("Directory.Packages.props", StringComparison.OrdinalIgnoreCase) => "nuget-central-package-management",
                    _ => null,
                };
                if (type is not null)
                    projects.Add(new WorkspaceProjectInfo(Path.GetRelativePath(root, path).Replace('\\', '/'), type, null));
            }
        }

        return projects.OrderBy(static item => item.RelativePath, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>Reads bounded .NET project metadata without evaluating MSBuild.</summary>
    public IReadOnlyList<WorkspaceProjectDetails> DiscoverProjectDetails(
        string rootPath,
        int maxFiles = 2_000,
        int maxDepth = 8,
        long maxProjectBytes = 2 * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxProjectBytes, 0);
        string root = WorkspaceAuthorization.Normalize(rootPath);
        IReadOnlyList<WorkspaceProjectInfo> projects = DiscoverProjects(root, maxFiles, maxDepth);
        bool usesCentralPackageManagement = File.Exists(Path.Combine(root, "Directory.Packages.props"));
        var details = new List<WorkspaceProjectDetails>(projects.Count);

        foreach (WorkspaceProjectInfo project in projects)
        {
            if (!project.RelativePath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                details.Add(new WorkspaceProjectDetails(
                    project.RelativePath,
                    project.ProjectType,
                    [],
                    [],
                    usesCentralPackageManagement));
                continue;
            }

            string fullPath = ResolveInside(root, project.RelativePath);
            FileInfo file = new(fullPath);
            if (file.Length > maxProjectBytes)
                throw new InvalidDataException($"Project file exceeds the {maxProjectBytes} byte limit: {project.RelativePath}");

            using FileStream stream = File.OpenRead(fullPath);
            using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = maxProjectBytes,
                IgnoreComments = true,
                IgnoreWhitespace = true,
            });
            XDocument document = XDocument.Load(reader, LoadOptions.None);

            var targetFrameworks = document
                .Descendants()
                .Where(static element => element.Name.LocalName is "TargetFramework" or "TargetFrameworks")
                .SelectMany(static element => SplitPropertyValue(element.Value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var packageReferences = document
                .Descendants()
                .Where(static element => element.Name.LocalName == "PackageReference")
                .Select(element =>
                {
                    string? name = AttributeValue(element, "Include") ?? AttributeValue(element, "Update");
                    string? version = AttributeValue(element, "Version")
                        ?? element.Elements().FirstOrDefault(static child => child.Name.LocalName == "Version")?.Value.Trim();
                    return name is null ? null : new WorkspacePackageReference(
                        name,
                        string.IsNullOrWhiteSpace(version) ? null : version,
                        usesCentralPackageManagement && string.IsNullOrWhiteSpace(version));
                })
                .Where(static reference => reference is not null)
                .Cast<WorkspacePackageReference>()
                .OrderBy(static reference => reference.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            details.Add(new WorkspaceProjectDetails(
                project.RelativePath,
                project.ProjectType,
                targetFrameworks,
                packageReferences,
                usesCentralPackageManagement));
        }

        return details;
    }

    private static string ResolveInside(string rootPath, string relativePath)
    {
        string root = WorkspaceAuthorization.Normalize(rootPath);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException(root);
        if (Path.IsPathRooted(relativePath))
            throw new UnauthorizedAccessException("Workspace paths must be relative.");

        string candidate = WorkspaceAuthorization.Normalize(Path.Combine(root, relativePath));
        WorkspaceGrant grant = new(root, null, DateTimeOffset.MinValue);
        if (!WorkspaceAuthorization.Contains(grant, candidate))
            throw new UnauthorizedAccessException("The requested path is outside the granted workspace.");
        return candidate;
    }

    private static bool IsIgnoredDirectory(string name)
        => IgnoredDirectoryNames.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static bool IsReparsePoint(FileAttributes attributes)
        => (attributes & FileAttributes.ReparsePoint) != 0;

    private static IEnumerable<string> SplitPropertyValue(string value)
        => value.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static item => item.Length > 0);

    private static string? AttributeValue(XElement element, string name)
        => element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == name)?.Value.Trim();
}

/// <summary>
/// Reads branch, revision, status and diff statistics without mutating a repository.
/// </summary>
public sealed class GitWorkspaceDetailsService
{
    /// <summary>Returns bounded Git facts for a workspace.</summary>
    public async Task<GitWorkspaceDetails> InspectAsync(
        string workspacePath,
        string gitExecutablePath = "git.exe",
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset checkedAt = DateTimeOffset.UtcNow;
        if (!Directory.Exists(workspacePath))
            return new GitWorkspaceDetails(workspacePath, null, null, null, [], null, "unavailable", "Workspace does not exist.", checkedAt);

        ProcessResult root = await ProcessRunner.RunAsync(gitExecutablePath, ["rev-parse", "--show-toplevel"], workspacePath, TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
        if (root.ExitCode != 0)
            return new GitWorkspaceDetails(workspacePath, null, null, null, [], null, "unavailable", "The selected directory is not a Git worktree.", checkedAt);

        ProcessResult branch = await ProcessRunner.RunAsync(gitExecutablePath, ["branch", "--show-current"], workspacePath, TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
        ProcessResult revision = await ProcessRunner.RunAsync(gitExecutablePath, ["rev-parse", "HEAD"], workspacePath, TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
        ProcessResult status = await ProcessRunner.RunAsync(gitExecutablePath, ["status", "--porcelain=v1", "--untracked-files=all"], workspacePath, TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
        ProcessResult diff = await ProcessRunner.RunAsync(gitExecutablePath, ["diff", "--stat"], workspacePath, TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
        if (status.ExitCode != 0)
            return new GitWorkspaceDetails(workspacePath, FirstLine(root.StandardOutput), FirstLine(branch.StandardOutput), FirstLine(revision.StandardOutput), [], FirstLine(diff.StandardOutput), "degraded", "Git status could not be read completely.", checkedAt);

        string[] changedPaths = status.StandardOutput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(static line => line.Length > 3 ? line[3..].Trim() : line.Trim())
            .Where(static path => path.Length > 0)
            .Take(2_000)
            .ToArray();
        return new GitWorkspaceDetails(
            workspacePath,
            FirstLine(root.StandardOutput),
            FirstLine(branch.StandardOutput),
            FirstLine(revision.StandardOutput),
            changedPaths,
            diff.StandardOutput.Trim(),
            "ready",
            "Read-only Git inspection completed.",
            checkedAt);
    }

    /// <summary>Reads a bounded working-tree diff without changing the repository.</summary>
    public async Task<WorkspaceGitDiff> DiffAsync(
        string workspacePath,
        string? relativePath = null,
        string gitExecutablePath = "git.exe",
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        if (!Directory.Exists(workspacePath))
            return new WorkspaceGitDiff(workspacePath, relativePath, string.Empty, "unavailable", "Workspace does not exist.", createdAt);

        string? validatedPath = null;
        if (!string.IsNullOrWhiteSpace(relativePath))
        {
            if (Path.IsPathRooted(relativePath))
                return new WorkspaceGitDiff(workspacePath, relativePath, string.Empty, "blocked", "Git diff paths must be relative.", createdAt);
            string fullPath = Path.GetFullPath(Path.Combine(workspacePath, relativePath));
            WorkspaceGrant grant = new(WorkspaceAuthorization.Normalize(workspacePath), null, DateTimeOffset.MinValue);
            if (!WorkspaceAuthorization.Contains(grant, fullPath))
                return new WorkspaceGitDiff(workspacePath, relativePath, string.Empty, "blocked", "The diff path is outside the workspace.", createdAt);
            validatedPath = Path.GetRelativePath(workspacePath, fullPath).Replace('\\', '/');
        }

        var arguments = new List<string> { "diff", "--no-ext-diff", "--unified=3", "--" };
        if (validatedPath is not null)
            arguments.Add(validatedPath);
        ProcessResult result = await ProcessRunner.RunAsync(
            gitExecutablePath,
            arguments,
            workspacePath,
            TimeSpan.FromSeconds(15),
            cancellationToken).ConfigureAwait(false);
        return new WorkspaceGitDiff(
            workspacePath,
            validatedPath,
            result.StandardOutput,
            result.ExitCode == 0 ? "ready" : "unavailable",
            result.ExitCode == 0 ? "Read-only Git diff completed." : "Git diff failed.",
            createdAt);
    }

    /// <summary>Creates a commit plan without staging or committing any path.</summary>
    public async Task<GitCommitPreview> CreateCommitPreviewAsync(
        string workspacePath,
        string message,
        string gitExecutablePath = "git.exe",
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(message) || message.Trim().Length > 200)
            return new GitCommitPreview(workspacePath, message, null, null, [], [], 0, null, "blocked", "Commit message must contain 1 to 200 characters.", createdAt);

        GitSyncPreview preview = await new GitWorkspaceService().PreviewAsync(
            workspacePath,
            gitExecutablePath,
            cancellationToken).ConfigureAwait(false);
        if (preview.State != "ready")
            return new GitCommitPreview(workspacePath, message.Trim(), null, preview.LocalRevision, preview.IncludedPaths, preview.ExcludedPaths, preview.PendingChanges, null, preview.State, preview.Detail, createdAt);

        GitWorkspaceDetails details = await InspectAsync(workspacePath, gitExecutablePath, cancellationToken).ConfigureAwait(false);
        return new GitCommitPreview(
            workspacePath,
            message.Trim(),
            details.Branch,
            details.Revision,
            preview.IncludedPaths,
            preview.ExcludedPaths,
            preview.PendingChanges,
            details.DiffStat,
            "ready",
            "Preview only. No files were staged and no commit was created.",
            createdAt);
    }

    private static string? FirstLine(string value)
        => value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
}
