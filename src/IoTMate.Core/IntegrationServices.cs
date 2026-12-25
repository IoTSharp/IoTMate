using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IoTMate.Contracts;

namespace IoTMate.Core;

/// <summary>
/// Configuration for local and repository integrations.
/// </summary>
public sealed record IoTMateIntegrationOptions
{
    /// <summary>Tomur loopback base address.</summary>
    public Uri TomurBaseAddress { get; init; } = new("http://127.0.0.1:5137/");

    /// <summary>Absolute path to the Couplet MCP executable.</summary>
    public string? CoupletMcpExecutablePath { get; init; }

    /// <summary>Absolute path to the SonnetDB CLI executable.</summary>
    public string? SonnetDbCliPath { get; init; }

    /// <summary>Local SonnetDB database directory.</summary>
    public string? SonnetDbDatabasePath { get; init; }

    /// <summary>Git executable used for workspace operations.</summary>
    public string GitExecutablePath { get; init; } = "git.exe";

    /// <summary>Reads integration settings without reading credential values.</summary>
    public static IoTMateIntegrationOptions FromEnvironment()
    {
        Uri tomur = new("http://127.0.0.1:5137/");
        string? rawTomur = Environment.GetEnvironmentVariable("IOTMATE_TOMUR_URL");
        if (Uri.TryCreate(rawTomur, UriKind.Absolute, out Uri? configuredTomur)
            && configuredTomur.Scheme is "http" or "https"
            && string.IsNullOrEmpty(configuredTomur.Query)
            && string.IsNullOrEmpty(configuredTomur.Fragment))
        {
            tomur = configuredTomur.AbsoluteUri.EndsWith("/", StringComparison.Ordinal)
                ? configuredTomur
                : new Uri(configuredTomur.AbsoluteUri + "/");
        }

        return new IoTMateIntegrationOptions
        {
            TomurBaseAddress = tomur,
            CoupletMcpExecutablePath = Environment.GetEnvironmentVariable("IOTMATE_COUPLET_MCP"),
            SonnetDbCliPath = Environment.GetEnvironmentVariable("IOTMATE_SONNETDB_CLI"),
            SonnetDbDatabasePath = Environment.GetEnvironmentVariable("IOTMATE_SONNETDB_PATH"),
            GitExecutablePath = Environment.GetEnvironmentVariable("IOTMATE_GIT_PATH") is { Length: > 0 } git
                ? git
                : "git.exe",
        };
    }
}

/// <summary>
/// Performs bounded read-only checks against IoTMate integrations.
/// </summary>
public sealed class IntegrationProbeService
{
    private readonly IoTMateIntegrationOptions _options;

    /// <summary>Creates an integration probe service.</summary>
    public IntegrationProbeService(IoTMateIntegrationOptions? options = null)
    {
        _options = options ?? IoTMateIntegrationOptions.FromEnvironment();
    }

    /// <summary>Checks the local Tomur HTTP compatibility surface.</summary>
    public async Task<IntegrationStatus> CheckTomurAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset checkedAt = DateTimeOffset.UtcNow;
        var capabilities = new List<string>();
        var failures = new List<string>();
        string? version = null;

        using var client = new HttpClient
        {
            BaseAddress = _options.TomurBaseAddress,
            Timeout = TimeSpan.FromSeconds(5),
        };
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");

