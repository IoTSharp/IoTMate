namespace IoTMate.OnlineApi.Data;

public sealed class PoseLibraryItem
{
    public string Id { get; set; } = string.Empty;
    public string GroupId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Series { get; set; } = string.Empty;
    public string Angle { get; set; } = string.Empty;
    public string OriginalTitle { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string OriginalUrl { get; set; } = string.Empty;
    public string PreviewUrl { get; set; } = string.Empty;
    public string SourceSha256 { get; set; } = string.Empty;
    public string UsageTerms { get; set; } = string.Empty;
    public string ReferenceSha256 { get; set; } = string.Empty;
    public string ImportedAt { get; set; } = string.Empty;
}

// Original third-party bytes are model inputs, never a browser download endpoint.
public sealed class PoseReferenceImage
{
    public string Id { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public byte[] Data { get; set; } = [];
}
