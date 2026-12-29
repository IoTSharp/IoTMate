using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public sealed class Sub2ApiProxy(Sub2ApiClient client, Sub2ApiSessionService sessions, UserManager<ApplicationUser> users, IOptions<IoTMateDatabaseOptions> options)
{
    private readonly IoTMateDatabaseOptions _options = options.Value;

    public async Task<IResult> ForwardPublicAsync(string path, HttpMethod method, object body, CancellationToken ct)
    {
        var bytes = method == HttpMethod.Get ? null : System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(body);
        using var response = await client.SendAsync(path, method, null, bytes, "application/json", ct);
        return await ToResultAsync(response, ct);
    }

    public async Task<IResult> ForwardAuthorizedAsync(string path, HttpContext context, CancellationToken ct)
    {
        var user = await users.GetUserAsync(context.User) ?? throw new UnauthorizedAccessException();
        if (context.Request.ContentLength is > 4 * 1024 * 1024) return Results.BadRequest(new { message = "请求体过大。" });
        await using var stream = new MemoryStream();
        if (context.Request.ContentLength is > 0) await context.Request.Body.CopyToAsync(stream, ct);
        var body = stream.Length == 0 ? null : stream.ToArray();
        var contentType = context.Request.ContentType;
        var gateway = context.Request.Path.StartsWithSegments("/v1");
        var relative = (gateway ? "/v1/" : "") + path + context.Request.QueryString;
        var token = gateway ? await sessions.GetGatewayKeyAsync(user, ct) : await sessions.GetAccessTokenAsync(user, ct);
        var binding = sessions.CurrentEmbeddedBinding();
        using var response = await client.SendAsync(relative, new HttpMethod(context.Request.Method), token, body, contentType, ct, binding);
        if (!gateway && response.StatusCode == HttpStatusCode.Unauthorized)
        {
            token = await sessions.GetAccessTokenAsync(user, ct, forceRefresh: true);
            response.Dispose();
            using var retry = await client.SendAsync(relative, new HttpMethod(context.Request.Method), token, body, contentType, ct, binding);
            return await ToResultAsync(retry, ct);
        }
        return await ToResultAsync(response, ct);
    }

    private static async Task<IResult> ToResultAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/json";
        return new ProxyResult((int)response.StatusCode, contentType, bytes);
    }

    private sealed class ProxyResult(int statusCode, string contentType, byte[] body) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.StatusCode = statusCode;
            httpContext.Response.ContentType = contentType;
            httpContext.Response.ContentLength = body.LongLength;
            await httpContext.Response.Body.WriteAsync(body);
        }
    }
}
