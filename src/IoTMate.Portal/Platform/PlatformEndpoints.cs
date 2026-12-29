using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using IoTMate.Contracts;
using Microsoft.AspNetCore.RateLimiting;

namespace IoTMate.Portal.Platform;

internal static class PlatformEndpoints
{
    internal static void AddPlatform(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, PlatformJson.Default));
        services.AddSingleton<PlatformStore>();
        services.AddSingleton<PlatformSessions>();
        services.AddSingleton<KnowledgeIndex>();
        services.AddSingleton<KnowledgeService>();
        services.AddHttpClient("sonnetdb", client =>
        {
            client.Timeout = TimeSpan.FromMinutes(3);
            client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false
        });
        services.AddSingleton<OnlineBridge>();
        services.AddHttpClient("online", c =>
        {
            c.Timeout = TimeSpan.FromSeconds(90);
            c.MaxResponseContentBufferSize = 16 * 1024 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false
        });
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.AddFixedWindowLimiter("login", settings =>
            {
                settings.PermitLimit = 30;
                settings.Window = TimeSpan.FromMinutes(1);
                settings.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            });
        });
    }

    internal static void MapPlatform(this WebApplication app)
    {
        app.UseRateLimiter();
        app.Use(async (ctx, next) =>
        {
            if (!ctx.Request.Path.StartsWithSegments("/api/platform"))
            {
                await next();
                return;
            }
            ctx.Response.Headers.CacheControl = "no-store";
            if (!HttpMethods.IsGet(ctx.Request.Method) &&
                (ctx.Request.Headers["X-IoTMate-Request"] != "1" || ctx.Request.Headers["Sec-Fetch-Site"] == "cross-site"))
            {
                ctx.Response.StatusCode = 403;
                return;
            }
            if (ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = ctx.Request.Path.StartsWithSegments("/api/platform/admin/entries") ? 5_500_000 : 90_000;
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
            deadline.CancelAfter(TimeSpan.FromSeconds(110));
            ctx.RequestAborted = deadline.Token;
            try { await next(); }
            catch (Exception error) when (!ctx.Response.HasStarted)
            {
                var problem = error switch
                {
                    PlatformException e => e,
                    BadHttpRequestException e => new PlatformException("请求格式错误或数据超限。", e.StatusCode),
                    InvalidDataException or DecoderFallbackException or System.Xml.XmlException =>
                        new PlatformException("数据格式无法识别，请检查文件编码和内容。"),
                    OperationCanceledException => new PlatformException("操作超时，请刷新确认结果。", 504),
                    _ => new PlatformException("操作未完成，请检查服务和存储配置后刷新。", 503)
                };
                if (problem.Status == 503) app.Logger.LogError("Platform operation failed ({ErrorType})", error.GetType().Name);
                ctx.Response.StatusCode = problem.Status;
                ctx.Response.ContentType = "application/json";
                await JsonSerializer.SerializeAsync(ctx.Response.Body, new PlatformError(problem.Message), PlatformJson.Default.PlatformError);
            }
        });

        var api = app.MapGroup("/api/platform");
        api.MapPost("/login", async (Login data, PlatformStore store, PlatformSessions sessions,
            OnlineBridge online, HttpContext ctx, CancellationToken ct) =>
        {
            var user = store.Authenticate(data);
            string? onlineCookie = await online.SignIn(ctx, user, ct);
            sessions.Issue(ctx, user, onlineCookie is not null, onlineCookie);
            return new AccountView(user.Profile, store.Current.Domains);
        }).RequireRateLimiting("login");
        api.MapPost("/connect", async (HttpContext ctx, PlatformSessions sessions, OnlineBridge online,
            PlatformStore store, CancellationToken ct) =>
        {
            var user = store.Federate(await online.Verify(ctx, ct));
            sessions.Issue(ctx, user, true);
            return new AccountView(user.Profile, store.Current.Domains);
        });
        api.MapPost("/link", async (HttpContext ctx, PlatformSessions sessions, OnlineBridge online,
            PlatformStore store, CancellationToken ct) =>
        {
            var local = sessions.Require(ctx);
            var user = store.Federate(await online.Verify(ctx, ct), local);
            sessions.Issue(ctx, user, true);
            return new AccountView(user.Profile, store.Current.Domains);
        });
        api.MapPost("/logout", (PlatformSessions sessions, HttpContext ctx) =>
        {
            sessions.End(ctx);
            return Results.NoContent();
        });
        api.MapGet("/me", (HttpContext ctx, PlatformSessions sessions, PlatformStore store) =>
            new AccountView(sessions.Require(ctx).Profile, store.Current.Domains));
        api.MapPost("/domain", (DomainChoice choice, HttpContext ctx, PlatformSessions sessions, PlatformStore store) =>
            store.Prefer(sessions.Require(ctx).Id, choice.Domain).Profile);
        api.MapPost("/password", (PasswordUpdate update, HttpContext ctx, PlatformSessions sessions, PlatformStore store) =>
            store.SetPassword(sessions.Require(ctx).Id, update).Profile);
        api.MapPost("/assist", async (AssistantQuery request, HttpContext ctx, PlatformSessions sessions,
            OnlineBridge online, KnowledgeService knowledge, CancellationToken ct) =>
        {
            var user = sessions.Require(ctx, shared: true);
            if (user.Subject != (await online.Verify(ctx, ct)).Subject) throw new PlatformException("账户不匹配。", 401);
            var plan = await knowledge.Compose(user, request, true, ct);
            return await online.Ask(ctx, request, plan, ct);
        });

        // Only the trusted online service receives raw context. Never expose this route at the public edge.
        api.MapPost("/internal/access", (RemoteMember identity, HttpContext ctx, IConfiguration config, PlatformStore store) =>
        {
            if (!PlatformSessions.Trusted(ctx, config)) throw new PlatformException("未授权。", 403);
            store.Federate(identity);
            return Results.NoContent();
        });
        api.MapPost("/internal/context", async (ContextRequest input, HttpContext ctx, IConfiguration config,
            PlatformStore store, KnowledgeService knowledge, CancellationToken ct) =>
        {
            if (!PlatformSessions.Trusted(ctx, config)) throw new PlatformException("未授权。", 403);
            return await knowledge.Compose(store.Federate(input.Member), input.Query, false, ct);
        });

        var admin = api.MapGroup("/admin");
        admin.AddEndpointFilter(async (ctx, next) =>
        {
            ctx.HttpContext.RequestServices.GetRequiredService<PlatformSessions>().Require(ctx.HttpContext, admin: true);
            return await next(ctx);
        });
        admin.MapGet("/dashboard", (PlatformStore store) =>
        {
            var snapshot = store.Current;
            return new Dashboard(snapshot.Users.Select(u => new UserRow(u.Profile, u.Version)).ToArray(),
                snapshot.Domains, EngineeringCatalog.ProjectTypes.ToArray(), snapshot.Entries);
        });
        admin.MapPost("/users", (Login data, PlatformStore store) => store.Create(data).Profile);
        admin.MapPost("/users/{id}", (string id, UserChange data, HttpContext ctx, PlatformSessions sessions,
            PlatformStore store) => store.Update(id, data, sessions.Require(ctx, true).Id).Profile);
        admin.MapPost("/domains", (DomainChoice input, PlatformStore store) =>
        {
            store.AddDomain(input.Domain);
            return Results.NoContent();
        });
        admin.MapPost("/entries", (Submission data, HttpContext ctx, PlatformSessions sessions,
            KnowledgeService service, CancellationToken ct) => service.Submit(data, sessions.Require(ctx, true), ct));
        admin.MapPost("/entries/{id}/review", (string id, Review review, HttpContext ctx, PlatformSessions sessions,
            KnowledgeService service, CancellationToken ct) => service.ReviewAsync(id, review, sessions.Require(ctx, true), ct));
    }
}
