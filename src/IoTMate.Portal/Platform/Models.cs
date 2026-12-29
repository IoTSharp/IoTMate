using System.Text.Json.Serialization;
using IoTMate.Contracts;

namespace IoTMate.Portal.Platform;

internal sealed record Member(string Id, string Email, string? Hash, long? Subject, string Role, bool Enabled, string Domain,
    int Version = 1)
{
    internal MemberProfile Profile => new(Id, Email, Role, Enabled, Domain, Subject != null);
}

internal sealed record Login(string Email, string Password);
internal sealed record PasswordUpdate(string Password);
internal sealed record UserChange(string Role, bool Enabled, int Version);
internal sealed record UserRow(MemberProfile User, int Version);
internal sealed record RemoteMember(long Subject, string Email);
internal sealed record ContextRequest(RemoteMember Member, AssistantQuery Query);
internal sealed record ModelContext(string Domain, string Instructions, string Evidence, int References);
internal sealed record PlatformError(string Message);
internal sealed record Review(string Decision, int Version, string? Note);
internal sealed record Submission(string Title, string Kind, string Mode, string Domain, string? ProjectType,
    string Visibility, string[]? Members, string? Text, string? Source, string? Commit, string? Filename,
    string? Base64, string? Id = null, int Version = 0);
internal sealed record Entry(string Id, int Version, string Title, string Kind, string Mode, string Domain, string? ProjectType,
    string Visibility, string[] Members, string Text, string? Source, string? Commit, string? Filename,
    string Digest, string? Image, string State, string Author, string? Reviewer, string? Note, DateTimeOffset Updated,
    string? AttachmentPath = null);
internal sealed record Dashboard(UserRow[] Users, Specialty[] Domains, Specialty[] Projects, Entry[] Entries);
internal sealed record Catalog(Member[] Users, Specialty[] Industries, Entry[] Entries)
{
    internal Specialty[] Domains => [..EngineeringCatalog.Domains, ..Industries];
}
internal sealed record ModelMessage(string Role, string Content);
internal sealed record ModelInput(string Model, ModelMessage[] Messages);
internal sealed record ImageInput(string Model, string Prompt, string Size = "1024x1024",
    [property: JsonPropertyName("response_format")] string Format = "b64_json");
internal sealed record SonnetDbIngestRequest(string[] Roots, bool Force, bool DryRun);
internal sealed record SonnetDbSearchRequest(string Query, int K);

internal sealed class PlatformException(string message, int status = 400) : Exception(message)
{
    internal int Status => status;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Login))]
[JsonSerializable(typeof(PasswordUpdate))]
[JsonSerializable(typeof(UserChange))]
[JsonSerializable(typeof(RemoteMember))]
[JsonSerializable(typeof(ContextRequest))]
[JsonSerializable(typeof(ModelContext))]
[JsonSerializable(typeof(PlatformError))]
[JsonSerializable(typeof(Review))]
[JsonSerializable(typeof(Submission))]
[JsonSerializable(typeof(Entry))]
[JsonSerializable(typeof(Dashboard))]
[JsonSerializable(typeof(Catalog))]
[JsonSerializable(typeof(ModelInput))]
[JsonSerializable(typeof(ImageInput))]
[JsonSerializable(typeof(SonnetDbIngestRequest))]
[JsonSerializable(typeof(SonnetDbSearchRequest))]
[JsonSerializable(typeof(ModelMessage[]))]
[JsonSerializable(typeof(AssistantQuery))]
[JsonSerializable(typeof(AssistantReply))]
[JsonSerializable(typeof(AccountView))]
[JsonSerializable(typeof(DomainChoice))]
[JsonSerializable(typeof(MemberProfile))]
internal partial class PlatformJson : JsonSerializerContext;
