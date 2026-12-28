using System.Diagnostics;
using System.Text;
using IoTMate.Contracts;
using IoTMate.Core;
using Xunit;

namespace IoTMate.Core.Tests;

public sealed class ClientFoundationTests
{
    [Fact]
    public void ClientPathResolver_ForRoot_UsesSeparateLocalDirectories()
    {
        ClientPaths paths = ClientPathResolver.ForRoot(Path.Combine(Path.GetTempPath(), "iotmate-path-test"));

        Assert.EndsWith(Path.Combine("iotmate-path-test", "config"), paths.ConfigDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Path.Combine("iotmate-path-test", "data"), paths.DataDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Path.Combine("iotmate-path-test", "cache"), paths.CacheDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("preferences.json", paths.PreferencesFile, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PreferencesStore_RoundTripsNonSensitiveSettings()
    {
        string root = CreateTempDirectory();
        try
        {
            var store = new ClientPreferencesStore(ClientPathResolver.ForRoot(root));
            ClientPreferences expected = new()
            {
                WorkspacePath = root,
                ActiveSection = "settings",
                MinimizeToTray = true,
                NotificationsEnabled = false,
                WorkspaceBookmark = "bookmark-id",
            };

            store.Save(expected);

            Assert.Equal(expected, store.Load());
            Assert.True(File.Exists(store.Paths.PreferencesFile));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void WorkspaceAuthorization_RejectsPathEscape()
    {
        string root = CreateTempDirectory();
        try
        {
            WorkspaceGrant? grant = WorkspaceAuthorization.CreateGrant(root);
            Assert.NotNull(grant);
            Assert.True(WorkspaceAuthorization.Contains(grant!, Path.Combine(root, "src", "Program.cs")));
            Assert.False(WorkspaceAuthorization.Contains(grant!, Path.Combine(root, "..", "outside.txt")));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task WorkspaceService_ReadsAndWritesWithExpectedHash()
    {
        string root = CreateTempDirectory();
        try
        {
            string file = Path.Combine(root, "notes.txt");
            await File.WriteAllTextAsync(file, "before");
            var service = new WorkspaceService();

            WorkspaceFileSnapshot first = await service.ReadTextAsync(root, "notes.txt");
            WorkspaceFileSnapshot second = await service.WriteTextAsync(root, "notes.txt", "after", first.Sha256);

            Assert.Equal("before", first.Text);
            Assert.Equal("after", second.Text);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.WriteTextAsync(root, "notes.txt", "blocked", first.Sha256));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void WorkspaceService_ReportsTargetFrameworksAndPackagesWithoutEvaluatingProject()
    {
        string root = CreateTempDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(root, "Directory.Packages.props"),
                "<Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup></Project>");
            File.WriteAllText(
                Path.Combine(root, "Demo.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFrameworks>net10.0;netstandard2.0</TargetFrameworks></PropertyGroup><ItemGroup><PackageReference Include=\"Example.Package\" /><PackageReference Include=\"Pinned.Package\" Version=\"1.2.3\" /></ItemGroup></Project>");
            var service = new WorkspaceService();

            IReadOnlyList<WorkspaceProjectDetails> details = service.DiscoverProjectDetails(root);
            WorkspaceProjectDetails project = Assert.Single(details, item => item.RelativePath == "Demo.csproj");

            Assert.Equal(["net10.0", "netstandard2.0"], project.TargetFrameworks);
            Assert.Contains(project.PackageReferences, package => package.Name == "Example.Package" && package.VersionFromCentralManagement);
            Assert.Contains(project.PackageReferences, package => package.Name == "Pinned.Package" && package.Version == "1.2.3");
            Assert.True(project.UsesCentralPackageManagement);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task GitWorkspaceDetailsService_ReturnsBlockedDiffForPathEscape()
    {
        string root = CreateTempDirectory();
        try
        {
            var service = new GitWorkspaceDetailsService();

            WorkspaceGitDiff diff = await service.DiffAsync(root, "..\\outside.txt");

            Assert.Equal("blocked", diff.State);
            Assert.Contains("outside", diff.Detail, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task GitWorkspaceDetailsService_ReadsDiffAndCommitPreviewWithoutCommitting()
    {
        string root = CreateTempDirectory();
        try
        {
            await RunGitAsync(root, "init");
            await RunGitAsync(root, "config", "user.name", "IoTMate Test");
            await RunGitAsync(root, "config", "user.email", "iotmate-test@example.invalid");
            await File.WriteAllTextAsync(Path.Combine(root, "notes.txt"), "before\n");
            await RunGitAsync(root, "add", "notes.txt");
            await RunGitAsync(root, "commit", "-m", "initial");
            string headBefore = (await RunGitAsync(root, "rev-parse", "HEAD")).StandardOutput.Trim();
            await File.WriteAllTextAsync(Path.Combine(root, "notes.txt"), "after\n");

            var service = new GitWorkspaceDetailsService();
            WorkspaceGitDiff diff = await service.DiffAsync(root, "notes.txt");
            GitCommitPreview preview = await service.CreateCommitPreviewAsync(root, "update notes");
            string headAfter = (await RunGitAsync(root, "rev-parse", "HEAD")).StandardOutput.Trim();

            Assert.Equal("ready", diff.State);
            Assert.Contains("before", diff.Patch, StringComparison.Ordinal);
            Assert.Contains("after", diff.Patch, StringComparison.Ordinal);
            Assert.Equal("ready", preview.State);
            Assert.Contains("notes.txt", preview.IncludedPaths);
            Assert.Equal(headBefore, headAfter);
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void WorkspaceTaskService_CSharpScriptIsExplicitlyBlocked()
    {
        var service = new WorkspaceTaskService();

        WorkspaceTaskReceipt receipt = service.CSharpScriptBlocked("C:\\workspace", "scripts/run.csx");

        Assert.Equal(WorkspaceTaskKind.CSharpScript, receipt.Kind);
        Assert.Equal(WorkspaceTaskState.Blocked, receipt.State);
        Assert.Contains("blocked", receipt.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WorkspaceTaskService_DiagnosticReturnsBoundedReceipt()
    {
        var service = new WorkspaceTaskService();

        WorkspaceTaskReceipt receipt = await service.DiagnosticAsync(AppContext.BaseDirectory, TimeSpan.FromSeconds(30));

        Assert.Equal(WorkspaceTaskKind.Diagnostic, receipt.Kind);
        Assert.Equal(WorkspaceTaskState.Succeeded, receipt.State);
        Assert.Equal(0, receipt.ExitCode);
        Assert.Contains("SDK", receipt.StandardOutput, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WorkspaceService_ListsAndRecognizesDotnetProjects()
    {
        string root = CreateTempDirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "src"));
            File.WriteAllText(Path.Combine(root, "src", "Demo.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(root, "Directory.Packages.props"), "<Project />");
            File.WriteAllText(Path.Combine(root, "README.md"), "hello");
            var service = new WorkspaceService();

            IReadOnlyList<WorkspaceItem> items = await service.ListAsync(root);
            IReadOnlyList<WorkspaceProjectInfo> projects = service.DiscoverProjects(root);

            Assert.Contains(items, item => item.RelativePath == "src" && item.Kind == WorkspaceItemKind.Directory);
            Assert.Contains(projects, project => project.RelativePath == "src/Demo.csproj");
            Assert.Contains(projects, project => project.ProjectType == "nuget-central-package-management");
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void ClientPlatformMatrix_ReportsCurrentProcess()
    {
        ClientPlatformInfo platform = ClientPlatformMatrix.Current;

        Assert.False(string.IsNullOrWhiteSpace(platform.OperatingSystem));
        Assert.False(string.IsNullOrWhiteSpace(platform.Architecture));
        Assert.True(platform.NativeWindow);
        Assert.True(platform.FolderPicker);
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "iotmate-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteDirectory(string path)
    {
        if (!Directory.Exists(path))
            return;

        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (UnauthorizedAccessException)
        {
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }
                catch (IOException)
                {
                }
            }

            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }

    private static async Task<GitProcessResult> RunGitAsync(string workingDirectory, params string[] arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "git.exe",
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };
        foreach (string argument in arguments)
            process.StartInfo.ArgumentList.Add(argument);

        if (!process.Start())
            throw new InvalidOperationException("Could not start git.exe.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            GitProcessResult result = new(process.ExitCode, await stdout, await stderr);
            if (result.ExitCode != 0)
                throw new InvalidOperationException($"git.exe exited with {result.ExitCode}: {result.StandardError}");
            return result;
        }
        catch
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private sealed record GitProcessResult(int ExitCode, string StandardOutput, string StandardError);
}