        try
        {
            using HttpResponseMessage response = await client.GetAsync("health", cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                capabilities.Add("/health");
            else
                failures.Add($"/health returned {(int)response.StatusCode}");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            failures.Add("Tomur loopback is unavailable");
        }

        try
        {
            using HttpResponseMessage response = await client.GetAsync("api/version", cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                using JsonDocument document = await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false),
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                version = ReadString(document.RootElement, "version");
                capabilities.Add("/api/version");
            }
            else
            {
                failures.Add($"/api/version returned {(int)response.StatusCode}");
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            failures.Add("Tomur version response is unavailable");
        }

        foreach (string path in new[] { "v1/models", "api/runtime/status" })
        {
            try
            {
                using HttpResponseMessage response = await client.GetAsync(path, cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                    capabilities.Add("/" + path);
                else
                    failures.Add($"/{path} returned {(int)response.StatusCode}");
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                failures.Add($"/{path} is unavailable");
            }
        }

        bool available = capabilities.Contains("/health", StringComparer.Ordinal)
            && capabilities.Contains("/v1/models", StringComparer.Ordinal);
        string state = available && failures.Count == 0 ? "ready" : available ? "degraded" : "unavailable";
        return new IntegrationStatus(
            "Tomur",
            state,
            available,
            version,
            _options.TomurBaseAddress.AbsoluteUri,
            capabilities,
            failures.Count == 0 ? "Local AI runtime is reachable." : string.Join("; ", failures),
            checkedAt);
    }

    /// <summary>Checks a Couplet MCP server against one explicit workspace.</summary>
    public Task<IntegrationStatus> CheckCoupletAsync(
        string workspacePath,
        string databasePath,
        CancellationToken cancellationToken = default)
        => CoupletMcpClient.CheckAsync(
            _options.CoupletMcpExecutablePath,
            workspacePath,
            databasePath,
            cancellationToken);

    /// <summary>Checks the configured SonnetDB CLI without mutating a database.</summary>
    public async Task<IntegrationStatus> CheckSonnetDbAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset checkedAt = DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(_options.SonnetDbCliPath)
            || !File.Exists(_options.SonnetDbCliPath))
        {
            return new IntegrationStatus(
                "SonnetDB",
                "unavailable",
                false,
                null,
                _options.SonnetDbDatabasePath,
                [],
                "Set IOTMATE_SONNETDB_CLI to the sndb executable to enable local RAG ingestion.",
                checkedAt);
        }

        ProcessResult result = await ProcessRunner.RunAsync(
            _options.SonnetDbCliPath,
            ["--version"],
            workingDirectory: _options.SonnetDbDatabasePath,
            TimeSpan.FromSeconds(5),
            cancellationToken).ConfigureAwait(false);
        bool available = result.ExitCode == 0;
        return new IntegrationStatus(
            "SonnetDB",
            available ? "ready" : "unavailable",
            available,
            FirstLine(result.StandardOutput),
            _options.SonnetDbDatabasePath,
            ["Document", "FullText", "Vector", "Hybrid Search", "RAG generation"],
            available
                ? "The local RAG CLI is available. PDF and DOCX parsing remains tracked by SonnetDB issue #481."
                : "The configured SonnetDB CLI did not return a version.",
            checkedAt);
    }

    private static string? ReadString(JsonElement element, string propertyName)
        => element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? FirstLine(string value)
        => value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
}

/// <summary>
/// Provides the stable Couplet MCP v1 stdio handshake used by IoTMate.
/// </summary>
public static class CoupletMcpClient
{
    /// <summary>Starts Couplet, reads initialize and workspace status, then closes the process.</summary>
    public static async Task<IntegrationStatus> CheckAsync(
        string? executablePath,
        string workspacePath,
        string databasePath,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset checkedAt = DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            return new IntegrationStatus(
                "Couplet",
                "unavailable",
                false,
                null,
                null,
                [],
                "Set IOTMATE_COUPLET_MCP to the Couplet.McpServer executable.",
                checkedAt);
        }

