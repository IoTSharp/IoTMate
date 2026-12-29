using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace IoTMate.OnlineApi.Services;

public sealed class Sub2ApiOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8080/api/v1";
    public int TimeoutSeconds { get; set; } = 120;
    public long? GatewayGroupId { get; set; }
}

public sealed class IoTMateDatabaseOptions
{
    public int MaxImageBytes { get; set; } = 25 * 1024 * 1024;
}

public sealed class IoTMateGenerationOptions
{
    public string DefaultImageModel { get; set; } = "gpt-image-2";
    public string TitleModel { get; set; } = "gpt-6.1-sol";
    public int MaxImageBytes { get; set; } = 25 * 1024 * 1024;
}

public sealed record Sub2ApiLoginResult(string? AccessToken, string? RefreshToken, int ExpiresIn, JsonElement? User, bool RequiresTwoFactor, string? TempToken, JsonElement Raw);
public sealed record Sub2ApiRefreshResult(string AccessToken, string? RefreshToken, int ExpiresIn);
public sealed record Sub2ApiRequestBinding(string Ip, string UserAgent);

public sealed class Sub2ApiClient(HttpClient httpClient, IOptions<Sub2ApiOptions> options)
{
    private readonly HttpClient _httpClient = httpClient;
    private readonly Sub2ApiOptions _options = options.Value;

    public async Task<Sub2ApiLoginResult> LoginAsync(string email, string password, CancellationToken ct)
    {
        using var response = await PostJsonAsync("auth/login", new { email, password }, ct);
        var raw = await ReadJsonAsync(response, ct);
        return ParseLogin(raw);
    }

    public async Task<Sub2ApiLoginResult> LoginTwoFactorAsync(string tempToken, string totpCode, CancellationToken ct)
    {
        using var response = await PostJsonAsync("auth/login/2fa", new { temp_token = tempToken, totp_code = totpCode }, ct);
        var raw = await ReadJsonAsync(response, ct);
        return ParseLogin(raw);
    }

    public async Task<Sub2ApiLoginResult> RegisterAsync(object body, CancellationToken ct)
    {
        using var response = await PostJsonAsync("auth/register", body, ct);
        var raw = await ReadJsonAsync(response, ct);
        return ParseLogin(raw);
    }

    public Task<Sub2ApiRefreshResult> RefreshAsync(string refreshToken, CancellationToken ct)
        => RefreshAsync(refreshToken, null, ct);

    public async Task<Sub2ApiRefreshResult> RefreshAsync(string refreshToken, Sub2ApiRequestBinding? binding, CancellationToken ct)
    {
        using var response = await SendAsync(
            "auth/refresh",
            HttpMethod.Post,
            null,
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { refresh_token = refreshToken })),
            "application/json",
            ct,
            binding);
        var raw = await ReadJsonAsync(response, ct);
        var data = UnwrapData(raw);
        var access = RequiredString(data, "access_token");
        var nextRefresh = OptionalString(data, "refresh_token");
        var expires = OptionalInt(data, "expires_in") ?? 3600;
        return new Sub2ApiRefreshResult(access, nextRefresh, expires);
    }

    public Task<JsonElement> ReadProfileAsync(string accessToken, CancellationToken ct)
        => ReadProfileAsync(accessToken, null, ct);

    public async Task<JsonElement> ReadProfileAsync(string accessToken, Sub2ApiRequestBinding? binding, CancellationToken ct)
    {
        using var response = await SendAsync("user/profile", HttpMethod.Get, accessToken, null, null, ct, binding);
        return UnwrapData(await ReadJsonAsync(response, ct));
    }

    public async Task<HttpResponseMessage> SendAsync(string path, HttpMethod method, string? accessToken, byte[]? body, string? contentType, CancellationToken ct, Sub2ApiRequestBinding? binding = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (!string.IsNullOrWhiteSpace(accessToken)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        ApplyBindingHeaders(request, binding);
        if (body is not null)
        {
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType ?? "application/json");
        }
        return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    public async Task<HttpResponseMessage> SendMultipartAsync(string path, string accessToken, HttpContent content, CancellationToken ct, Sub2ApiRequestBinding? binding = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = content,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        ApplyBindingHeaders(request, binding);
        return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
    }

    private Task<HttpResponseMessage> PostJsonAsync(string path, object body, CancellationToken ct)
        => SendAsync(path, HttpMethod.Post, null, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body)), "application/json", ct);

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text);
        var root = document.RootElement.Clone();
        if (!response.IsSuccessStatusCode)
        {
            var message = OptionalString(root, "message") ?? OptionalString(root, "error") ?? response.ReasonPhrase ?? "sub2api 请求失败";
            throw new Sub2ApiException((int)response.StatusCode, message, root);
        }
        return root;
    }

    private static Sub2ApiLoginResult ParseLogin(JsonElement raw)
    {
        var data = UnwrapData(raw);
        return new Sub2ApiLoginResult(
            OptionalString(data, "access_token"),
            OptionalString(data, "refresh_token"),
            OptionalInt(data, "expires_in") ?? 3600,
            data.TryGetProperty("user", out var user) ? user.Clone() : null,
            OptionalBool(data, "requires_2fa") == true,
            OptionalString(data, "temp_token"),
            raw);
    }

    public static JsonElement UnwrapData(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("code", out var code)) return root;
        if (code.GetInt32() != 0) throw new Sub2ApiException(400, OptionalString(root, "message") ?? "上游拒绝请求。", root);
        return root.TryGetProperty("data", out var data) ? data : root;
    }

    public Task<JsonElement> AccountJsonAsync(string path, HttpMethod method, string accessToken, object? body, CancellationToken ct)
        => AccountJsonAsync(path, method, accessToken, body, ct, null);

    public async Task<JsonElement> AccountJsonAsync(string path, HttpMethod method, string accessToken, object? body, CancellationToken ct, Sub2ApiRequestBinding? binding)
    {
        using var response = await SendAsync(path, method, accessToken, body is null ? null : JsonSerializer.SerializeToUtf8Bytes(body), "application/json", ct, binding);
        return UnwrapData(await ReadJsonAsync(response, ct));
    }

    private static void ApplyBindingHeaders(HttpRequestMessage request, Sub2ApiRequestBinding? binding)
    {
        if (binding is null) return;
        if (!string.IsNullOrWhiteSpace(binding.Ip))
        {
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", binding.Ip);
            request.Headers.TryAddWithoutValidation("X-Real-IP", binding.Ip);
        }
        if (!string.IsNullOrWhiteSpace(binding.UserAgent))
        {
            request.Headers.TryAddWithoutValidation("User-Agent", binding.UserAgent);
        }
    }

    public static string RequiredString(JsonElement value, string name)
        => OptionalString(value, name) ?? throw new Sub2ApiException(502, $"sub2api 未返回 {name}。", value);

    public static string? OptionalString(JsonElement value, string name)
        => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;

    public static int? OptionalInt(JsonElement value, string name)
        => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.TryGetInt32(out var number) ? number : null;

    public static long? OptionalLong(JsonElement value, string name)
        => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && property.TryGetInt64(out var number) ? number : null;

    public static bool? OptionalBool(JsonElement value, string name)
        => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) && (property.ValueKind == JsonValueKind.True || property.ValueKind == JsonValueKind.False) ? property.GetBoolean() : null;
}

public sealed class Sub2ApiException(int statusCode, string message, JsonElement response) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public JsonElement Response { get; } = response;
}
