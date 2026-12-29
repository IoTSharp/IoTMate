using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using IoTMate.Contracts;
using SonnetDB.Engine;
using SonnetDB.SemanticContent;

namespace IoTMate.Portal.Platform;

internal sealed class KnowledgeIndex : IDisposable
{
    private const string StreamName = "iotmate-approved";
    private readonly Lazy<Tsdb> _db;
    private readonly EmbeddingProfile _profile;
    private readonly HttpClient? _tomur;
    private readonly SonnetDbKnowledgeGateway _sonnetDb;

    public KnowledgeIndex(PlatformStore store, IConfiguration config, IHttpClientFactory clients)
    {
        _db = new(() => Tsdb.Open(new TsdbOptions { RootDirectory = Path.Combine(store.Root, "sonnetdb") }));
        _sonnetDb = new(store, clients, config);
        if (config["Platform:TomurModel"] is { Length: > 0 } model)
        {
            var url = new Uri(config["Platform:TomurUrl"] ?? "http://127.0.0.1:5137/");
            if (!url.IsLoopback || url.Scheme is not ("http" or "https") ||
                !int.TryParse(config["Platform:Dimensions"], out int dims) || dims is < 1 or > 4096)
                throw new InvalidOperationException("请配置本机 Tomur 地址和向量维数。");
            _tomur = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
                { BaseAddress = url, Timeout = TimeSpan.FromSeconds(10) };
            _profile = new($"tomur-{model}-{dims}", "tomur", model, "1", dims,
                supportedModalities: [SemanticContentModality.Text]);
        }
        else
        {
            _profile = new("iotmate-char-v1", "local", "char-ngram", "1", 512,
                supportedModalities: [SemanticContentModality.Text]);
        }
    }

    private static SemanticContentManifest Manifest(Entry entry, CancellationToken ct)
    {
        var text = entry.Title + "\n" + entry.Text;
        var chunks = RagTextChunker.Chunk(entry.Id, text,
            new RagTextChunkingOptions { MaxCharacters = 760, OverlapCharacters = 72, MaxChunks = 256 }, ct);
        return new(entry.Id, new("iotmate", entry.Id, chunks.ContentHash), chunks.ContentHash,
            "text/plain", SemanticContentModality.Text, Encoding.UTF8.GetByteCount(text))
            { Text = text, Chunks = chunks.Chunks };
    }

    internal async Task Publish(Entry[] all, CancellationToken ct)
    {
        if (_sonnetDb.Enabled)
        {
            await _sonnetDb.PublishAsync(all, ct);
            return;
        }
        var manifests = all.Where(Eligible).Select(x => Manifest(x, ct)).ToArray();
        if (manifests.Sum(x => x.Chunks.Count) > 1600) throw new PlatformException("分块过多，请缩小本批知识范围。");
        var writer = new RagIngestionWriter(_db.Value, StreamName, _profile,
            new() { MaxDuration = TimeSpan.FromSeconds(80), MaxEmbeddingAttempts = 1 });
        // This is a private stream. A failed prior publication is superseded by this entire snapshot.
        await writer.DiscardPendingAsync(ct);
        await writer.WriteAsync(new(manifests), (chunk, token) => Embed(chunk.Text, token), ct);
    }

    internal static bool Eligible(Entry entry) => entry.State == "approved" && entry.Visibility is "public" or "private";

    internal async Task<IReadOnlyList<KnowledgeHit>> Search(Entry[] allowed, string query, CancellationToken ct)
    {
        if (allowed.Length == 0) return [];
        if (_sonnetDb.Enabled)
            return await _sonnetDb.SearchAsync(allowed, query, ct);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in allowed)
        {
            // SonnetDB 5.3 Document IDs are length-prefixed content ID + chunk ID, hashed as uppercase hex.
            foreach (var chunk in Manifest(entry, ct).Chunks)
            {
                var value = string.Create(CultureInfo.InvariantCulture, $"{entry.Id.Length}:{entry.Id}{chunk.Id}");
                ids.Add(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))));
            }
        }
        var vector = await Embed(query, ct);
        var hits = await new RagGenerationSearch(_db.Value, StreamName, _profile).SearchAsync(query, vector,
            new() { TopK = 6, MaxDuration = TimeSpan.FromSeconds(6), MaxScannedDocuments = 2000,
                MaxScannedJsonCharacters = 64 * 1024 * 1024, DeduplicateByContent = true },
            allowedDocumentIds: ids, cancellationToken: ct);
        return hits.Where(hit => ids.Contains(hit.Id) && allowed.Any(x => x.Id == hit.ContentId))
            .Select(hit => new KnowledgeHit(hit.ContentId,
                allowed.Single(item => item.Id == hit.ContentId).Kind, hit.Text, hit.Score)).ToArray();
    }

    private async ValueTask<float[]> Embed(string text, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_tomur != null)
        {
            using var result = await _tomur.PostAsJsonAsync("v1/embeddings", new(_profile.Model, text),
                IoTMateJsonContext.Default.EmbeddingRequest, ct);
            result.EnsureSuccessStatusCode();
            var response = await result.Content.ReadFromJsonAsync(IoTMateJsonContext.Default.EmbeddingResponse, ct);
            var values = response?.Data?.SingleOrDefault()?.Embedding;
            if (values == null || values.Length != _profile.Dimensions || values.Any(x => !float.IsFinite(x)))
                throw new InvalidDataException("Tomur 向量无效。");
            return values;
        }
        // Offline lexical baseline: normalized unigram and bigram frequencies, no outbound calls.
        var counts = new float[_profile.Dimensions];
        int previous = -1;
        foreach (var rune in text.ToLowerInvariant().EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune)) { previous = -1; continue; }
            counts[rune.Value % 256] += 0.5f;
            if (previous >= 0) counts[256 + ((previous * 31 + rune.Value) & 255)]++;
            previous = rune.Value;
        }
        float norm = MathF.Sqrt(counts.Sum(x => x * x));
        if (norm == 0) throw new PlatformException("请输入有效内容。");
        for (int i = 0; i < counts.Length; i++) counts[i] /= norm;
        return counts;
    }

    public void Dispose()
    {
        if (_db.IsValueCreated) _db.Value.Dispose();
        _tomur?.Dispose();
    }
}

internal sealed record KnowledgeHit(string EntryId, string Kind, string Text, double Score);
