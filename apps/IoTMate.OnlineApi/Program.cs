using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using IoTMate.OnlineApi.Data;
using IoTMate.OnlineApi.Services;

if (args.Contains("--health-check"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
    using var response = await probe.GetAsync("http://127.0.0.1:8080/health");
    Environment.Exit(response.IsSuccessStatusCode ? 0 : 1);
}
var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<Sub2ApiOptions>(builder.Configuration.GetSection("Sub2Api"));
builder.Services.Configure<IoTMateDatabaseOptions>(builder.Configuration.GetSection("IoTMateDatabase"));
builder.Services.Configure<IoTMateGenerationOptions>(builder.Configuration.GetSection("IoTMateGeneration"));
builder.Services.AddHttpContextAccessor();

var keyPath = builder.Configuration["DataProtection:KeyPath"];
if (!string.IsNullOrWhiteSpace(keyPath))
{
    Directory.CreateDirectory(keyPath);
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keyPath));
}
else
{
    builder.Services.AddDataProtection();
}

var sonnetConnection = builder.Configuration.GetConnectionString("SonnetDB")
    ?? "Data Source=sonnetdb://./data";
if (builder.Configuration["PoseImport:Directory"] is { Length: > 0 } importDirectory)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(20));
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; timeout.Cancel(); };
    await using var importDb = new IoTMateDbContext(new DbContextOptionsBuilder<IoTMateDbContext>().UseSonnetDB(sonnetConnection).Options);
    if (builder.Configuration.GetValue<bool>("PoseImport:InspectOnly")) await PoseGalleryImport.InspectAsync(importDb, timeout.Token);
    else await PoseGalleryImport.RunAsync(importDb, importDirectory, builder.Configuration.GetValue<bool>("PoseImport:VerifyOnly"), timeout.Token);
    return;
}
builder.Services.AddDbContext<IoTMateDbContext>(options => options.UseSonnetDB(sonnetConnection));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireDigit = false;
        options.Lockout.MaxFailedAccessAttempts = 8;
    })
    .AddEntityFrameworkStores<IoTMateDbContext>()
    .AddDefaultTokenProviders();
builder.Services.AddAuthorization();
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "iotmate.session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = builder.Environment.IsDevelopment() ? SameSiteMode.Lax : SameSiteMode.None;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddHttpClient<Sub2ApiClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Sub2ApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 180));
});
builder.Services.AddScoped<Sub2ApiSessionService>();
builder.Services.AddScoped<Sub2ApiProxy>();
builder.Services.AddScoped<IoTMatePlatform>();
builder.Services.AddHttpClient("iotmate-context", client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
    client.MaxResponseContentBufferSize = 128 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false, UseCookies = false, UseProxy = false
});

var app = builder.Build();
app.UseForwardedHeaders();
app.Use(async (context, next) =>
{
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) &&
        context.Request.Headers["X-IoTMate-Request"] != "1")
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsJsonAsync(new { message = "请求缺少 IoTMate 来源标识。" });
        return;
    }
    context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseExceptionHandler(error => error.Run(async context =>
{
    var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    context.Response.StatusCode = exception switch
    {
        Sub2ApiException remote when remote.StatusCode is 401 or 403 => StatusCodes.Status401Unauthorized,
        Sub2ApiException remote when remote.StatusCode is >= 400 and < 500 => StatusCodes.Status400BadRequest,
        UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
        InvalidOperationException => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status500InternalServerError,
    };
    context.Response.ContentType = "application/json";
    await context.Response.WriteAsJsonAsync(new { message = exception?.Message ?? "IoTMate 在线服务暂时无法完成请求。" });
}));
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true &&
        (ctx.Request.Path.StartsWithSegments("/api/iotmate") || ctx.Request.Path.StartsWithSegments("/v1")))
    {
        var platform = ctx.RequestServices.GetRequiredService<IoTMatePlatform>();
        if (platform.Enabled && !await platform.CanAccessAsync(ctx, ctx.RequestAborted))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { message = "平台未授权，请检查账户状态或前往我的账户完成绑定。" });
            return;
        }
    }
    await next();
});

await DatabaseBootstrapper.EnsureReadyAsync(app.Services, sonnetConnection, app.Lifetime.ApplicationStopping);

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "iotmate-api" }));
app.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = "iotmate-api" }));

var auth = app.MapGroup("/api/sonnet/auth");
auth.MapPost("/login", async (LoginRequest request, Sub2ApiSessionService service, HttpContext context, CancellationToken ct) =>
    Results.Json(ApiEnvelope.Ok(await service.LoginAsync(request.Email, request.Password, context, ct))));
