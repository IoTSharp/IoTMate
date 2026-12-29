using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using IoTMate.Contracts;
using IoTMate.Portal.Platform;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IoTMate.Core.Tests;

public sealed class PlatformTests
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(50);

    private sealed class TestHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    [Fact]
    public async Task ApprovedKnowledgeUsesRealSonnetDbAndChecksAccessBeforeRanking()
    {
        var root = Directory.CreateTempSubdirectory("iotmate-index-");
        using var timeout = new CancellationTokenSource(Budget);
        var ct = timeout.Token;
        try
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.Configuration["Platform:Data"] = root.FullName;
            var store = new PlatformStore(builder.Configuration, builder.Environment);
            var alice = store.Federate(new(1, "alice@example.org"));
            var bob = store.Federate(new(2, "bob@example.org"));
            store.SetPassword(alice.Id, new PasswordUpdate("local-password-123"));
            Assert.Equal(alice.Id, store.Authenticate(new Login("alice@example.org", "local-password-123")).Id);
            var reviewer = store.Create(new("reviewer@example.org", Guid.NewGuid().ToString("N")), "admin");
            alice = store.Prefer(alice.Id, "transport");
            var input = new Submission("水泵报警", "standard", "engineering", "water", "hmi", "private",
                [alice.Id], "水泵压力异常应显示报警颜色、时间和确认状态。", null, null, null, null);
            var question = new AssistantQuery("水泵压力异常", "engineering", null, "hmi", "water");
            Entry approved;
            using (var index = new KnowledgeIndex(store, builder.Configuration, new TestHttpClientFactory()))
            {
                var knowledge = new KnowledgeService(store, index);
                var draft = await knowledge.Submit(input, reviewer, ct);
                Assert.Equal(0, (await knowledge.Compose(alice, question, true, ct)).References);
                approved = await knowledge.ReviewAsync(draft.Id, new("approved", 1, null), reviewer, ct);
                await Assert.ThrowsAsync<PlatformException>(() =>
                    knowledge.ReviewAsync(draft.Id, new("withdrawn", 1, null), reviewer, ct));
                var response = await knowledge.Compose(alice, question, true, ct);
                Assert.Equal("water", response.Domain);
                Assert.Equal(1, response.References);
                Assert.Contains("HMI", response.Instructions);
                Assert.Equal(0, (await knowledge.Compose(bob, question, true, ct)).References);
                Assert.Equal(0, (await knowledge.Compose(alice, question with { ProjectType = "device" }, true, ct)).References);
                Assert.Equal(0, (await knowledge.Compose(alice, question with { Mode = "image" }, true, ct)).References);
                var temporary = await knowledge.Compose(alice, question with { Domain = "energy" }, true, ct);
                Assert.Equal("energy", temporary.Domain);
                Assert.Equal(0, temporary.References);
                Assert.Equal("transport", store.Find(alice.Id).Domain);
                await Assert.ThrowsAsync<PlatformException>(() => knowledge.Compose(alice, question, false, ct));
            }
            var reopened = new PlatformStore(builder.Configuration, builder.Environment);
            using var reopenedIndex = new KnowledgeIndex(reopened, builder.Configuration, new TestHttpClientFactory());
            var restored = new KnowledgeService(reopened, reopenedIndex);
            Assert.Equal(1, (await restored.Compose(alice, question, true, ct)).References);
            await restored.ReviewAsync(approved.Id, new("withdrawn", approved.Version, "修订"), reviewer, ct);
            Assert.Equal(0, (await restored.Compose(alice, question, true, ct)).References);
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void ProjectsAndImportsRespectLocalAndPrivateBoundaries()
    {
        var prefs = EngineeringCatalog.SaveProject(new() { WorkspacePath = AppContext.BaseDirectory }, "泵房", "hmi", "water");
        Assert.Equal("hmi", EngineeringCatalog.Current(prefs)?.ProjectType);
        Assert.Throws<ArgumentException>(() => EngineeringCatalog.SaveProject(prefs, "测试", "invalid", null));
        var payload = JsonSerializer.Serialize(new AssistantQuery("画面", "engineering", null, "hmi", "water"),
            IoTMateJsonContext.Default.AssistantQuery);
        Assert.DoesNotContain("泵房", payload);
        Assert.DoesNotContain("root", payload, StringComparison.OrdinalIgnoreCase);

        static string Archive(params (string Path, string Text)[] files)
        {
            using var data = new MemoryStream();
            using (var zip = new ZipArchive(data, ZipArchiveMode.Create, true))
                foreach (var file in files)
                {
                    using var writer = new StreamWriter(zip.CreateEntry(file.Path).Open());
                    writer.Write(file.Text);
                }
            return Convert.ToBase64String(data.ToArray());
        }
        var source = new Submission("接入示例", "git", "engineering", "*", "device", "internal", [],
            null, "https://example.org/foo.git", new string('a', 40), "src.zip",
            Archive(("src/Readme.md", "guide"), ("../escape.md", "hidden"), ("secrets/key.txt", "hidden"), ("obj/main.cs", "hidden")));
        Entry Parse(Submission data) => KnowledgeImport.Prepare(data, new([], [], []), "admin", CancellationToken.None);
        var entry = Parse(source);
        Assert.Contains("SonnetDB 仓库源", entry.Text);
        Assert.DoesNotContain("hidden", entry.Text);
        Assert.Throws<PlatformException>(() => Parse(source with { Text = "password=example" }));
        Assert.Throws<PlatformException>(() => Parse(source with { Visibility = "private" }));
        var docx = source with { Kind = "document", Filename = "guide.docx", Base64 = Archive(("word/document.xml",
            "<w:document xmlns:w='example'><w:p><w:r><w:t>设备接入步骤</w:t></w:r></w:p></w:document>")) };
        Assert.Contains("SonnetDB 文档源", Parse(docx).Text);
    }

    [Fact]
    public async Task HttpBoundaryChecksAdminFederationAndModelRequest()
    {
        var root = Directory.CreateTempSubdirectory("iotmate-http-");
        using var timeout = new CancellationTokenSource(Budget);
        var ct = timeout.Token;
        var password = Guid.NewGuid().ToString("N");
        var key = Guid.NewGuid().ToString("N");
        try
        {
            await using var upstream = WebApplication.CreateSlimBuilder().Build();
            upstream.Urls.Add("http://127.0.0.1:0");
            upstream.MapGet("/api/sonnet/iotmate/profile", async (HttpContext ctx) =>
            {
                if (ctx.Request.Cookies["iotmate.session"] != "verified") { ctx.Response.StatusCode = 401; return; }
                await ctx.Response.WriteAsJsonAsync(new RemoteMember(25, "test@example.org"), PlatformJson.Default.RemoteMember, cancellationToken: ct);
            });
            upstream.MapPost("/api/sonnet/auth/iotmate/bridge", async (HttpContext ctx) =>
            {
                ctx.Response.Cookies.Append("iotmate.session", "verified", new CookieOptions { Path = "/" });
                ctx.Response.StatusCode = StatusCodes.Status204NoContent;
                await Task.CompletedTask;
            });
            upstream.MapPost("/v1/chat/completions", async (HttpContext ctx) =>
            {
                Assert.Equal("verified", ctx.Request.Cookies["iotmate.session"]);
                Assert.Null(ctx.Request.Cookies["iotmate.platform.session"]);
                var body = await ctx.Request.ReadFromJsonAsync(PlatformJson.Default.ModelInput, ct);
                Assert.Equal("system", body!.Messages[0].Role);
                Assert.Contains("HMI", body.Messages[0].Content);
                Assert.Equal("水泵画面", body.Messages[^1].Content);
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync("""{"choices":[{"message":{"content":"建议"}}]}""", ct);
            });
            await upstream.StartAsync(ct);
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.Configuration["Platform:Data"] = root.FullName;
            builder.Configuration["Platform:AdminEmail"] = "admin@example.org";
            builder.Configuration["Platform:AdminPassword"] = password;
            builder.Configuration["Platform:BridgeKey"] = key;
            builder.Configuration["Platform:OnlineUrl"] = upstream.Urls.Single();
            builder.Configuration["Platform:ChatModel"] = "test-model";
            builder.Services.AddPlatform();
            await using var app = builder.Build();
            app.MapPlatform();
            app.Urls.Add("http://127.0.0.1:0");
            await app.StartAsync(ct);
            var origin = new Uri(app.Urls.Single() + "/api/platform/");
            using var admin = new HttpClient { BaseAddress = origin };
            var cookies = new CookieContainer();
            using var client = new HttpClient(new HttpClientHandler { CookieContainer = cookies }) { BaseAddress = origin };
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync("connect", null, ct)).StatusCode);
            admin.DefaultRequestHeaders.Add("X-IoTMate-Request", "1");
            client.DefaultRequestHeaders.Add("X-IoTMate-Request", "1");
            Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("admin/dashboard", ct)).StatusCode);
            (await admin.PostAsJsonAsync("login", new Login("admin@example.org", password), PlatformJson.Default.Login, ct)).EnsureSuccessStatusCode();
            (await admin.PostAsJsonAsync("admin/users", new Login("test@example.org", password), PlatformJson.Default.Login, ct)).EnsureSuccessStatusCode();
            cookies.Add(origin, new Cookie("iotmate.session", "verified", "/"));
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("connect", null, ct)).StatusCode);
            (await client.PostAsJsonAsync("login", new Login("test@example.org", password), PlatformJson.Default.Login, ct)).EnsureSuccessStatusCode();
            (await client.PostAsync("link", null, ct)).EnsureSuccessStatusCode();
            (await client.PostAsync("connect", null, ct)).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("admin/dashboard", ct)).StatusCode);
            (await client.PostAsync("logout", null, ct)).EnsureSuccessStatusCode();
            cookies.SetCookies(origin, "iotmate.session=deleted; Max-Age=0; Path=/");
            (await client.PostAsJsonAsync("login", new Login("test@example.org", password), PlatformJson.Default.Login, ct)).EnsureSuccessStatusCode();
            var query = new AssistantQuery("水泵画面", "engineering", null, "hmi");
            var answer = await client.PostAsJsonAsync("assist", query, PlatformJson.Default.AssistantQuery, ct);
            answer.EnsureSuccessStatusCode();
            Assert.Equal("建议", (await answer.Content.ReadFromJsonAsync(PlatformJson.Default.AssistantReply, ct))!.Output);
            var input = new ContextRequest(new(25, "test@example.org"), new("画面", "chat"));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("internal/context", input, PlatformJson.Default.ContextRequest, ct)).StatusCode);
            var dashboard = await admin.GetStringAsync("admin/dashboard", ct);
            Assert.DoesNotContain("hash", dashboard, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(password, dashboard);
            var user = JsonSerializer.Deserialize(dashboard, PlatformJson.Default.Dashboard)!.Users.Single(x => x.User.Role == "user");
            (await admin.PostAsJsonAsync("admin/users/" + user.User.Id, new UserChange("user", false, user.Version), PlatformJson.Default.UserChange, ct)).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("me", ct)).StatusCode);
            client.DefaultRequestHeaders.Add("X-IoTMate-Bridge", key);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("internal/context", input, PlatformJson.Default.ContextRequest, ct)).StatusCode);
            await app.StopAsync(ct);
            await upstream.StopAsync(ct);
        }
        finally { root.Delete(true); }
    }
}
