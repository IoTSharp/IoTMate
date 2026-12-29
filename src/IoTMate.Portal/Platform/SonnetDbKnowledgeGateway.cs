using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace IoTMate.Portal.Platform;

internal sealed class SonnetDbKnowledgeGateway(
    PlatformStore store,
    IHttpClientFactory clients,
    IConfiguration configuration)
{
    private readonly Uri? _origin = Uri.TryCreate(configuration["Platform:SonnetDbUrl"], UriKind.Absolute, out var origin)
        && origin.Scheme is "http" or "https" && origin.UserInfo.Length == 0 ? origin : null;
    private readonly string? _token = configuration["Platform:SonnetDbToken"];
    private readonly string _root = Path.GetFullPath(configuration["Platform:SonnetDbDocsRoot"]
        ?? Path.Combine(store.Root, "sonnetdb-docs"));

    internal bool Enabled => _origin is not null && !string.IsNullOrWhiteSpace(configuration["Platform:SonnetDbDocsRoot"]);

    internal async Task PublishAsync(IReadOnlyList<Entry> entries, CancellationToken ct)
    {
        if (!Enabled)
            return;
        ResetRoot();
        foreach (Entry entry in entries.Where(KnowledgeIndex.Eligible))
        {
            string extension = Path.GetExtension(entry.Filename ?? string.Empty);
            if (extension.Length is 0 or > 12 || extension.Any(char.IsControl))
                extension = ".md";
            string path = Path.Combine(_root, entry.Id + "-" + entry.Version + extension);
            byte[]? attachment = store.ReadAttachment(entry);
            byte[] bytes = attachment ?? Encoding.UTF8.GetBytes($"# {entry.Title}\n\n{entry.Text}\n");
            await File.WriteAllBytesAsync(path, bytes, ct).ConfigureAwait(false);
        }

        using var request = Create(HttpMethod.Post, "/v1/copilot/docs/ingest");
        request.Content = JsonContent.Create(new SonnetDbIngestRequest([_root], true, false),
            PlatformJson.Default.SonnetDbIngestRequest);
        using var response = await clients.CreateClient("sonnetdb").SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new PlatformException("SonnetDB 文档摄取未完成，资料索引没有更新。", 503);
    }

    internal async Task<IReadOnlyList<KnowledgeHit>> SearchAsync(
        IReadOnlyList<Entry> allowed,
        string query,
        CancellationToken ct)
    {
        if (!Enabled || allowed.Count == 0)
            return [];
        using var request = Create(HttpMethod.Post, "/v1/copilot/docs/search");
        request.Content = JsonContent.Create(new SonnetDbSearchRequest(query, Math.Min(8, allowed.Count * 2)),
            PlatformJson.Default.SonnetDbSearchRequest);
        using var response = await clients.CreateClient("sonnetdb").SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new PlatformException("SonnetDB 文档检索未完成。", 503);
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty("hits", out JsonElement hits) || hits.ValueKind != JsonValueKind.Array)
            return [];
        var result = new List<KnowledgeHit>();
        foreach (JsonElement hit in hits.EnumerateArray())
        {
            string source = hit.TryGetProperty("source", out var sourceValue) ? sourceValue.GetString() ?? "" : "";
            Entry? entry = allowed.FirstOrDefault(item => source.Contains(item.Id, StringComparison.Ordinal));
            if (entry is null)
                continue;
            string content = hit.TryGetProperty("content", out var contentValue) ? contentValue.GetString() ?? "" : "";
            if (content.Length == 0)
                continue;
            double score = hit.TryGetProperty("score", out var scoreValue) && scoreValue.TryGetDouble(out var parsed)
                ? parsed : 0;
            result.Add(new(entry.Id, entry.Kind, content, score));
        }
        return result;
    }

    private HttpRequestMessage Create(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, new Uri(_origin!, path));
        if (!string.IsNullOrWhiteSpace(_token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        return request;
    }

    private void ResetRoot()
    {
        Directory.CreateDirectory(_root);
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Take(10_000))
            File.Delete(file);
        foreach (string directory in Directory.EnumerateDirectories(_root, "*", SearchOption.AllDirectories)
                     .OrderByDescending(static path => path.Length).Take(10_000))
            Directory.Delete(directory, recursive: false);
    }
}
