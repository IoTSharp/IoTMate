using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public static class PromptLibrarySeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task SeedAsync(IoTMateDbContext db, ILogger logger, CancellationToken ct)
    {
        if (await db.PromptLibraryItems.AnyAsync(ct))
        {
            return;
        }

        var path = Path.Combine(AppContext.BaseDirectory, "SeedData", "prompt-library.json");
        if (!File.Exists(path))
        {
            logger.LogWarning("IoTMate prompt library seed file was not found at {Path}.", path);
            return;
        }

        await using var stream = File.OpenRead(path);
        var rows = await JsonSerializer.DeserializeAsync<List<PromptLibrarySeedRow>>(stream, JsonOptions, ct) ?? [];
        var items = rows
            .Where(item => !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.Prompt))
            .Select(item => new PromptLibraryItem
            {
                Id = item.Id.Trim(),
                Kind = item.Kind.Trim().ToLowerInvariant(),
                Title = item.Title.Trim(),
                Description = item.Description.Trim(),
                Prompt = item.Prompt.Trim(),
                Category = item.Category.Trim(),
                Source = item.Source.Trim(),
                SourceUrl = item.SourceUrl.Trim(),
                License = item.License.Trim(),
                PreviewImageUrl = string.IsNullOrWhiteSpace(item.PreviewImageUrl) ? null : item.PreviewImageUrl.Trim(),
                SearchText = string.Join('\n', item.Title, item.Description, item.Prompt, item.Category, item.Source).ToLowerInvariant(),
                Featured = item.Featured,
            })
            .ToList();

        if (items.Count == 0)
        {
            logger.LogWarning("IoTMate prompt library seed file contained no usable records.");
            return;
        }

        db.PromptLibraryItems.AddRange(items);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} IoTMate prompt library records.", items.Count);
    }

    private sealed record PromptLibrarySeedRow(
        string Id,
        string Kind,
        string Title,
        string Description,
        string Prompt,
        string Category,
        string Source,
        string SourceUrl,
        string License,
        string? PreviewImageUrl,
        bool Featured);
}
