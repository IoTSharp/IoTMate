using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using IoTMate.OnlineApi.Data;

namespace IoTMate.OnlineApi.Services;

public sealed record PoseDefinition(
    string Id,
    string Title,
    string Category,
    string Description,
    string Prompt,
    string ReferenceFile,
    string? GroupId = null,
    string? Angle = null,
    string? Series = null,
    string? SourceUrl = null,
    string? PreviewUrl = null,
    string? OriginalUrl = null,
    byte[]? ReferenceData = null);

public static class PoseLibrary
{
    // Starter references remain original IoTMate assets. Imported gallery originals
    // are private model inputs; browser previews link directly to their source.
    public static IReadOnlyList<PoseDefinition> All { get; } =
    [
        new(
            "standing",
            "站姿：一手叉腰，一臂侧伸",
            "站姿",
            "正面全身站姿；一手放在腰部，另一臂向侧面伸出，双脚自然分开。",
            "正面全身站姿。画面左侧手臂弯曲，手放在同侧腰部；画面右侧手臂向右侧伸出并轻微弯肘，手掌约为肩部高度。双脚分开，画面右侧腿向右斜伸。",
            "standing.png"),
        new(
            "seated",
            "坐姿：双手放膝上",
            "坐姿",
            "坐在简洁方凳上，双腿分开，双手自然放在膝盖上，完整显示双脚。",
            "正面全身坐姿，坐在没有靠背的简洁方凳上。上身直立，双腿分开，膝盖弯曲，两脚落地；双手分别放在两侧膝盖上。完整显示凳子和双脚。",
            "seated.png"),
        new(
            "side",
            "侧身：向画面左侧迈步",
            "侧身与行走",
            "纯侧面机位，人物朝向画面左侧，前腿迈出，后腿向后伸展。",
            "相机从人物身体的纯侧面拍摄，人物脸朝画面左侧，身体朝左。前腿向左迈出，后腿向右后方伸展；靠近镜头的手臂向左前方弯曲抬起，另一手臂向右后方摆动。全身入镜。",
            "side.png"),
        new(
            "raised",
            "举臂：一臂过头，一臂水平",
            "手臂动作",
            "正面站姿，一只手臂举过头顶，另一只手臂向侧面水平伸展。",
            "正面全身站姿。画面左侧手臂抬到头顶上方并弯曲肘部，手在头顶偏左；画面右侧手臂向右水平伸直，手、肘和肩基本同高。双腿自然分开站立。",
            "raised.png"),
    ];

    public static PoseDefinition? Find(string? id)
        => string.IsNullOrWhiteSpace(id)
            ? null
            : All.FirstOrDefault(item => string.Equals(item.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string ReferencePath(PoseDefinition pose)
        => Path.Combine(AppContext.BaseDirectory, "SeedData", "PoseLibrary", pose.ReferenceFile);

    public static async Task<IReadOnlyList<PoseDefinition>> ListAsync(IoTMateDbContext db, CancellationToken ct)
    {
        var imported = await db.PoseLibraryItems.AsNoTracking().OrderBy(item => item.GroupId).ThenBy(item => item.Angle).Take(2000).ToListAsync(ct);
        return [.. All, .. imported.Select(FromRow)];
    }

    public static async Task<PoseDefinition?> FindAsync(string? id, IoTMateDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var original = Find(id);
        if (original is not null) return original;
        id = id.Trim();
        var row = await db.PoseLibraryItems.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        return row is null ? null : FromRow(row);
    }

    public static async Task<byte[]?> LoadReferenceAsync(PoseDefinition pose, IoTMateDbContext db, CancellationToken ct)
    {
        if (pose.SourceUrl is null)
        {
            var path = ReferencePath(pose);
            return File.Exists(path) ? await File.ReadAllBytesAsync(path, ct) : null;
        }
        var image = await db.PoseReferenceImages.AsNoTracking().SingleOrDefaultAsync(item => item.Id == pose.Id, ct);
        if (image is null) return null;
        if (image.Data.Length is < 24 or > 8388608 || Convert.ToHexStringLower(SHA256.HashData(image.Data)) != image.Sha256)
            throw new InvalidDataException("姿势参考图完整性检查失败。");
        return image.Data;
    }

    private static PoseDefinition FromRow(PoseLibraryItem row) => new(row.Id, row.Title, row.Category,
        $"{row.Series}，{row.Category}，{row.Angle}机位。原始名称：{row.OriginalTitle}", row.Prompt,
        row.Id["pose-db-01-".Length..] + ".png", row.GroupId, row.Angle, row.Series, row.SourceUrl, row.PreviewUrl, row.OriginalUrl);
}
