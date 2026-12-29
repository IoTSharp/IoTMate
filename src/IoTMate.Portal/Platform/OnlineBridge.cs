using System.Net;
using System.Text.Json;
using IoTMate.Contracts;

namespace IoTMate.Portal.Platform;

// Only the configured, internal session service is called. Never accept a target or a model key from the public request.
internal sealed class OnlineBridge(IHttpClientFactory clients, IConfiguration config)
{
    private async Task<HttpResponseMessage> Send(HttpContext ctx, string path, HttpContent? body, CancellationToken ct)
    {
        if (!Uri.TryCreate(config["Platform:OnlineUrl"], UriKind.Absolute, out var origin) ||
            origin.Scheme is not ("http" or "https") || origin.UserInfo.Length != 0)
            throw new PlatformException("未配置在线会话服务。", 503);
        if (!ctx.Request.Cookies.ContainsKey("iotmate.session"))
            throw new PlatformException("请先登录在线账户。", 401);
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, new Uri(origin, path))
            { Content = body };
        var cookies = ctx.Request.Cookies.Where(x => x.Key == "iotmate.session" ||
            x.Key.StartsWith("iotmate.sessionC", StringComparison.Ordinal) && x.Key[15..].All(char.IsAsciiDigit));
        request.Headers.Add("Cookie", string.Join("; ", cookies.Select(x => x.Key + "=" + Uri.EscapeDataString(x.Value))));
        request.Headers.Add("X-IoTMate-Request", "1");
        using var client = clients.CreateClient("online");
        var response = await client.SendAsync(request, ct);
        if (response.IsSuccessStatusCode) return response;
        response.Dispose();
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new PlatformException("在线会话已失效，请重新登录。", 401);
        throw new PlatformException("在线服务未能完成请求，请核对账户和模型配置。", 502);
    }

    internal async Task<string?> SignIn(HttpContext ctx, Member member, CancellationToken ct)
    {
        if (member.Subject is not > 0) return null;
        var key = config["Platform:BridgeKey"];
        if (key is not { Length: >= 32 }) return null;
        if (!Uri.TryCreate(config["Platform:OnlineUrl"], UriKind.Absolute, out var origin) ||
            origin.Scheme is not ("http" or "https") || origin.UserInfo.Length != 0)
            throw new PlatformException("未配置在线会话服务。", 503);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(origin, "/api/sonnet/auth/iotmate/bridge"));
        request.Headers.Add("X-IoTMate-Bridge", key);
        request.Headers.Add("X-IoTMate-Request", "1");
        request.Content = JsonContent.Create(new RemoteMember(member.Subject.Value, member.Email), PlatformJson.Default.RemoteMember);
        using var client = clients.CreateClient("online");
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new PlatformException("已绑定账户，但在线会话没有建立，请重新打开工作台。", 502);
        string? onlineCookie = null;
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            foreach (var cookie in cookies)
                ctx.Response.Headers.Append("Set-Cookie", cookie);
            onlineCookie = PlatformSessions.ReadOnlineCookie(cookies);
        }
        return onlineCookie ?? throw new PlatformException("在线服务没有返回有效会话。", 502);
    }

    internal async Task<RemoteMember> Verify(HttpContext ctx, CancellationToken ct)
    {
        using var response = await Send(ctx, "/api/sonnet/iotmate/profile", null, ct);
        return await response.Content.ReadFromJsonAsync(PlatformJson.Default.RemoteMember, ct)
            ?? throw new PlatformException("会话验证失败。", 401);
    }

    internal async Task<AssistantReply> Ask(HttpContext ctx, AssistantQuery request, ModelContext plan, CancellationToken ct)
    {
        if (request.Mode == "image")
        {
            if (config["Platform:ImageModel"] is not { Length: > 0 } imageModel)
                throw new PlatformException("尚未配置作图模型。", 503);
            using var imageBody = JsonContent.Create(new ImageInput(imageModel,
                $"{plan.Instructions}\n{plan.Evidence}\n用户原始需求\n{request.Prompt}"), PlatformJson.Default.ImageInput);
            await imageBody.LoadIntoBufferAsync(1_000_000, ct);
            using var result = await Send(ctx, "/v1/images/generations", imageBody, ct);
            using var image = await JsonDocument.ParseAsync(await result.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!image.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array ||
                data.GetArrayLength() == 0 || !data[0].TryGetProperty("b64_json", out var value) || value.ValueKind != JsonValueKind.String)
                throw new PlatformException("没有收到可展示的图像，请核对上游回执，避免重复生成。", 502);
            return new("图片已生成", plan.Domain, plan.References, value.GetString());
        }
        var model = config["Platform:ChatModel"];
        if (string.IsNullOrWhiteSpace(model)) throw new PlatformException("尚未配置工程问答模型。", 503);
        var messages = new List<ModelMessage> { new("system", plan.Instructions) };
        if (plan.References > 0) messages.Add(new("user", plan.Evidence));
        messages.Add(new("user", request.Prompt));
        using var body = JsonContent.Create(new ModelInput(model, messages.ToArray()), PlatformJson.Default.ModelInput);
        // The existing session gateway accepts bodies with an explicit Content-Length.
        await body.LoadIntoBufferAsync(1_000_000, ct);
        using var response = await Send(ctx, "/v1/chat/completions", body, ct);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        if (!doc.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0 || !choices[0].TryGetProperty("message", out var message) ||
            !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String)
            throw new PlatformException("模型没有返回文本。", 502);
        return new(content.GetString()!, plan.Domain, plan.References);
    }
}
