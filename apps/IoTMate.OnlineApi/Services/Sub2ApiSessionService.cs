using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Claims;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public sealed class Sub2ApiSessionService(
    IoTMateDbContext db,
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    Sub2ApiClient client,
    IDataProtectionProvider protection,
    Microsoft.Extensions.Options.IOptions<Sub2ApiOptions> contextOptions,
    IHttpContextAccessor httpContextAccessor,
    ILogger<Sub2ApiSessionService> logger)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> GatewayProvisioningLocks = new(StringComparer.Ordinal);
    private readonly IDataProtector _protector = protection.CreateProtector("IoTMate.Sub2ApiSession.v1");
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
    private readonly ILogger<Sub2ApiSessionService> _logger = logger;

    public async Task<object> LoginAsync(string email, string password, HttpContext context, CancellationToken ct)
    {
        ValidateCredentials(email, password);
        var result = await client.LoginAsync(email.Trim(), password, ct);
        if (result.RequiresTwoFactor)
        {
            if (string.IsNullOrWhiteSpace(result.TempToken)) throw new InvalidOperationException("sub2api 未返回双因素登录挑战。");
            var challenge = new LoginChallenge { Email = email.Trim(), Password = Protect(password), TempToken = Protect(result.TempToken), ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(5) };
            db.LoginChallenges.Add(challenge);
            await db.SaveChangesAsync(ct);
            return new { requires_2fa = true, temp_token = challenge.Id.ToString("N") };
        }
        return await CompleteLoginAsync(email.Trim(), password, result, context, ct);
    }

    public async Task<object> LoginEmbeddedAsync(
        string accessToken,
        long? expectedUserId,
        int? expiresIn,
        HttpContext context,
        CancellationToken ct)
    {
        var token = NormalizeEmbeddedToken(accessToken);
        var binding = CurrentRequestBinding();
        _logger.LogWarning(
            "embedded_login_binding expected={Expected} current={Current} ip_present={IpPresent} ua_present={UaPresent}",
            ReadTokenBindingHash(token) ?? "missing",
            BindingHash(binding) ?? "missing",
            binding?.Ip.Length > 0,
            binding?.UserAgent.Length > 0);
        var profile = await client.ReadProfileAsync(token, binding, ct);
        var remoteUserId = Sub2ApiClient.OptionalLong(profile, "id");
        if (expectedUserId is > 0 && remoteUserId != expectedUserId)
        {
            throw new UnauthorizedAccessException("嵌入登录用户与 sub2api 登录态不匹配。");
        }

        var email = Sub2ApiClient.RequiredString(profile, "email").Trim();
        if (!email.Contains('@', StringComparison.Ordinal))
        {
            throw new InvalidOperationException("sub2api 用户资料缺少有效邮箱。");
        }

        var user = remoteUserId is > 0
            ? await users.Users.SingleOrDefaultAsync(item => item.Sub2ApiUserId == remoteUserId, ct)
            : null;
        var emailUser = await users.FindByEmailAsync(email);
        if (user is not null && emailUser is not null && user.Id != emailUser.Id)
        {
            throw new InvalidOperationException("sub2api 用户资料与 IoTMate 账户映射冲突。");
        }

        user ??= emailUser;
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
            var created = await users.CreateAsync(user, CreateEmbeddedPassword());
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(string.Join("；", created.Errors.Select(error => error.Description)));
            }
        }

        if (user.Sub2ApiUserId is > 0 && remoteUserId is > 0 && user.Sub2ApiUserId != remoteUserId)
        {
            throw new InvalidOperationException("IoTMate 账户已经绑定其他 sub2api 用户。");
        }

        if (!await users.IsInRoleAsync(user, "User"))
        {
            var roleResult = await users.AddToRoleAsync(user, "User");
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(string.Join("；", roleResult.Errors.Select(error => error.Description)));
            }
        }

        var result = new Sub2ApiLoginResult(
            token,
            RefreshToken: null,
            ExpiresIn: ResolveEmbeddedLifetime(token, expiresIn),
            User: profile,
            RequiresTwoFactor: false,
            TempToken: null,
            Raw: profile);
        await SaveSessionAsync(user, result, ct);
        await signInManager.SignInWithClaimsAsync(
            user,
            isPersistent: true,
            new[] { new Claim("iotmate.embedded_session", "1") });
        var gatewayKeyReady = await EnsureGatewayKeyAsync(user, ct);
        return new { authenticated = true, gateway_key_ready = gatewayKeyReady, user = UserDto.From(user) };
    }

    public async Task<object> LoginTwoFactorAsync(string challengeId, string totpCode, HttpContext context, CancellationToken ct)
    {
        if (!Guid.TryParseExact(challengeId, "N", out var id) || string.IsNullOrWhiteSpace(totpCode)) throw new InvalidOperationException("双因素登录挑战无效。");
        var challenge = await db.LoginChallenges.SingleOrDefaultAsync(item => item.Id == id && item.ExpiresAtUtc > DateTimeOffset.UtcNow, ct)
            ?? throw new InvalidOperationException("双因素登录挑战已过期，请重新登录。");
        var result = await client.LoginTwoFactorAsync(Unprotect(challenge.TempToken) ?? throw new InvalidOperationException("双因素登录凭据已失效。"), totpCode.Trim(), ct);
        if (result.RequiresTwoFactor || string.IsNullOrWhiteSpace(result.AccessToken)) throw new InvalidOperationException("双因素验证未完成。");
        var completed = await CompleteLoginAsync(challenge.Email, Unprotect(challenge.Password) ?? throw new InvalidOperationException("双因素登录凭据已失效。"), result, context, ct);
        db.LoginChallenges.Remove(challenge);
        await db.SaveChangesAsync(ct);
        return completed;
    }

    public async Task<object> RegisterAsync(RegisterRequest request, HttpContext context, CancellationToken ct)
    {
        ValidateCredentials(request.Email, request.Password);
        var result = await client.RegisterAsync(new
        {
            email = request.Email.Trim(),
            password = request.Password,
            invitation_code = string.IsNullOrWhiteSpace(request.InvitationCode) ? null : request.InvitationCode.Trim(),
            verify_code = string.IsNullOrWhiteSpace(request.VerifyCode) ? null : request.VerifyCode.Trim(),
        }, ct);
        if (result.RequiresTwoFactor || string.IsNullOrWhiteSpace(result.AccessToken)) throw new InvalidOperationException("账户注册尚未完成，请按服务提示继续。");
        return await CompleteLoginAsync(request.Email.Trim(), request.Password, result, context, ct);
    }

    public async Task<object> RefreshForCurrentUserAsync(HttpContext context, CancellationToken ct)
    {
        var user = await users.GetUserAsync(context.User) ?? throw new UnauthorizedAccessException();
        await GetAccessTokenAsync(user, ct, forceRefresh: true);
        return new { authenticated = true, user = UserDto.From(user) };
    }

    public async Task LogoutAsync(HttpContext context, CancellationToken ct)
    {
        var user = await users.GetUserAsync(context.User);
        if (user is null) return;
        var session = await db.Sub2ApiSessions.SingleOrDefaultAsync(item => item.UserId == user.Id, ct);
        if (session is not null)
        {
            var token = Unprotect(session.RefreshToken);
            if (!string.IsNullOrWhiteSpace(token))
            {
                try
                {
                    using var response = await client.SendAsync("auth/logout", HttpMethod.Post, null, JsonSerializer.SerializeToUtf8Bytes(new { refresh_token = token }), "application/json", ct);
                }
                catch (HttpRequestException) { }
            }
            session.AccessToken = string.Empty;
            session.RefreshToken = null;
            session.AccessTokenExpiresAtUtc = DateTimeOffset.MinValue;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<string> GetAccessTokenAsync(ApplicationUser user, CancellationToken ct, bool forceRefresh = false)
    {
        var session = await db.Sub2ApiSessions.SingleOrDefaultAsync(item => item.UserId == user.Id, ct)
            ?? throw new UnauthorizedAccessException("sub2api 会话不存在，请重新登录。");
        if (!forceRefresh && session.AccessTokenExpiresAtUtc > DateTimeOffset.UtcNow.AddMinutes(1)) return Unprotect(session.AccessToken) ?? throw new UnauthorizedAccessException("sub2api access token 无效，请重新登录。");
        var refresh = Unprotect(session.RefreshToken);
        if (string.IsNullOrWhiteSpace(refresh)) throw new UnauthorizedAccessException("sub2api 会话已过期，请重新登录。");
        var next = await client.RefreshAsync(refresh, CurrentEmbeddedBinding(), ct);
        session.AccessToken = Protect(next.AccessToken);
        session.RefreshToken = string.IsNullOrWhiteSpace(next.RefreshToken) ? session.RefreshToken : Protect(next.RefreshToken);
        session.AccessTokenExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, next.ExpiresIn));
        session.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return next.AccessToken;
    }

    public async Task<string> GetGatewayKeyAsync(ApplicationUser user, CancellationToken ct)
    {
        var key = await GetOrCreateGatewayKeyAsync(user, ct, swallowProvisioningErrors: false);
        return key ?? throw new UnauthorizedAccessException("IoTMate 服务 Key 未准备好，请重新登录后重试。");
    }

    public async Task<bool> EnsureGatewayKeyAsync(ApplicationUser user, CancellationToken ct)
    {
        var key = await GetOrCreateGatewayKeyAsync(user, ct, swallowProvisioningErrors: true);
        return !string.IsNullOrWhiteSpace(key);
    }

    private async Task<string?> GetOrCreateGatewayKeyAsync(ApplicationUser user, CancellationToken ct, bool swallowProvisioningErrors)
    {
        var gate = GatewayProvisioningLocks.GetOrAdd(user.Id, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var session = await db.Sub2ApiSessions.SingleAsync(item => item.UserId == user.Id, ct);
            if (!string.IsNullOrWhiteSpace(session.GatewayKey))
            {
                try
                {
                    var existing = Unprotect(session.GatewayKey);
                    if (!string.IsNullOrWhiteSpace(existing)) return existing;
                }
                catch (CryptographicException)
                {
                    _logger.LogWarning("Stored IoTMate gateway Key could not be unprotected for user {UserId}; provisioning a replacement.", user.Id);
                    session.GatewayKey = null;
                    session.GatewayKeyId = null;
                }
            }

            var access = await GetAccessTokenAsync(user, ct);
            var groups = await client.AccountJsonAsync("groups/available", HttpMethod.Get, access, null, ct, CurrentEmbeddedBinding());
            var configured = contextOptions.Value.GatewayGroupId;
            var group = groups.EnumerateArray().FirstOrDefault(item =>
                Sub2ApiClient.OptionalString(item, "platform") == "openai" &&
                Sub2ApiClient.OptionalString(item, "status") == "active" &&
                (!configured.HasValue || item.GetProperty("id").GetInt64() == configured.Value));
            if (group.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("当前账户没有可用的 OpenAI 分组。");
            var key = await client.AccountJsonAsync("keys", HttpMethod.Post, access,
                new { name = "IoTMate server", group_id = group.GetProperty("id").GetInt64() }, ct, CurrentEmbeddedBinding());
            var plainKey = Sub2ApiClient.RequiredString(key, "key");
            session.GatewayKey = Protect(plainKey);
            session.GatewayKeyId = key.GetProperty("id").GetInt64();
            await db.SaveChangesAsync(ct);
            _logger.LogInformation("Prepared IoTMate server gateway Key for user {UserId} using group {GroupId}.", user.Id, session.GatewayKeyId);
            return plainKey;
        }
        catch (Exception error) when (swallowProvisioningErrors && error is HttpRequestException or Sub2ApiException or InvalidOperationException or TaskCanceledException)
        {
            _logger.LogWarning(error, "IoTMate server gateway Key was not prepared during login for user {UserId}; the first model or generation request will retry.", user.Id);
            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<object> CompleteLoginAsync(string email, string password, Sub2ApiLoginResult result, HttpContext context, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded) throw new InvalidOperationException(string.Join("；", created.Errors.Select(error => error.Description)));
        }
        else
        {
            var resetToken = await users.GeneratePasswordResetTokenAsync(user);
            var reset = await users.ResetPasswordAsync(user, resetToken, password);
            if (!reset.Succeeded) throw new InvalidOperationException(string.Join("；", reset.Errors.Select(error => error.Description)));
        }
        if (!await users.IsInRoleAsync(user, "User"))
        {
            var roleResult = await users.AddToRoleAsync(user, "User");
            if (!roleResult.Succeeded) throw new InvalidOperationException(string.Join("；", roleResult.Errors.Select(error => error.Description)));
        }
        await SaveSessionAsync(user, result, ct);
        await signInManager.SignInAsync(user, isPersistent: true);
        var gatewayKeyReady = await EnsureGatewayKeyAsync(user, ct);
        return new { authenticated = true, gateway_key_ready = gatewayKeyReady, user = UserDto.From(user) };
    }

    private async Task SaveSessionAsync(ApplicationUser user, Sub2ApiLoginResult result, CancellationToken ct)
    {
        var session = await db.Sub2ApiSessions.SingleOrDefaultAsync(item => item.UserId == user.Id, ct);
        if (session is null) { session = new Sub2ApiSession { UserId = user.Id }; db.Sub2ApiSessions.Add(session); }
        session.AccessToken = Protect(result.AccessToken ?? throw new InvalidOperationException("sub2api 未返回 access_token。"));
        session.RefreshToken = string.IsNullOrWhiteSpace(result.RefreshToken) ? null : Protect(result.RefreshToken);
        session.AccessTokenExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, result.ExpiresIn));
        session.UpdatedAtUtc = DateTimeOffset.UtcNow;
        if (result.User is { } profile) SyncProfile(user, profile);
        else
        {
            var remoteProfile = await client.ReadProfileAsync(result.AccessToken!, ct);
            SyncProfile(user, remoteProfile);
        }
        user.LastSub2ApiSyncAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private void SyncProfile(ApplicationUser user, JsonElement profile)
    {
        if (Sub2ApiClient.OptionalLong(profile, "id") is long id) user.Sub2ApiUserId = id;
        user.Email = Sub2ApiClient.OptionalString(profile, "email") ?? user.Email;
        user.DisplayName = Sub2ApiClient.OptionalString(profile, "username") ?? user.UserName;
        user.AvatarUrl = Sub2ApiClient.OptionalString(profile, "avatar_url");
        if (profile.TryGetProperty("balance", out var balance) && balance.TryGetDecimal(out var value)) user.Balance = value;
    }

    private string Protect(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : _protector.Protect(value);
    private string? Unprotect(string? value) => string.IsNullOrWhiteSpace(value) ? null : _protector.Unprotect(value);

    private static string NormalizeEmbeddedToken(string accessToken)
    {
        var token = accessToken?.Trim() ?? string.Empty;
        if (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            token = token["Bearer ".Length..].Trim();
        }

        if (token.Length is < 16 or > 8192)
        {
            throw new InvalidOperationException("嵌入登录令牌无效。");
        }

        return token;
    }

    private static string CreateEmbeddedPassword()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    public Sub2ApiRequestBinding? CurrentEmbeddedBinding()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context is null || !context.User.HasClaim("iotmate.embedded_session", "1"))
        {
            return null;
        }

        return CurrentRequestBinding();
    }

    private Sub2ApiRequestBinding? CurrentRequestBinding()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context is null)
        {
            return null;
        }

        var ip = FirstForwardedIp(context.Request.Headers["X-Forwarded-For"].ToString())
            ?? FirstForwardedIp(context.Request.Headers["X-Real-IP"].ToString())
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? string.Empty;
        var userAgent = context.Request.Headers.UserAgent.ToString().Trim();
        if (userAgent.Length > 1024)
        {
            userAgent = userAgent[..1024];
        }

        return new Sub2ApiRequestBinding(ip, userAgent);
    }

    private static string? FirstForwardedIp(string? value)
    {
        foreach (var candidate in (value ?? string.Empty).Split(','))
        {
            var trimmed = candidate.Trim();
            if (IPAddress.TryParse(trimmed, out var address)) return address.ToString();
        }
        return null;
    }

    private static string? BindingHash(Sub2ApiRequestBinding? binding)
    {
        if (binding is null || string.IsNullOrWhiteSpace(binding.Ip) && string.IsNullOrWhiteSpace(binding.UserAgent)) return null;
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{binding.Ip.Trim()}\n{binding.UserAgent.Trim()}"));
        return Convert.ToHexString(bytes[..16]).ToLowerInvariant();
    }

    private static string? ReadTokenBindingHash(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2) return null;
        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + ((4 - payload.Length % 4) % 4), '=');
            using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
            return document.RootElement.TryGetProperty("bnd", out var binding) && binding.ValueKind == JsonValueKind.String
                ? binding.GetString()
                : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int ResolveEmbeddedLifetime(string token, int? expiresIn)
    {
        if (expiresIn is > 0)
        {
            return Math.Clamp(expiresIn.Value, 60, 86_400);
        }

        var parts = token.Split('.');
        if (parts.Length >= 2)
        {
            try
            {
                var payload = parts[1].Replace('-', '+').Replace('_', '/');
                payload = payload.PadRight(payload.Length + ((4 - payload.Length % 4) % 4), '=');
                using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
                if (document.RootElement.TryGetProperty("exp", out var expiry) && expiry.TryGetInt64(out var unixSeconds))
                {
                    var seconds = DateTimeOffset.FromUnixTimeSeconds(unixSeconds) - DateTimeOffset.UtcNow;
                    return (int)Math.Clamp(seconds.TotalSeconds, 60, 86_400);
                }
            }
            catch (FormatException)
            {
            }
            catch (JsonException)
            {
            }
            catch (ArgumentOutOfRangeException)
            {
            }
        }

        return 3600;
    }

    private static void ValidateCredentials(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) throw new InvalidOperationException("请输入有效邮箱。");
        if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("请输入密码。");
    }
}

public sealed record UserDto(
    [property: System.Text.Json.Serialization.JsonPropertyName("id")] string Id,
    [property: System.Text.Json.Serialization.JsonPropertyName("username")] string Username,
    [property: System.Text.Json.Serialization.JsonPropertyName("email")] string Email,
    [property: System.Text.Json.Serialization.JsonPropertyName("avatar_url")] string? AvatarUrl,
    [property: System.Text.Json.Serialization.JsonPropertyName("role")] string Role,
    [property: System.Text.Json.Serialization.JsonPropertyName("balance")] decimal Balance,
    [property: System.Text.Json.Serialization.JsonPropertyName("status")] string Status)
{
    public static UserDto From(ApplicationUser user) => new(user.Id, user.DisplayName ?? user.UserName ?? user.Email ?? user.Id, user.Email ?? string.Empty, user.AvatarUrl, "user", user.Balance, user.LockoutEnd is null ? "active" : "locked");
}
