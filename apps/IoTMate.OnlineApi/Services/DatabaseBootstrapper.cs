using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using SonnetDB.Data;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public static class DatabaseBootstrapper
{
    public static async Task EnsureReadyAsync(IServiceProvider services, string connectionString, CancellationToken ct)
    {
        var connection = new SndbConnectionStringBuilder(connectionString);
        if (connection.ResolveMode() == SndbProviderMode.Remote)
        {
            using var http = new HttpClient
            {
                BaseAddress = new Uri(connection.ResolveBaseUrl()),
                DefaultRequestVersion = System.Net.HttpVersion.Version20,
                DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact,
                Timeout = TimeSpan.FromSeconds(30),
            };
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", connection.Token);
            using var response = await http.PostAsJsonAsync("v1/db", new { name = connection.ResolveDatabase() }, ct);
            response.EnsureSuccessStatusCode();
        }
        else await SndbResourceInitializer.EnsureDatabaseAsync(connectionString, "IoTMate API", ct);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IoTMateDbContext>();
        await db.Database.EnsureCreatedAsync(ct);
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "PromptLibraryItems" (
                "Id" STRING NOT NULL,
                "Kind" STRING NOT NULL,
                "Title" STRING NOT NULL,
                "Description" STRING NOT NULL,
                "Prompt" STRING NOT NULL,
                "Category" STRING NOT NULL,
                "Source" STRING NOT NULL,
                "SourceUrl" STRING NOT NULL,
                "License" STRING NOT NULL,
                "PreviewImageUrl" STRING NULL,
                "SearchText" STRING NOT NULL,
                "Featured" BOOL NOT NULL,
                PRIMARY KEY ("Id")
            )
            """, ct);
        await PromptLibrarySeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("PromptLibrarySeeder"), ct);
        await PoseGalleryImport.EnsureSchemaAsync(db, ct);
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "User", "Admin" })
        {
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));
        }
    }
}