auth.MapPost("/iotmate/bridge", async (
    RemoteIdentity request,
    IConfiguration configuration,
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signInManager,
    HttpContext context,
    CancellationToken ct) =>
{
    var expected = configuration["IoTMate:BridgeKey"];
    var supplied = context.Request.Headers["X-IoTMate-Bridge"].ToString();
    if (expected is not { Length: >= 32 } || supplied.Length != expected.Length ||
        !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(supplied)))
        return Results.Unauthorized();
    var user = await users.Users.SingleOrDefaultAsync(item => item.Sub2ApiUserId == request.Subject, ct);
    if (user is null || !string.Equals(user.Email, request.Email, StringComparison.OrdinalIgnoreCase) ||
        await users.IsLockedOutAsync(user))
        return Results.Forbid();
    await signInManager.SignInAsync(user, isPersistent: true);
    return Results.NoContent();
});
auth.MapPost("/embedded", async (EmbeddedLoginRequest request, Sub2ApiSessionService service, HttpContext context, CancellationToken ct) =>
    Results.Json(ApiEnvelope.Ok(await service.LoginEmbeddedAsync(request.AccessToken, request.UserId, request.ExpiresIn, context, ct))));
auth.MapPost("/login/2fa", async (TwoFactorLoginRequest request, Sub2ApiSessionService service, HttpContext context, CancellationToken ct) =>
    Results.Json(ApiEnvelope.Ok(await service.LoginTwoFactorAsync(request.TempToken, request.TotpCode, context, ct))));
auth.MapPost("/register", async (RegisterRequest request, Sub2ApiSessionService service, HttpContext context, CancellationToken ct) =>
    Results.Json(ApiEnvelope.Ok(await service.RegisterAsync(request, context, ct))));
auth.MapPost("/refresh", async (Sub2ApiSessionService service, HttpContext context, CancellationToken ct) =>
    Results.Json(ApiEnvelope.Ok(await service.RefreshForCurrentUserAsync(context, ct))));
auth.MapPost("/logout", async (Sub2ApiSessionService service, SignInManager<ApplicationUser> signInManager, HttpContext context, CancellationToken ct) =>
{
    await service.LogoutAsync(context, ct);
    await signInManager.SignOutAsync();
    return Results.Json(ApiEnvelope.Ok<object?>(null));
});
auth.MapPost("/send-verify-code", async (EmailRequest request, Sub2ApiProxy proxy, CancellationToken ct) =>
    await proxy.ForwardPublicAsync("auth/send-verify-code", HttpMethod.Post, new { email = request.Email }, ct));
auth.MapPost("/forgot-password", async (EmailRequest request, Sub2ApiProxy proxy, CancellationToken ct) =>
    await proxy.ForwardPublicAsync("auth/forgot-password", HttpMethod.Post, new { email = request.Email }, ct));
auth.MapPost("/reset-password", async (ResetPasswordRequest request, Sub2ApiProxy proxy, CancellationToken ct) =>
    await proxy.ForwardPublicAsync("auth/reset-password", HttpMethod.Post, new { email = request.Email, token = request.Token, new_password = request.NewPassword }, ct));

app.MapGet("/api/sonnet/iotmate/profile", async (HttpContext ctx, IoTMatePlatform platform, CancellationToken ct) =>
    Results.Ok(await platform.VerifyAsync(ctx, ct))).RequireAuthorization();

app.MapGet("/api/sonnet/user/profile", async (UserManager<ApplicationUser> users, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var user = await users.GetUserAsync(principal);
    return user is null ? Results.Unauthorized() : Results.Json(ApiEnvelope.Ok(UserDto.From(user)));
}).RequireAuthorization();
app.MapGet("/api/sonnet/settings/public", async (Sub2ApiProxy proxy, CancellationToken ct) =>
    await proxy.ForwardPublicAsync("settings/public", HttpMethod.Get, new { }, ct));

