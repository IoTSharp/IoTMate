using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace IoTMate.Portal.Platform;

// Opaque tickets stay server-side. A process restart invalidates them; the verified workbench session can reconnect.
internal sealed class PlatformSessions(PlatformStore store, IWebHostEnvironment env)
{
    private const string Name = "iotmate.platform.session";
    private sealed record Ticket(string Id, int Version, DateTimeOffset Expires, string? Binding);
    private readonly ConcurrentDictionary<string, Ticket> _tickets = new();
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string? Key(HttpContext ctx) => ctx.Request.Cookies[Name] is { Length: 64 } raw ? Hash(raw) : null;
    private static string? Binding(HttpContext ctx) =>
        ReadOnlineCookie(ctx.Request.Cookies) is { Length: > 0 } raw ? Hash(raw) : null;
    private CookieOptions Options() => new()
    {
        HttpOnly = true, Secure = !env.IsDevelopment(), SameSite = SameSiteMode.Strict,
        Path = "/api/platform", IsEssential = true
    };

    internal void Issue(HttpContext ctx, Member member, bool shared, string? onlineCookie = null)
    {
        var now = DateTimeOffset.UtcNow;
        if (_tickets.Count >= 4096)
        {
            foreach (var pair in _tickets.Take(4096))
                if (pair.Value.Expires <= now) _tickets.TryRemove(pair.Key, out _);
            if (_tickets.Count >= 4096) throw new PlatformException("登录数量已达上限。", 429);
        }
        if (Key(ctx) is { } old) _tickets.TryRemove(old, out _);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var binding = shared
            ? (onlineCookie is { Length: > 0 } ? Hash(onlineCookie) : Binding(ctx))
                ?? throw new PlatformException("请登录在线账户。", 401)
            : null;
        _tickets[Hash(token)] = new(member.Id, member.Version, now.AddHours(8), binding);
        ctx.Response.Cookies.Append(Name, token, Options());
    }

    internal static string? ReadOnlineCookie(IRequestCookieCollection cookies)
    {
        if (cookies["iotmate.session"] is not { Length: > 0 } baseCookie)
            return null;
        if (!baseCookie.StartsWith("chunks-", StringComparison.Ordinal))
            return baseCookie;
        if (!int.TryParse(baseCookie["chunks-".Length..], out int count) || count is < 1 or > 64)
            return null;
        var result = new StringBuilder();
        for (int index = 1; index <= count; index++)
        {
            if (cookies[$"iotmate.sessionC{index}"] is not { Length: > 0 } chunk)
                return null;
            result.Append(chunk);
        }
        return result.ToString();
    }

    internal static string? ReadOnlineCookie(IEnumerable<string> setCookieHeaders)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string header in setCookieHeaders)
        {
            int separator = header.IndexOf(';');
            string pair = separator < 0 ? header : header[..separator];
            int equals = pair.IndexOf('=');
            if (equals <= 0)
                continue;
            string name = pair[..equals].Trim();
            if (!name.Equals("iotmate.session", StringComparison.Ordinal) &&
                !name.StartsWith("iotmate.sessionC", StringComparison.Ordinal))
                continue;
            values[name] = pair[(equals + 1)..].Trim().Trim('"');
        }
        if (!values.TryGetValue("iotmate.session", out string? baseCookie))
            return null;
        if (!baseCookie.StartsWith("chunks-", StringComparison.Ordinal))
            return baseCookie;
        if (!int.TryParse(baseCookie["chunks-".Length..], out int count) || count is < 1 or > 64)
            return null;
        var result = new StringBuilder();
        for (int index = 1; index <= count; index++)
        {
            if (!values.TryGetValue($"iotmate.sessionC{index}", out string? chunk))
                return null;
            result.Append(chunk);
        }
        return result.ToString();
    }

    internal Member Require(HttpContext ctx, bool admin = false, bool shared = false)
    {
        if (Key(ctx) is not { } key || !_tickets.TryGetValue(key, out var ticket) ||
            ticket.Expires <= DateTimeOffset.UtcNow || ticket.Binding != null && ticket.Binding != Binding(ctx))
            throw new PlatformException("请重新登录。", 401);
        var member = store.Find(ticket.Id);
        if (!member.Enabled || ticket.Version != member.Version || admin && member.Role != "admin")
            throw new PlatformException("账户已停用、权限不足或会话已失效。", 403);
        if (shared && ticket.Binding == null) throw new PlatformException("请先连接在线账户。", 401);
        return member;
    }

    internal void End(HttpContext ctx)
    {
        if (Key(ctx) is { } key) _tickets.TryRemove(key, out _);
        ctx.Response.Cookies.Delete(Name, Options());
    }

    internal static bool Trusted(HttpContext ctx, IConfiguration config)
    {
        var key = config["Platform:BridgeKey"];
        var supplied = ctx.Request.Headers["X-IoTMate-Bridge"].ToString();
        return key is { Length: >= 32 } && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(supplied));
    }
}
