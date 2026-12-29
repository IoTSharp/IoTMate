var builder = WebApplication.CreateSlimBuilder(args);
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Text("ok", "text/plain"));
app.MapGet("/api/version", () => Results.Text(
    "{\"name\":\"IoTMate\",\"domain\":\"iotmate.net\",\"version\":\"0.2.0-dev\",\"maturity\":\"in-progress\",\"clientRole\":\"primary engineering workspace\",\"portalRole\":\"online workbench, downloads and documentation\"}",
    "application/json"));
app.MapGet("/api/product", () => Results.Text(
    "{\"name\":\"IoTMate\",\"domain\":\"iotmate.net\",\"version\":\"0.2.0-dev\",\"maturity\":\"in-progress\",\"clientRole\":\"The native client is the primary engineering workspace.\",\"portalRole\":\"The portal links to the online workbench, client downloads and documentation.\"}",
    "application/json"));


app.Run();
