using Microsoft.AspNetCore.Identity;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public sealed record PlatformIdentity(long Subject, string Email);
public sealed record PlatformContext(string Domain, string Instructions, string Evidence, int References)
{
    public void AddTo(List<object> messages)
    {
        messages.Insert(0, new { role = "system", content = Instructions });
        if (References > 0) messages.Insert(messages.Count - 1, new { role = "user", content = Evidence });
    }

    public string ImagePrompt(string prompt) => $"{Instructions}\n{Evidence}\n用户原始需求\n{prompt}";
}

// Optional for standalone installations. When enabled, never silently bypass platform denials.
public sealed class IoTMatePlatform(IConfiguration configuration, IHttpClientFactory clients,
    UserManager<ApplicationUser> users, Sub2ApiSessionService sessions, Sub2ApiClient upstream)
{
    public bool Enabled => !string.IsNullOrWhiteSpace(configuration["IoTMate:PlatformUrl"]);

    public async Task<PlatformIdentity> VerifyAsync(HttpContext context, CancellationToken ct)
    {
        var user = await users.GetUserAsync(context.User) ?? throw new UnauthorizedAccessException();
        if (user.Sub2ApiUserId is not > 0 || await users.IsLockedOutAsync(user)) throw new UnauthorizedAccessException();
        var token = await sessions.GetAccessTokenAsync(user, ct);
        var remote = await upstream.ReadProfileAsync(token, sessions.CurrentEmbeddedBinding(), ct);
        if (Sub2ApiClient.OptionalLong(remote, "id") != user.Sub2ApiUserId ||
            Sub2ApiClient.OptionalString(remote, "status") is { Length: > 0 } status && status != "active")
            throw new UnauthorizedAccessException();
        return new(user.Sub2ApiUserId.Value, Sub2ApiClient.RequiredString(remote, "email"));
    }

    public async Task<bool> CanAccessAsync(HttpContext context, CancellationToken ct)
    {
        var user = await users.GetUserAsync(context.User);
        if (user?.Sub2ApiUserId is not > 0 || user.Email is null || await users.IsLockedOutAsync(user)) return false;
        using var message = InternalRequest("access");
        message.Content = JsonContent.Create(new PlatformIdentity(user.Sub2ApiUserId.Value, user.Email));
        using var client = clients.CreateClient("iotmate-context");
        using var response = await client.SendAsync(message, ct);
        return response.StatusCode == System.Net.HttpStatusCode.NoContent;
    }

    private HttpRequestMessage InternalRequest(string operation)
    {
        var key = configuration["IoTMate:BridgeKey"];
        if (key is not { Length: >= 32 }) throw new InvalidOperationException("平台连接尚未配置。");
        var origin = new Uri(configuration["IoTMate:PlatformUrl"]!, UriKind.Absolute);
        var message = new HttpRequestMessage(HttpMethod.Post, new Uri(origin, "/api/platform/internal/" + operation));
        message.Headers.Add("X-IoTMate-Bridge", key);
        message.Headers.Add("X-IoTMate-Request", "1");
        return message;
    }

    public async Task<PlatformContext?> PrepareAsync(HttpContext context, GenerateRequest request, CancellationToken ct)
    {
        if (!Enabled)
        {
            if (request.Domain != null || request.Writing) throw new InvalidOperationException("未配置领域服务。");
            return null;
        }
        var member = await VerifyAsync(context, ct);
        var mode = request.Mode == "image" ? "image" : request.Writing ? "write" : "chat";
        using var message = InternalRequest("context");
        message.Content = JsonContent.Create(new { member, query = new { request.Prompt, mode, request.Domain } });
        using var client = clients.CreateClient("iotmate-context");
        using var response = await client.SendAsync(message, ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(response.StatusCode switch
            {
                System.Net.HttpStatusCode.Forbidden => "平台账户已停用或无权限，请联系管理员。",
                System.Net.HttpStatusCode.Conflict => "请在 IoTMate 账户页完成绑定。",
                System.Net.HttpStatusCode.BadRequest => "请检查领域或将需求限制在 8192 个字符。",
                _ => "领域服务不可用，尚未提交生成请求。"
            });
        return await response.Content.ReadFromJsonAsync<PlatformContext>(ct)
            ?? throw new InvalidOperationException("领域服务未返回有效结果。");
    }
}