        if (!Directory.Exists(workspacePath) || !Directory.Exists(databasePath))
        {
            return new IntegrationStatus(
                "Couplet",
                "unavailable",
                false,
                null,
                workspacePath,
                [],
                "Couplet requires an existing workspace and database path.",
                checkedAt);
        }

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
            EnableRaisingEvents = true,
        };
        process.StartInfo.ArgumentList.Add("serve");
        process.StartInfo.ArgumentList.Add("--workspace");
        process.StartInfo.ArgumentList.Add(workspacePath);
        process.StartInfo.ArgumentList.Add("--database");
        process.StartInfo.ArgumentList.Add(databasePath);

        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Couplet process did not start.");

            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(10));
            string initialize = "{\"jsonrpc\":\"2.0\",\"id\":\"init\",\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"clientInfo\":{\"name\":\"IoTMate\",\"version\":\"0.1\"},\"capabilities\":{}}}";
            string status = "{\"jsonrpc\":\"2.0\",\"id\":\"status\",\"method\":\"tools/call\",\"params\":{\"name\":\"workspace_status\",\"arguments\":{\"protocol_version\":\"1\",\"budget\":{\"max_items\":1,\"max_tokens\":256,\"max_bytes\":16384,\"deadline_ms\":3000}}}}";

            string initializationResponse = await SendLineAsync(process, initialize, deadline.Token).ConfigureAwait(false);
            string statusResponse = await SendLineAsync(process, status, deadline.Token).ConfigureAwait(false);
            using JsonDocument initialization = JsonDocument.Parse(initializationResponse);
            using JsonDocument statusDocument = JsonDocument.Parse(statusResponse);
            JsonElement root = statusDocument.RootElement;
            bool isError = root.TryGetProperty("result", out JsonElement result)
                && result.TryGetProperty("isError", out JsonElement error)
                && error.ValueKind == JsonValueKind.True;
            if (isError || !root.TryGetProperty("result", out result))
            {
                return new IntegrationStatus(
                    "Couplet",
                    "degraded",
                    false,
                    null,
                    workspacePath,
                    [],
                    "Couplet MCP returned a capability or index error.",
                    checkedAt);
            }

            string? workspaceId = null;
            if (initialization.RootElement.TryGetProperty("result", out JsonElement initResult)
                && initResult.TryGetProperty("couplet", out JsonElement couplet)
                && couplet.TryGetProperty("binding", out JsonElement binding))
            {
                workspaceId = ReadString(binding, "workspace_id");
            }

            return new IntegrationStatus(
                "Couplet",
                "ready",
                true,
                workspaceId,
                workspacePath,
                ["workspace_status", "code_search", "symbol_get", "stdio MCP v1"],
                "Couplet returned a workspace status response from the bound index.",
                checkedAt);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or JsonException or OperationCanceledException)
        {
            return new IntegrationStatus(
                "Couplet",
                "unavailable",
                false,
                null,
                workspacePath,
                [],
                "Couplet MCP handshake failed within the bounded probe window.",
                checkedAt);
        }
        finally
        {
            try
            {
                if (!process.HasExited)
                {
                    process.StandardInput.Close();
                    if (!process.WaitForExit(1000))
                        process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    private static async Task<string> SendLineAsync(Process process, string request, CancellationToken cancellationToken)
    {
        await process.StandardInput.WriteLineAsync(request).ConfigureAwait(false);
        await process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
        return await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new EndOfStreamException("Couplet MCP closed stdout before replying.");
    }

    private static string? ReadString(JsonElement element, string propertyName)
        => element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

/// <summary>
/// Reads text documents and reports binary document gaps before ingestion.
/// </summary>
public sealed class KnowledgeDocumentCatalog
{
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md",
        ".markdown",
        ".txt",
    };

    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf",
        ".doc",
        ".docx",
    };

    /// <summary>Scans a bounded directory tree for supported text files and known document gaps.</summary>
    public async Task<(IReadOnlyList<KnowledgeDocument> Documents, IReadOnlyList<string> Unsupported)>
        ScanAsync(string rootPath, int maxFiles = 10_000, long maxBytesPerFile = 4 * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxFiles, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxBytesPerFile, 0);
        if (!Directory.Exists(rootPath))
            throw new DirectoryNotFoundException(rootPath);

        var documents = new List<KnowledgeDocument>();
        var unsupported = new List<string>();
        var pending = new Stack<string>();
        pending.Push(Path.GetFullPath(rootPath));
        int visited = 0;
        var utf8 = new UTF8Encoding(false, true);

        while (pending.Count > 0 && visited < maxFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string directory = pending.Pop();
            foreach (string childDirectory in Directory.EnumerateDirectories(directory).OrderBy(static path => path, StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((File.GetAttributes(childDirectory) & FileAttributes.ReparsePoint) == 0)
                    pending.Push(childDirectory);
            }

            foreach (string path in Directory.EnumerateFiles(directory).OrderBy(static path => path, StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                string extension = Path.GetExtension(path);
                if (DocumentExtensions.Contains(extension))
                {
                    unsupported.Add(Path.GetRelativePath(rootPath, path));
                    visited++;
                    continue;
                }

                if (!TextExtensions.Contains(extension))
                    continue;
                if (visited++ >= maxFiles)
                    break;

                FileInfo info = new(path);
                if (info.Length > maxBytesPerFile)
                    throw new InvalidDataException($"Document exceeds the {maxBytesPerFile} byte limit: {path}");
                byte[] bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
                string text = utf8.GetString(bytes);
                documents.Add(new KnowledgeDocument(
                    Path.GetRelativePath(rootPath, path).Replace('\\', '/'),
                    extension.Equals(".md", StringComparison.OrdinalIgnoreCase)
                        || extension.Equals(".markdown", StringComparison.OrdinalIgnoreCase)
                        ? "text/markdown"
                        : "text/plain",
                    info.Length,
                    Convert.ToHexString(SHA256.HashData(bytes)),
                    text));
            }
        }

        return (documents, unsupported);
    }

    /// <summary>Creates deterministic chunks for a text document.</summary>
    public static IReadOnlyList<KnowledgeChunk> Chunk(KnowledgeDocument document, int maxCharacters = 800, int overlapCharacters = 100)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (maxCharacters < 2 || overlapCharacters < 0 || overlapCharacters >= maxCharacters)
            throw new ArgumentOutOfRangeException(nameof(maxCharacters));

        var chunks = new List<KnowledgeChunk>();
        int start = 0;
        while (start < document.Text.Length)
        {
            int end = Math.Min(document.Text.Length, start + maxCharacters);
            if (end < document.Text.Length)
            {
                int boundary = document.Text.LastIndexOfAny(['\n', ' ', '\t'], end - 1, end - start);
                if (boundary > start + maxCharacters / 2)
                    end = boundary + 1;
            }
            while (end > start && char.IsWhiteSpace(document.Text[end - 1]))
                end--;
            if (end <= start)
                break;

            string text = document.Text[start..end];
            string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            string id = $"{document.RelativePath}:{chunks.Count}:{hash[..16]}";
            chunks.Add(new KnowledgeChunk(id, chunks.Count, text, start, end, hash));
            if (end == document.Text.Length)
                break;
            start = Math.Max(end - overlapCharacters, start + 1);
            while (start < document.Text.Length && char.IsWhiteSpace(document.Text[start]))
                start++;
        }

        return chunks;
    }
}

/// <summary>
/// Builds a text-only RAG bundle with local Tomur embeddings and invokes SonnetDB's CLI.
/// </summary>
public sealed class KnowledgeIngestionService
{
    private readonly KnowledgeDocumentCatalog _catalog;

    /// <summary>Creates a knowledge ingestion service.</summary>
    public KnowledgeIngestionService(KnowledgeDocumentCatalog? catalog = null)
    {
        _catalog = catalog ?? new KnowledgeDocumentCatalog();
    }

    /// <summary>Ingests supported text files and blocks PDF/DOCX until SonnetDB issue #481 is available.</summary>
    public async Task<KnowledgeIngestionResult> IngestAsync(
        string rootPath,
        string databasePath,
        string sonnetDbCliPath,
        Uri tomurBaseAddress,
        string streamName = "iotmate-knowledge",
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset completedAt = DateTimeOffset.UtcNow;
        if (!File.Exists(sonnetDbCliPath))
            return Failed("SonnetDB CLI does not exist.", completedAt);
        if (!Directory.Exists(databasePath))
            return Failed("SonnetDB database directory does not exist.", completedAt);

        var scan = await _catalog.ScanAsync(rootPath, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (scan.Unsupported.Count > 0)
        {
            return new KnowledgeIngestionResult(
                "blocked",
                scan.Documents.Count,
                0,
                scan.Unsupported,
                null,
                "PDF, DOC and DOCX parsing is pending SonnetDB issue #481. No generation was written.",
                completedAt);
        }
        if (scan.Documents.Count == 0)
            return Failed("No supported Markdown or text documents were found.", completedAt);

        using var client = new HttpClient
        {
            BaseAddress = tomurBaseAddress,
            Timeout = TimeSpan.FromSeconds(60),
        };
        var manifests = new List<SonnetDbRagManifest>();
        var vectors = new List<SonnetDbRagVector>();
        string? model = null;
        int dimensions = 0;

        foreach (KnowledgeDocument document in scan.Documents)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<KnowledgeChunk> chunks = KnowledgeDocumentCatalog.Chunk(document);
            var ragChunks = new List<SonnetDbRagChunk>(chunks.Count);
            foreach (KnowledgeChunk chunk in chunks)
            {
                EmbeddingResponse embedding = await EmbedAsync(client, chunk.Text, cancellationToken).ConfigureAwait(false);
                EmbeddingData item = embedding.Data?.SingleOrDefault()
                    ?? throw new InvalidDataException("Tomur returned no embedding item.");
                if (item.Embedding is not { Length: > 0 } values || item.Index is not 0)
                    throw new InvalidDataException("Tomur returned an invalid embedding response.");
                model ??= embedding.Model ?? "tomur-local";
                dimensions = dimensions == 0 ? values.Length : dimensions;
                if (values.Length != dimensions || values.Any(static value => !float.IsFinite(value)))
                    throw new InvalidDataException("Tomur returned inconsistent embedding dimensions.");

                ragChunks.Add(new SonnetDbRagChunk(
                    chunk.Id,
                    chunk.Ordinal,
                    chunk.Text,
                    chunk.StartOffset,
                    chunk.EndOffset,
                    chunk.TextSha256));
                vectors.Add(new SonnetDbRagVector(chunk.Id, chunk.TextSha256, values));
            }

            manifests.Add(new SonnetDbRagManifest(
                1,
                document.RelativePath,
                new SonnetDbObjectReference("local-files", document.RelativePath, document.ContentHash),
                document.ContentHash,
                document.MimeType,
                "Document",
                document.SizeBytes,
                document.RelativePath,
                $"tomur-local:{model ?? "unknown"}:{dimensions}",
                ragChunks));
        }

        string profileId = $"tomur-local:{model ?? "unknown"}:{dimensions}";
        var bundle = new SonnetDbRagBundle(
            1,
            new SonnetDbRagProfile(
                profileId,
                "tomur-local",
                model ?? "unknown",
                "runtime",
                dimensions,
                "Cosine",
                "None",
                ["Text", "Document"],
                new SonnetDbEgressPolicy("LocalOnly", null, false)),
            new SonnetDbRagSnapshot(1, manifests),
            vectors);

        string bundlePath = Path.Combine(Path.GetTempPath(), $"iotmate-rag-{Guid.NewGuid():N}.json");
        try
        {
            string json = JsonSerializer.Serialize(bundle, IoTMateJsonContext.Default.SonnetDbRagBundle);
            await File.WriteAllTextAsync(bundlePath, json, new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
            ProcessResult result = await ProcessRunner.RunAsync(
                sonnetDbCliPath,
                ["rag", "ingest", "--input", bundlePath, "--path", databasePath, "--stream", streamName, "--replace-snapshot", "--timeout", "120"],
                databasePath,
                TimeSpan.FromMinutes(3),
                cancellationToken).ConfigureAwait(false);
            return new KnowledgeIngestionResult(
                result.ExitCode == 0 ? "published" : "failed",
                scan.Documents.Count,
                vectors.Count,
                [],
                FirstLine(result.StandardOutput),
                result.ExitCode == 0 ? "SonnetDB published a complete local RAG generation." : "SonnetDB rejected the RAG bundle.",
                DateTimeOffset.UtcNow);
        }
        finally
        {
            try
            {
                if (File.Exists(bundlePath))
                    File.Delete(bundlePath);
            }
            catch (IOException)
            {
            }
        }
    }

    private static async Task<EmbeddingResponse> EmbedAsync(HttpClient client, string text, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/embeddings")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new EmbeddingRequest(null, text), IoTMateJsonContext.Default.EmbeddingRequest),
                Encoding.UTF8,
                "application/json"),
        };
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonSerializer.DeserializeAsync(stream, IoTMateJsonContext.Default.EmbeddingResponse, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Tomur returned an empty embedding response.");
    }

    private static KnowledgeIngestionResult Failed(string detail, DateTimeOffset completedAt)
        => new("unavailable", 0, 0, [], null, detail, completedAt);

    private static string? FirstLine(string value)
        => value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
}

/// <summary>
/// Provides a safe, read-only Git preview for a workspace.
/// </summary>
public sealed class GitWorkspaceService
{
    private static readonly string[] SensitiveNames = [".env", ".env.local", "id_rsa", "id_ed25519"];
    private static readonly string[] SensitiveExtensions = [".key", ".pem", ".p12", ".pfx"];

    /// <summary>Reads Git status, local revision and remote without changing the repository.</summary>
    public async Task<GitSyncPreview> PreviewAsync(
        string workspacePath,
        string gitExecutablePath = "git.exe",
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        if (!Directory.Exists(workspacePath))
            return new GitSyncPreview(workspacePath, null, null, [], [], 0, "unavailable", "Workspace does not exist.", createdAt);

        ProcessResult status = await ProcessRunner.RunAsync(
            gitExecutablePath,
            ["status", "--porcelain=v1", "--untracked-files=all"],
            workspacePath,
            TimeSpan.FromSeconds(10),
            cancellationToken).ConfigureAwait(false);
        if (status.ExitCode != 0)
            return new GitSyncPreview(workspacePath, null, null, [], [], 0, "unavailable", "Git status failed.", createdAt);

        ProcessResult revision = await ProcessRunner.RunAsync(
            gitExecutablePath,
            ["rev-parse", "HEAD"],
            workspacePath,
            TimeSpan.FromSeconds(5),
            cancellationToken).ConfigureAwait(false);
        ProcessResult remote = await ProcessRunner.RunAsync(
            gitExecutablePath,
            ["remote", "get-url", "origin"],
            workspacePath,
            TimeSpan.FromSeconds(5),
            cancellationToken).ConfigureAwait(false);

        var included = new List<string>();
        var excluded = new List<string>();
        foreach (string line in status.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string path = line.Length > 3 ? line[3..].Trim() : line.Trim();
            if (IsExcluded(path))
                excluded.Add(path);
            else
                included.Add(path);
        }

        return new GitSyncPreview(
            workspacePath,
            FirstLine(revision.StandardOutput),
            FirstLine(remote.StandardOutput),
            included,
            excluded,
            included.Count,
            "ready",
            "Preview only. Push and fetch remain explicit user actions.",
            createdAt);
    }

    private static bool IsExcluded(string path)
    {
        string normalized = path.Replace('\\', '/');
        string fileName = Path.GetFileName(normalized);
        string extension = Path.GetExtension(fileName);
        return normalized.StartsWith(".git/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/artifacts/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/logs/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/models/", StringComparison.OrdinalIgnoreCase)
            || SensitiveNames.Contains(fileName, StringComparer.OrdinalIgnoreCase)
            || SensitiveExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    private static string? FirstLine(string value)
        => value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
}

internal sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);

internal static class ProcessRunner
{
    internal static async Task<ProcessResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        string? workingDirectory,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                UseShellExecute = false,
                RedirectStandardInput = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory) ? Environment.CurrentDirectory : workingDirectory,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };
        foreach (string argument in arguments)
            process.StartInfo.ArgumentList.Add(argument);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            if (!process.Start())
                throw new InvalidOperationException($"Could not start {executablePath}.");
            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(deadline.Token);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
            string stdout = await stdoutTask.ConfigureAwait(false);
            string stderr = await stderrTask.ConfigureAwait(false);
            return new ProcessResult(process.ExitCode, Limit(stdout), Limit(stderr));
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
            throw;
        }
    }

    private static string Limit(string value)
        => value.Length <= 32_768 ? value : value[..32_768];
}
