using System.Text.Json.Serialization;

namespace IoTMate.Contracts;

/// <summary>
/// Describes the result of a bounded integration probe.
/// </summary>
public sealed record IntegrationStatus(
    string Provider,
    string State,
    bool Available,
    string? Version,
    string? Endpoint,
    IReadOnlyList<string> Capabilities,
    string? Detail,
    DateTimeOffset CheckedAt);

/// <summary>
/// Describes a local document that can participate in the knowledge base.
/// </summary>
public sealed record KnowledgeDocument(
    string RelativePath,
    string MimeType,
    long SizeBytes,
    string ContentHash,
    string Text);

/// <summary>
/// Describes a deterministic text chunk sent to the embedding provider.
/// </summary>
public sealed record KnowledgeChunk(
    string Id,
    int Ordinal,
    string Text,
    long StartOffset,
    long EndOffset,
    string TextSha256);

/// <summary>
/// Reports a knowledge-base ingestion attempt.
/// </summary>
public sealed record KnowledgeIngestionResult(
    string State,
    int ProcessedDocuments,
    int EmbeddedChunks,
    IReadOnlyList<string> UnsupportedDocuments,
    string? SonnetDbReceipt,
    string? Detail,
    DateTimeOffset CompletedAt);

/// <summary>
/// Preview of a Git workspace synchronization operation.
/// </summary>
public sealed record GitSyncPreview(
    string WorkspacePath,
    string? LocalRevision,
    string? Remote,
    IReadOnlyList<string> IncludedPaths,
    IReadOnlyList<string> ExcludedPaths,
    int PendingChanges,
    string State,
    string? Detail,
    DateTimeOffset CreatedAt);

/// <summary>
/// OpenAI-compatible embedding request used for a local Tomur runtime.
/// </summary>
public sealed record EmbeddingRequest(
    [property: JsonPropertyName("model")] string? Model,
    [property: JsonPropertyName("input")] string Input,
    [property: JsonPropertyName("encoding_format")] string EncodingFormat = "float");

/// <summary>
/// OpenAI-compatible embedding response returned by Tomur.
/// </summary>
public sealed record EmbeddingResponse(
    [property: JsonPropertyName("model")] string? Model,
    [property: JsonPropertyName("data")] IReadOnlyList<EmbeddingData>? Data);

/// <summary>
/// One embedding item returned by a local provider.
/// </summary>
public sealed record EmbeddingData(
    [property: JsonPropertyName("index")] int? Index,
    [property: JsonPropertyName("embedding")] float[]? Embedding);

/// <summary>
/// Minimal SonnetDB RAG bundle profile.
/// </summary>
public sealed record SonnetDbRagProfile(
    string Id,
    string Provider,
    string Model,
    string Revision,
    int Dimensions,
    string Metric,
    string Normalization,
    IReadOnlyList<string> SupportedModalities,
    SonnetDbEgressPolicy DataEgressPolicy);

/// <summary>
/// SonnetDB content egress policy in a RAG bundle.
/// </summary>
public sealed record SonnetDbEgressPolicy(
    string Mode,
    string? Target,
    bool AuditRequired);

/// <summary>
/// SonnetDB RAG object reference.
/// </summary>
public sealed record SonnetDbObjectReference(
    string Bucket,
    string Key,
    string VersionId);

/// <summary>
/// SonnetDB RAG chunk DTO.
/// </summary>
public sealed record SonnetDbRagChunk(
    string Id,
    int Ordinal,
    string Text,
    long StartOffset,
    long EndOffset,
    string ContentHash);

/// <summary>
/// SonnetDB RAG content manifest DTO.
/// </summary>
public sealed record SonnetDbRagManifest(
    int SchemaVersion,
    string Id,
    SonnetDbObjectReference ObjectRef,
    string ContentHash,
    string MimeType,
    string Modality,
    long SizeBytes,
    string Source,
    string EmbeddingProfileId,
    IReadOnlyList<SonnetDbRagChunk> Chunks);

/// <summary>
/// SonnetDB RAG snapshot DTO.
/// </summary>
public sealed record SonnetDbRagSnapshot(
    int SchemaVersion,
    IReadOnlyList<SonnetDbRagManifest> Manifests);

/// <summary>
/// One precomputed SonnetDB RAG vector.
/// </summary>
public sealed record SonnetDbRagVector(
    string ChunkId,
    string TextSha256,
    float[] Values);

/// <summary>
/// Complete SonnetDB RAG bundle DTO.
/// </summary>
public sealed record SonnetDbRagBundle(
    int SchemaVersion,
    SonnetDbRagProfile Profile,
    SonnetDbRagSnapshot Snapshot,
    IReadOnlyList<SonnetDbRagVector> Vectors);

/// <summary>
/// Source-generated JSON metadata for IoTMate integration contracts.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(EmbeddingRequest))]
[JsonSerializable(typeof(EmbeddingResponse))]
[JsonSerializable(typeof(ClientPreferences))]
[JsonSerializable(typeof(AccountView))]
[JsonSerializable(typeof(AssistantQuery))]
[JsonSerializable(typeof(AssistantReply))]
[JsonSerializable(typeof(DomainChoice))]
[JsonSerializable(typeof(SonnetDbRagBundle))]
[JsonSerializable(typeof(SonnetDbRagProfile))]
[JsonSerializable(typeof(SonnetDbRagSnapshot))]
[JsonSerializable(typeof(SonnetDbRagManifest))]
[JsonSerializable(typeof(SonnetDbRagChunk))]
[JsonSerializable(typeof(SonnetDbRagVector))]
[JsonSerializable(typeof(SonnetDbObjectReference))]
[JsonSerializable(typeof(SonnetDbEgressPolicy))]
public partial class IoTMateJsonContext : JsonSerializerContext;
