using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IoTMate.Contracts;

namespace IoTMate.Portal.Platform;

internal static class KnowledgeImport
{
    private const int MaxText = 120_000;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly HashSet<string> SonnetDbExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".tsv", ".rst", ".adoc", ".json", ".xml",
        ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".xlsb",
        ".odt", ".ods", ".odp", ".rtf", ".epub", ".mobi", ".azw", ".azw3",
        ".prc", ".fb2", ".chm", ".html", ".htm", ".xhtml", ".png", ".jpeg",
        ".jpg", ".bmp", ".gif", ".webp", ".zip"
    };
    private static readonly string[] Exclusions =
        ["bin", "obj", "dist", "build", "node_modules", "target", "logs", "secrets", "credentials", "weights", "vendor", "models"];
    private static readonly Regex Sensitive = new(
        @"-----BEGIN [^-]*PRIVATE KEY|(?:password|passwd|access_token|api[_-]?key|client_secret|secret_key|密码)\s*[""']?\s*[:=]\s*\S|(?:https?|ssh)://[^/\s]+@|\b(?:sk-|ghp_|github_pat_)[\w-]{15,}|bearer\s+[\w.-]{12,}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(250));

    internal static Entry Prepare(Submission input, Catalog catalog, string author, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 120 || input.Title.Any(char.IsControl) ||
            input.Kind is not ("prompt" or "example" or "template" or "standard" or "document" or "skill" or "image" or "git") ||
            input.Mode is not ("chat" or "write" or "image" or "engineering" or "all") ||
            input.ProjectType != null && !EngineeringCatalog.ProjectTypes.Any(p => p.Id == input.ProjectType) ||
            input.Domain != "*" && !catalog.Domains.Any(d => d.Id == input.Domain) ||
            input.Visibility is not ("internal" or "private" or "public") || input.Source?.Length > 500)
            throw new PlatformException("请核对标题、类别、用途、领域、项目类型和可见范围。");
        var members = input.Visibility == "private" ? input.Members?.Distinct().ToArray() ?? [] : [];
        if (input.Visibility == "private" && members.Length is 0 or > 100 ||
            members.Any(id => !catalog.Users.Any(x => x.Id == id)))
            throw new PlatformException("私有资料需指定 1 至 100 个有效用户。");

        var previous = catalog.Entries.FirstOrDefault(x => x.Id == input.Id);
        string? file = input.Filename ?? previous?.Filename;
        if (file?.Length > 180 || file != null && !SafePath(file, single: true))
            throw new PlatformException("文件名不合法或命中排除规则。");
        string body = input.Text?.Trim() ?? "";
        if (body.Length > MaxText || input.Base64?.Length > 4_194_304) throw new PlatformException("单条资料超限。");
        byte[] data;
        try { data = Convert.FromBase64String(input.Base64 ?? ""); }
        catch (FormatException) { throw new PlatformException("文件编码无效。"); }
        if ((data.Length == 0) != (file == null)) throw new PlatformException("请选择非空文件。");
        string ext = Path.GetExtension(file)?.ToLowerInvariant() ?? "";
        string? image = null;
        if (input.Kind == "git")
        {
            if (ext != ".zip" || !Uri.TryCreate(input.Source, UriKind.Absolute, out var repo) || repo.Scheme != "https" ||
                repo.UserInfo.Length + repo.Query.Length + repo.Fragment.Length != 0 || input.Commit?.Length is not (40 or 64) ||
                !input.Commit.All(char.IsAsciiHexDigit))
                throw new PlatformException("仓库需无凭据的 HTTPS 地址、完整提交号和对应的 Git ZIP 快照。");
            if (body.Length == 0)
                body = $"SonnetDB 仓库源：{file}";
        }
        else if (input.Kind == "image")
        {
            if (input.Mode != "image" || body.Length == 0)
                throw new PlatformException("样图需选择作图用途并填写画面描述或提示词。");
            var type = ext switch
            {
                ".png" when data.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) => "png",
                ".jpeg" or ".jpg" when data.AsSpan().StartsWith(new byte[] { 255, 216, 255 }) => "jpeg",
                _ => throw new PlatformException("仅支持 PNG 或 JPEG 样图。")
            };
            image = $"data:image/{type};base64,{Convert.ToBase64String(data)}";
        }
        else if (data.Length != 0)
        {
            if (!SonnetDbExtensions.Contains(ext))
                throw new PlatformException("文件格式交给 SonnetDB DocumentParsing 处理，当前扩展名不在允许清单内。");
            if (body.Length == 0)
                body = $"SonnetDB 文档源：{file}";
        }

        ct.ThrowIfCancellationRequested();
        body = body.Trim();
        if (body.Length is < 1 or > MaxText || body.Contains('\0') ||
            Sensitive.IsMatch($"{input.Title}\n{input.Source}\n{body}"))
            throw new PlatformException("正文为空、超过 12 万字、包含二进制内容或疑似凭据，请脱敏后提交。");
        if (input.Id != null && (previous == null || previous.Version != input.Version))
            throw new PlatformException("版本已变化，请重新读取。", 409);
        var digest = Convert.ToHexStringLower(SHA256.HashData(data.Length == 0 ? Utf8.GetBytes(body) : data));
        return new(input.Id ?? Guid.NewGuid().ToString("N"), (previous?.Version ?? 0) + 1, input.Title.Trim(),
            input.Kind, input.Mode, input.Domain, input.ProjectType, input.Visibility, members, body, input.Source,
            input.Kind == "git" ? input.Commit : null, file, digest, image, "pending", author, null, null,
            DateTimeOffset.UtcNow, previous?.AttachmentPath);
    }

    private static bool SafePath(string path, bool single = false)
    {
        if (path.Length is 0 or > 320 || path.IndexOfAny(['\\', ':', '\0']) >= 0 || path.Any(char.IsControl)) return false;
        var parts = path.ToLowerInvariant().Split('/');
        return (!single || parts.Length == 1) && parts.Length <= 16 &&
            parts.All(p => p.Length > 0 && !p.StartsWith('.') && !Exclusions.Contains(p)
                && !p.Contains("secret") && !p.Contains("credential") && !p.Contains("password") && !p.StartsWith("id_rsa"));
    }

}