var iotmate = app.MapGroup("/api/iotmate").RequireAuthorization();
iotmate.MapGet("/conversations", async (IoTMateDbContext db, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var userId = principal.GetUserId();
    var items = await db.Conversations.AsNoTracking()
        .Where(item => item.UserId == userId)
        .OrderByDescending(item => item.UpdatedAt)
        .Take(50)
        .Select(item => new ConversationSummary(item.Id, item.Title, item.CreatedAt, item.UpdatedAt))
        .ToListAsync(ct);
    return Results.Ok(items);
});
iotmate.MapPost("/conversations", async (IoTMateDbContext db, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var conversation = new Conversation { UserId = principal.GetUserId(), Title = "新会话" };
    db.Conversations.Add(conversation);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/api/iotmate/conversations/{conversation.Id}", new ConversationSummary(conversation.Id, conversation.Title, conversation.CreatedAt, conversation.UpdatedAt));
});
iotmate.MapPatch("/conversations/{id:guid}", async (Guid id, UpdateConversationRequest request, IoTMateDbContext db, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var title = request.Title?.Trim();
    if (string.IsNullOrWhiteSpace(title)) return Results.BadRequest(new { message = "会话名称不能为空。" });
    var conversation = await db.Conversations.SingleOrDefaultAsync(item => item.Id == id && item.UserId == principal.GetUserId(), ct);
    if (conversation is null) return Results.NotFound();
    conversation.Title = title.Length > 80 ? title[..80] : title;
    conversation.UpdatedAt = DateTimeOffset.UtcNow;
    await db.SaveChangesAsync(ct);
    return Results.Ok(new ConversationSummary(conversation.Id, conversation.Title, conversation.CreatedAt, conversation.UpdatedAt));
});
iotmate.MapGet("/conversations/{id:guid}", async (Guid id, IoTMateDbContext db, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var userId = principal.GetUserId();
    var conversation = await db.Conversations.AsNoTracking()
        .Include(item => item.Messages)
        .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, ct);
    return conversation is null ? Results.NotFound() : Results.Ok(ConversationDto.From(conversation));
});
iotmate.MapDelete("/conversations/{id:guid}", async (Guid id, IoTMateDbContext db, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var conversation = await db.Conversations.SingleOrDefaultAsync(item => item.Id == id && item.UserId == principal.GetUserId(), ct);
    if (conversation is null) return Results.NotFound();
    db.Conversations.Remove(conversation);
    await db.SaveChangesAsync(ct);
    return Results.NoContent();
});
iotmate.MapGet("/prompt-library", async (HttpRequest request, IoTMateDbContext db, CancellationToken ct) =>
{
    var kind = request.Query["kind"].ToString().Trim().ToLowerInvariant();
    if (kind is not ("writing" or "image")) return Results.BadRequest(new { message = "提示词库类型无效。" });

    var search = request.Query["search"].ToString().Trim().ToLowerInvariant();
    var category = request.Query["category"].ToString().Trim();
    var page = int.TryParse(request.Query["page"], out var parsedPage) ? Math.Max(1, parsedPage) : 1;
    var pageSize = int.TryParse(request.Query["pageSize"], out var parsedPageSize) ? Math.Clamp(parsedPageSize, 1, 24) : 12;
    var filtered = db.PromptLibraryItems.AsNoTracking().Where(item => item.Kind == kind);
    if (!string.IsNullOrWhiteSpace(search)) filtered = filtered.Where(item => item.SearchText.Contains(search));
    if (!string.IsNullOrWhiteSpace(category)) filtered = filtered.Where(item => item.Category == category);

    var total = await filtered.CountAsync(ct);
    var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
    page = Math.Min(page, pages);
    var items = await filtered
        .OrderByDescending(item => item.Featured)
        .ThenBy(item => item.Title)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(item => new PromptLibraryItemDto(item.Id, item.Kind, item.Title, item.Description, item.Prompt, item.Category, item.Source, item.SourceUrl, item.License, item.PreviewImageUrl, item.Featured))
        .ToListAsync(ct);
    var categories = await db.PromptLibraryItems.AsNoTracking()
        .Where(item => item.Kind == kind && item.Category != string.Empty)
        .Select(item => item.Category)
        .Distinct()
        .OrderBy(item => item)
        .ToListAsync(ct);
    return Results.Ok(new PromptLibraryPageDto(items, total, page, pageSize, pages, categories));
});
iotmate.MapGet("/pose-library", async (IoTMateDbContext db, CancellationToken ct) => Results.Ok(new
{
    referenceInput = "selected-image-model",
    items = (await PoseLibrary.ListAsync(db, ct)).Select(item => new PoseLibraryItemDto(
        item.Id,
        item.Title,
        item.Category,
        item.Description,
        item.Prompt,
        item.PreviewUrl ?? $"/api/iotmate/poses/{item.Id}/reference",
        item.GroupId, item.Angle, item.Series, item.SourceUrl, item.OriginalUrl)),
}));
iotmate.MapGet("/catalog", () => Results.Ok(StudioCatalog.Snapshot()));
iotmate.MapGet("/poses/{id}/reference", (string id) =>
{
    var pose = PoseLibrary.Find(id);
    if (pose is null) return Results.NotFound();
    var path = PoseLibrary.ReferencePath(pose);
    return File.Exists(path) ? Results.File(path, "image/png", enableRangeProcessing: true) : Results.NotFound();
});
iotmate.MapPost("/conversations/{id:guid}/generate", async (HttpContext context, Guid id, GenerateRequest request, IoTMateDbContext db, Sub2ApiSessionService sessions, Sub2ApiClient client, Microsoft.Extensions.Options.IOptions<IoTMateGenerationOptions> generationOptions, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var plan = await context.RequestServices.GetRequiredService<IoTMatePlatform>().PrepareAsync(context, request, ct);
    if (plan != null) context.Response.Headers["X-IoTMate-References"] = plan.References.ToString();
    var acceptsEventStream = context.Request.Headers.Accept.Any(value => value?.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase) == true);
    if (acceptsEventStream && request.Mode == "chat")
    {
        await GenerationEndpoints.StreamChatAsync(context, id, request, db, sessions, client, principal.GetUserId(), ct, plan);
        return Results.Empty;
    }
    return await GenerationEndpoints.GenerateAsync(id, request, db, sessions, client, generationOptions, principal.GetUserId(), ct, plan);
});
iotmate.MapGet("/images/{id:guid}", async (Guid id, IoTMateDbContext db, ClaimsPrincipal principal, CancellationToken ct) =>
{
    var asset = await db.ImageAssets.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && item.UserId == principal.GetUserId(), ct);
    return asset is null ? Results.NotFound() : Results.File(asset.Data, asset.ContentType, enableRangeProcessing: true);
});

