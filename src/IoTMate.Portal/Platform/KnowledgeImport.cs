using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using IoTMate.Contracts;

namespace IoTMate.Portal.Platform;

internal static class KnowledgeImport
{
    private const int MaxText = 120_000;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly string[] TextTypes = [".txt", ".md", ".csv", ".tsv", ".rst", ".adoc"];
    private static readonly string[] CodeTypes = [".cs", ".c", ".cpp", ".h", ".rs", ".java", ".go", ".ts", ".ino", ".proto", ".st"];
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

        string? file = input.Filename;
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
            body += "\n" + ExtractArchive(data, false, ct);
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
            if (ext == ".docx") body += "\n" + ExtractArchive(data, true, ct);
            else if (TextTypes.Contains(ext)) body += "\n" + Utf8.GetString(data);
            else throw new PlatformException("暂支持 UTF-8 文本、Markdown、CSV、TSV、RST、AsciiDoc 和 DOCX。");
        }

        ct.ThrowIfCancellationRequested();
        body = body.Trim();
        if (body.Length is < 1 or > MaxText || body.Contains('\0') ||
            Sensitive.IsMatch($"{input.Title}\n{input.Source}\n{body}"))
            throw new PlatformException("正文为空、超过 12 万字、包含二进制内容或疑似凭据，请脱敏后提交。");
        var previous = catalog.Entries.FirstOrDefault(x => x.Id == input.Id);
        if (input.Id != null && (previous == null || previous.Version != input.Version))
            throw new PlatformException("版本已变化，请重新读取。", 409);
        var digest = Convert.ToHexStringLower(SHA256.HashData(data.Length == 0 ? Utf8.GetBytes(body) : data));
        return new(input.Id ?? Guid.NewGuid().ToString("N"), (previous?.Version ?? 0) + 1, input.Title.Trim(),
            input.Kind, input.Mode, input.Domain, input.ProjectType, input.Visibility, members, body, input.Source,
            input.Kind == "git" ? input.Commit : null, file, digest, image, "pending", author, null, null, DateTimeOffset.UtcNow);
    }

    private static bool SafePath(string path, bool single = false)
    {
        if (path.Length is 0 or > 320 || path.IndexOfAny(['\\', ':', '\0']) >= 0 || path.Any(char.IsControl)) return false;
        var parts = path.ToLowerInvariant().Split('/');
        return (!single || parts.Length == 1) && parts.Length <= 16 &&
            parts.All(p => p.Length > 0 && !p.StartsWith('.') && !Exclusions.Contains(p)
                && !p.Contains("secret") && !p.Contains("credential") && !p.Contains("password") && !p.StartsWith("id_rsa"));
    }

    // Never check out, execute, resolve links, or write archive paths on the server.
    private static string ExtractArchive(byte[] data, bool docx, CancellationToken ct)
    {
        using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        if (zip.Entries.Count > 1024) throw new PlatformException("压缩包最多 1024 项，请缩小范围。");
        if (docx)
        {
            var main = zip.GetEntry("word/document.xml") ?? throw new PlatformException("不是有效 DOCX。");
            if (main.Length > 2_000_000) throw new PlatformException("DOCX 主体过大。");
            using var input = main.Open();
            using var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2_000_000
            });
            var text = new StringBuilder();
            bool inText = false;
            for (int i = 0; i < 200_000; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (!reader.Read()) return text.ToString();
                if (reader.NodeType == XmlNodeType.Element) inText = reader.LocalName == "t";
                else if (reader.NodeType == XmlNodeType.Text && inText) text.Append(reader.Value);
                else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName is "p" or "tc") text.AppendLine();
                if (text.Length > MaxText) break;
            }
            throw new PlatformException("文档过长或结构过于复杂。");
        }
        var result = new StringBuilder();
        int count = 0;
        foreach (var item in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var ext = Path.GetExtension(item.Name).ToLowerInvariant();
            if (!SafePath(item.FullName) || (item.ExternalAttributes >> 16 & 0xf000) == 0xa000 ||
                !CodeTypes.Contains(ext) && !TextTypes.Contains(ext)) continue;
            if (++count > 128 || item.Length > MaxText * 4) throw new PlatformException("请选取不超过 128 个小型源文件。");
            using var input = item.Open();
            var bytes = new byte[checked((int)item.Length)];
            input.ReadExactly(bytes);
            result.AppendLine($"## {item.FullName}").AppendLine(Utf8.GetString(bytes));
            if (result.Length > MaxText) throw new PlatformException("请缩小仓库快照范围。");
        }
        return count == 0 ? throw new PlatformException("快照内未找到可用源码或文档。") : result.ToString();
    }
}
