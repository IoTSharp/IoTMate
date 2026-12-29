using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public static class PoseGalleryImport
{
    private const string Source = "https://ai-pose-gallery.pages.dev/";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Dictionary<string, string> Angles = new()
    {
        ["正面"] = "正面", ["上から"] = "俯视", ["下から"] = "仰视", ["横"] = "侧面", ["斜め"] = "斜侧面",
    };
    private static readonly Dictionary<string, string> Series = new()
    {
        ["全身1人・セクシー系"] = "单人全身·曲线", ["全身1人・標準系"] = "单人全身·标准",
        ["上半身1人"] = "单人半身", ["2人絡み"] = "双人互动",
    };
    private static readonly Dictionary<string, string> Categories = new()
    {
        ["立ち"] = "站姿", ["座り"] = "坐姿", ["膝立ち・四つん這い"] = "跪姿与四肢支撑", ["寝そべり"] = "躺卧",
        ["特殊"] = "特殊动作", ["膝立ち"] = "跪姿", ["横座り・女の子座り"] = "侧坐与折腿坐", ["しゃがみ"] = "蹲姿",
        ["前かがみ"] = "前倾", ["のけぞり・反り"] = "后仰", ["ひねり"] = "扭转", ["かわいい系"] = "可爱动作",
        ["胸寄せ・谷間強調系"] = "胸前手臂动作", ["セクシー・露骨寄り系"] = "表现性半身动作", ["立位"] = "双人站姿",
        ["顔寄せ系"] = "面部靠近", ["正常位"] = "双人仰卧", ["後背位"] = "双人背向支撑", ["座位"] = "双人坐姿",
        ["背面座位"] = "双人背向坐姿", ["騎乗位"] = "双人跨坐", ["側位"] = "双人侧卧", ["対面座位"] = "双人相向坐姿",
        ["立位密着"] = "双人站立靠近", ["座位密着"] = "双人坐姿靠近", ["密着"] = "双人靠近",
    };

    public static async Task EnsureSchemaAsync(IoTMateDbContext db, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "PoseLibraryItems" (
                "Id" STRING NOT NULL, "GroupId" STRING NOT NULL, "Title" STRING NOT NULL,
                "Category" STRING NOT NULL, "Series" STRING NOT NULL, "Angle" STRING NOT NULL,
                "OriginalTitle" STRING NOT NULL, "Prompt" STRING NOT NULL, "SourceUrl" STRING NOT NULL,
                "OriginalUrl" STRING NOT NULL, "PreviewUrl" STRING NOT NULL, "SourceSha256" STRING NOT NULL,
                "UsageTerms" STRING NOT NULL, "ReferenceSha256" STRING NOT NULL, "ImportedAt" STRING NOT NULL,
                PRIMARY KEY ("Id")
            )
            """, ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "PoseReferenceImages" (
                "Id" STRING NOT NULL, "Sha256" STRING NOT NULL, "Data" BLOB NOT NULL, PRIMARY KEY ("Id")
            )
            """, ct);
    }

    public static async Task RunAsync(IoTMateDbContext db, string directory, bool verifyOnly, CancellationToken ct)
    {
        directory = Path.GetFullPath(directory);
        var catalogue = JsonSerializer.Deserialize<Catalogue>(await File.ReadAllTextAsync(Path.Combine(directory, "catalog.json"), ct), JsonOptions)
            ?? throw new InvalidDataException("Catalogue missing.");
        var downloads = JsonSerializer.Deserialize<Downloads>(await File.ReadAllTextAsync(Path.Combine(directory, "downloads.json"), ct), JsonOptions)
            ?? throw new InvalidDataException("Download manifest missing.");
        if (catalogue.SourceUrl != Source || catalogue.Items.Length is < 1 or > 2000 ||
            catalogue.VariantCount != catalogue.Items.Length || catalogue.PoseCount != catalogue.Items.Select(row => row.GroupId).Distinct().Count() ||
            catalogue.Items.Select(row => row.Id).Distinct().Count() != catalogue.Items.Length ||
            !downloads.Complete || downloads.Items.Count != catalogue.Items.Length || catalogue.Terms.Length == 0)
            throw new InvalidDataException("Incomplete or inconsistent catalogue.");
        var sourceHash = Hash(await File.ReadAllBytesAsync(Path.Combine(directory, "source.html"), ct));
        if (sourceHash != catalogue.SourceSha256) throw new InvalidDataException("Source snapshot hash mismatch.");
        var translationPath = Path.Combine(directory, "titles.zh-CN.json");
        var titles = File.Exists(translationPath)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(translationPath, ct), JsonOptions)!
            : new Dictionary<string, string>();

        // Validate every file before the first database write. No network or model requests here.
        foreach (var row in catalogue.Items)
        {
            ct.ThrowIfCancellationRequested();
            if (!Regex.IsMatch(row.SourceId, "^[A-Za-z0-9_]{1,100}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)) ||
                row.Id != "pose-db-01-" + row.SourceId || row.ReferenceFile != row.SourceId + ".png" ||
                row.OriginalUrl != Source + "img/" + row.ReferenceFile || row.PreviewUrl != Source + "thumbs/" + row.SourceId + ".jpg" ||
                row.SourceUrl != Source || !Angles.ContainsKey(row.Angle) || !Series.ContainsKey(row.Series) || !Categories.ContainsKey(row.Category) ||
                !downloads.Items.TryGetValue(row.SourceId, out var reference) || reference.Size is < 24 or > 8388608)
                throw new InvalidDataException("Invalid source entry: " + row.Id);
            var bytes = await ReadReferenceAsync(directory, row, ct);
            if (bytes.LongLength != reference.Size || Hash(bytes) != reference.Sha256 || !bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                throw new InvalidDataException("Reference hash/signature mismatch: " + row.Id);
        }
        if (!verifyOnly) await EnsureSchemaAsync(db, ct);
        var imported = 0;
        var skipped = 0;
        long totalBytes = 0;
        foreach (var row in catalogue.Items)
        {
            ct.ThrowIfCancellationRequested();
            var reference = downloads.Items[row.SourceId];
            var stored = await db.PoseLibraryItems.AsNoTracking().SingleOrDefaultAsync(item => item.Id == row.Id, ct);
            var image = await db.PoseReferenceImages.AsNoTracking().SingleOrDefaultAsync(item => item.Id == row.Id, ct);
            if (stored is not null || image is not null)
            {
                if (stored is null || image is null || stored.SourceSha256 != sourceHash || stored.ReferenceSha256 != reference.Sha256 ||
                    image.Sha256 != reference.Sha256 || image.Data.LongLength != reference.Size || Hash(image.Data) != reference.Sha256)
                    throw new InvalidDataException("Existing entry conflicts; no overwrite: " + row.Id);
                skipped++;
            }
            else
            {
                if (verifyOnly) throw new InvalidDataException("Database reference missing: " + row.Id);
                var title = titles.GetValueOrDefault(row.GroupId, row.Title);
                var category = Categories[row.Category];
                var angle = Angles[row.Angle];
                db.PoseLibraryItems.Add(new PoseLibraryItem
                {
                    Id = row.Id, GroupId = row.GroupId, Title = title + " · " + angle, Category = category,
                    Series = Series[row.Series], Angle = angle, OriginalTitle = row.Title,
                    Prompt = $"动作参考：{title}。{Series[row.Series]}，{category}，{angle}机位。人物外观、服装、商品和背景遵循用户要求。",
                    SourceUrl = Source, OriginalUrl = row.OriginalUrl, PreviewUrl = row.PreviewUrl,
                    SourceSha256 = sourceHash, UsageTerms = string.Join('\n', catalogue.Terms),
                    ReferenceSha256 = reference.Sha256, ImportedAt = DateTimeOffset.UtcNow.ToString("O"),
                });
                db.PoseReferenceImages.Add(new PoseReferenceImage { Id = row.Id, Sha256 = reference.Sha256, Data = await ReadReferenceAsync(directory, row, ct) });
                await SaveWithCheckpointBackpressureAsync(db, row.Id, ct);
                db.ChangeTracker.Clear();
                imported++;
            }
            totalBytes += reference.Size;
            if ((imported + skipped) % 50 == 0) Console.WriteLine(JsonSerializer.Serialize(new { processed = imported + skipped, total = catalogue.Items.Length }, JsonOptions));
        }
        Console.WriteLine(JsonSerializer.Serialize(new { status = "PASS", verifyOnly, imported, skipped,
            poseCount = catalogue.PoseCount, variantCount = catalogue.VariantCount, totalBytes, sourceSha256 = sourceHash }, JsonOptions));
    }

    private static async Task<byte[]> ReadReferenceAsync(string directory, Entry row, CancellationToken ct)
    {
        var path = Path.Combine(directory, "references", row.ReferenceFile);
        if (new FileInfo(path).Length is < 24 or > 8388608) throw new InvalidDataException("Reference size out of bounds.");
        return await File.ReadAllBytesAsync(path, ct);
    }
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public static async Task InspectAsync(IoTMateDbContext db, CancellationToken ct)
    {
        var ids = await db.PoseLibraryItems.AsNoTracking().OrderBy(item => item.Id).Select(item => item.Id).Take(2001).ToListAsync(ct);
        var references = await db.PoseReferenceImages.AsNoTracking().Select(item => item.Id).Take(2001).ToListAsync(ct);
        Console.WriteLine(JsonSerializer.Serialize(new { status = "READ_ONLY", metadataCount = ids.Count, referenceCount = references.Count,
            matchingIds = ids.ToHashSet().SetEquals(references), first = ids.FirstOrDefault(), last = ids.LastOrDefault() }, JsonOptions));
    }

    private static async Task SaveWithCheckpointBackpressureAsync(IoTMateDbContext db, string id, CancellationToken ct)
    {
        // Only this explicit pre-WAL rejection is safe to retry. Timeouts, transport
        // failures, other SQL errors and unknown commit outcomes must escape.
        const string rejectedBeforeWal = "KV atomic mutation batch was rejected before WAL append because it exceeds the current checkpoint budget; retry after checkpoint completion.";
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try { await db.SaveChangesAsync(ct); return; }
            catch (SonnetDB.Data.SndbServerException error) when (attempt < 4 && error.Message.Contains(rejectedBeforeWal, StringComparison.Ordinal))
            {
                if (await db.PoseLibraryItems.AsNoTracking().AnyAsync(item => item.Id == id, ct) ||
                    await db.PoseReferenceImages.AsNoTracking().AnyAsync(item => item.Id == id, ct))
                    throw new InvalidDataException("Rejected transaction has unexpected stored rows; inspect before continuing: " + id, error);
                Console.WriteLine(JsonSerializer.Serialize(new { status = "CHECKPOINT_BACKPRESSURE", id, attempt = attempt + 1, confirmedAbsent = true }, JsonOptions));
                await Task.Delay(TimeSpan.FromSeconds(1 << attempt), ct);
            }
        }
        throw new InvalidOperationException("Checkpoint retry budget exhausted.");
    }
    private sealed record Catalogue(string SourceUrl, string SourceSha256, string[] Terms, int PoseCount, int VariantCount, Entry[] Items);
    private sealed record Entry(string Id, string SourceId, string GroupId, string Title, string Category, string Series, string Angle,
        string SourceUrl, string OriginalUrl, string PreviewUrl, string ReferenceFile);
    private sealed record Downloads(bool Complete, Dictionary<string, Reference> Items);
    private sealed record Reference(string Sha256, long Size);
}