app.MapMethods("/v1/{**path}", ["GET", "POST", "PUT", "PATCH", "DELETE"], async (HttpContext context, Sub2ApiProxy proxy, string? path, CancellationToken ct) =>
{
    if (!(context.User.Identity?.IsAuthenticated ?? false)) return Results.Unauthorized();
    return await proxy.ForwardAuthorizedAsync(path ?? string.Empty, context, ct);
});

app.MapMethods("/api/sonnet/{**path}", ["GET", "POST", "PUT", "PATCH", "DELETE"], async (HttpContext context, Sub2ApiProxy proxy, string path, CancellationToken ct) =>
{
    if (!(context.User.Identity?.IsAuthenticated ?? false)) return Results.Unauthorized();
    return await proxy.ForwardAuthorizedAsync(path, context, ct);
});

app.Run();

public sealed record RemoteIdentity(long Subject, string Email);
public sealed record LoginRequest(string Email, string Password);
public sealed record EmbeddedLoginRequest(
    [property: System.Text.Json.Serialization.JsonPropertyName("access_token")] string AccessToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("user_id")] long? UserId,
    [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")] int? ExpiresIn);
public sealed record RegisterRequest(string Email, string Password, [property: System.Text.Json.Serialization.JsonPropertyName("invitation_code")] string? InvitationCode, [property: System.Text.Json.Serialization.JsonPropertyName("verify_code")] string? VerifyCode);
public sealed record TwoFactorLoginRequest([property: System.Text.Json.Serialization.JsonPropertyName("temp_token")] string TempToken, [property: System.Text.Json.Serialization.JsonPropertyName("totp_code")] string TotpCode);
public sealed record EmailRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Token, [property: System.Text.Json.Serialization.JsonPropertyName("new_password")] string NewPassword);
public sealed record GenerateRequest(
    string Prompt,
    string Mode,
    string Model,
    string? Reasoning,
    string? PoseId = null,
    bool IncludePoseReference = false,
    string? Size = null,
    string? ImageModel = null,
    string? Domain = null,
    bool Writing = false);
public sealed record UpdateConversationRequest(string? Title);
public sealed record ConversationSummary(Guid Id, string Title, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record PromptLibraryItemDto(string Id, string Kind, string Title, string Description, string Prompt, string Category, string Source, string SourceUrl, string License, string? PreviewImageUrl, bool Featured);
public sealed record PromptLibraryPageDto(IReadOnlyList<PromptLibraryItemDto> Items, int Total, int Page, int PageSize, int Pages, IReadOnlyList<string> Categories);
public sealed record PoseLibraryItemDto(string Id, string Title, string Category, string Description, string Prompt, string ReferenceImageUrl,
    string? GroupId = null, string? Angle = null, string? Series = null, string? SourceUrl = null, string? OriginalUrl = null);
public sealed record ApiEnvelope<T>(int Code, T? Data, string? Message)
{
    public static ApiEnvelope<T> Ok(T data) => new(0, data, null);
}
public sealed record ApiEnvelope(int Code, object? Data, string? Message)
{
    public static ApiEnvelope<T> Ok<T>(T data) => new(0, data, null);
}

internal static class PrincipalExtensions
{
    public static string GetUserId(this ClaimsPrincipal principal)
        => principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("当前会话缺少用户标识。");
}
