using IoTMate.Contracts;
using IoTMate.Core;

var builder = WebApplication.CreateSlimBuilder(args);
var app = builder.Build();
string webRoot = app.Environment.WebRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot");

app.Use(async (context, next) =>
{
    if (context.Request.Path == "/docs/" || context.Request.Path == "/download/")
    {
        string page = context.Request.Path == "/docs/" ? "docs/index.html" : "download/index.html";
        string filePath = Path.Combine(webRoot, page.Replace('/', Path.DirectorySeparatorChar));
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(await File.ReadAllTextAsync(filePath).ConfigureAwait(false));
        return;
    }

    if (context.Request.Path == "/docs")
    {
        context.Response.Redirect("/docs/");
        return;
    }

    if (context.Request.Path == "/download")
    {
        context.Response.Redirect("/download/");
        return;
    }

    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Text("ok", "text/plain"));
app.MapGet("/api/version", () => Results.Text(
    "{\"name\":\"IoTMate\",\"domain\":\"iotmate.net\",\"version\":\"0.1.0-dev\",\"maturity\":\"planned\",\"clientRole\":\"primary engineering workspace\",\"portalRole\":\"portal, downloads, documentation, sync and backup controls\"}",
    "application/json"));
app.MapGet("/api/product", () => Results.Text(
    "{\"name\":\"IoTMate\",\"domain\":\"iotmate.net\",\"version\":\"0.1.0-dev\",\"maturity\":\"planned\",\"clientRole\":\"The native client is the primary engineering workspace.\",\"portalRole\":\"The portal provides downloads, documentation, selected sync and backup controls.\"}",
    "application/json"));
app.MapFallbackToFile("index.html");

app.Run();
