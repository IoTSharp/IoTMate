using IoTMate.Contracts;
using IoTMate.Core;

var builder = WebApplication.CreateSlimBuilder(args);
var app = builder.Build();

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
