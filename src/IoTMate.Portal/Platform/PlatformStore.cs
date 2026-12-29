using System.Net.Mail;
using System.Text.Json;
using IoTMate.Contracts;
using Microsoft.AspNetCore.Identity;

namespace IoTMate.Portal.Platform;

// Single writer. Readers see a complete immutable snapshot, including on a failed publish.
internal sealed class PlatformStore
{
    private readonly Lock _gate = new();
    private readonly PasswordHasher<string> _passwords = new();
    private readonly string _file;
    private volatile Catalog _catalog;
    internal string Root { get; }
    internal Catalog Current => _catalog;

    public PlatformStore(IConfiguration config, IWebHostEnvironment env)
    {
        Root = Path.GetFullPath(config["Platform:Data"] ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IoTMate", "platform"));
        if (Path.GetRelativePath(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), Root)
            is var relative && !Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar))
            throw new InvalidOperationException("平台存储必须位于静态目录以外。");
        _file = Path.Combine(Root, "catalog.json");
        _catalog = File.Exists(_file)
            ? JsonSerializer.Deserialize(File.ReadAllBytes(_file), PlatformJson.Default.Catalog)
                ?? throw new InvalidDataException("平台目录损坏。")
            : new([], [], []);
        if (_catalog.Users.All(x => x.Role != "admin") && config["Platform:AdminEmail"] is { Length: > 0 } email &&
            config["Platform:AdminPassword"] is { Length: > 0 } password)
            Create(new(email, password), "admin");
    }

    private void Commit(Catalog next)
    {
        Directory.CreateDirectory(Root);
        var temp = _file + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, next, PlatformJson.Default.Catalog);
                stream.Flush(true);
            }
            File.Move(temp, _file, true);
            _catalog = next;
        }
        finally { File.Delete(temp); }
    }

    private static string Normalize(string? email)
    {
        email = email?.Trim().ToLowerInvariant();
        if (email is not { Length: <= 254 } || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            throw new PlatformException("邮箱地址无效。");
        return email;
    }

    internal Member Create(Login login, string role = "user")
    {
        string email = Normalize(login.Email);
        if (login.Password is not { Length: >= 12 and <= 128 })
            throw new PlatformException("本地密码需 12 至 128 个字符。");
        var member = new Member(Guid.NewGuid().ToString("N"), email, _passwords.HashPassword(email, login.Password),
            null, role, true, "general");
        lock (_gate)
        {
            if (Current.Users.Any(x => x.Email == email)) throw new PlatformException("该邮箱已存在。", 409);
            return Save(member);
        }
    }

    internal Member Authenticate(Login login)
    {
        var member = Current.Users.FirstOrDefault(x => x.Email == Normalize(login.Email));
        if (login.Password is not { Length: > 0 and <= 128 } || member?.Hash == null || !member.Enabled ||
            _passwords.VerifyHashedPassword(member.Email, member.Hash, login.Password) == PasswordVerificationResult.Failed)
            throw new PlatformException("登录失败，请核对账号或联系管理员。", 401);
        return member;
    }

    internal Member SetPassword(string id, PasswordUpdate update)
    {
        if (update.Password is not { Length: >= 12 and <= 128 })
            throw new PlatformException("本地密码需 12 至 128 个字符。");
        lock (_gate)
        {
            var member = Find(id);
            return Save(member with { Hash = _passwords.HashPassword(member.Email, update.Password) });
        }
    }

    // Remote numeric identity is authoritative. Same-email local users need proof of both sessions.
    internal Member Federate(RemoteMember profile, Member? link = null)
    {
        if (profile is not { Subject: > 0 }) throw new PlatformException("缺少已验证的上游身份。", 401);
        var email = Normalize(profile.Email);
        lock (_gate)
        {
            var remote = Current.Users.SingleOrDefault(x => x.Subject == profile.Subject);
            var local = Current.Users.SingleOrDefault(x => x.Email == email);
            if (link != null && (link.Id != local?.Id || link.Version != local.Version || link.Subject != null || remote != null))
                throw new PlatformException("绑定需两个相同邮箱的有效未绑定账户。", 409);
            if (local != null && local != remote && link == null)
                throw new PlatformException("请登录对应 IoTMate 本地账户后显式绑定。", 409);
            if (remote is { Enabled: false } || local is { Enabled: false })
                throw new PlatformException("此账户已停用。", 403);
            if (remote == null && link == null)
                return Save(new(Guid.NewGuid().ToString("N"), email, null, profile.Subject, "user", true, "general"));
            var current = remote ?? link!;
            if (current.Email == email && current.Subject == profile.Subject) return current;
            return Save(current with { Subject = profile.Subject, Email = email, Version = current.Version + 1 });
        }
    }

    private Member Save(Member member)
    {
        Commit(Current with { Users = [..Current.Users.Where(x => x.Id != member.Id), member] });
        return member;
    }

    internal Member Find(string id) => Current.Users.SingleOrDefault(x => x.Id == id)
        ?? throw new PlatformException("找不到用户。", 404);

    internal Member Update(string id, UserChange change, string actor)
    {
        lock (_gate)
        {
            var target = Find(id);
            if (id == actor || change.Role is not ("admin" or "user")) throw new PlatformException("不能修改自己或授予未知角色。");
            if (target.Version != change.Version) throw new PlatformException("用户已变更，请刷新。", 409);
            return Save(target with { Role = change.Role, Enabled = change.Enabled, Version = target.Version + 1 });
        }
    }

    internal Member Prefer(string id, string domain)
    {
        lock (_gate)
        {
            if (!Current.Domains.Any(x => x.Id == domain)) throw new PlatformException("未知领域。");
            return Save(Find(id) with { Domain = domain });
        }
    }

    internal void AddDomain(string name)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 32 || name.Any(char.IsControl) ||
                Current.Domains.Any(x => x.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) || Current.Industries.Length >= 256)
                throw new PlatformException("领域名称为空、重复或超限。");
            Commit(Current with { Industries = [..Current.Industries, new(Guid.NewGuid().ToString("N"), name.Trim())] });
        }
    }

    internal void ReplaceEntries(Entry[] previous, Entry[] next)
    {
        lock (_gate)
        {
            if (Current.Entries != previous) throw new PlatformException("知识库已更新，请刷新。", 409);
            Commit(Current with { Entries = next });
        }
    }

    internal Entry SaveAttachment(Entry entry, byte[] data)
    {
        if (data.Length is 0 or > 3 * 1024 * 1024)
            throw new PlatformException("附件不能为空且不得超过 3 MiB。");
        string extension = Path.GetExtension(entry.Filename ?? string.Empty);
        if (extension.Length > 12 || extension.Any(char.IsControl))
            extension = ".bin";
        string relative = Path.Combine("knowledge", entry.Id, entry.Version.ToString(), "source" + extension);
        string full = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        string temporary = full + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temporary, data);
            File.Move(temporary, full, overwrite: true);
        }
        finally { File.Delete(temporary); }
        return entry with { AttachmentPath = relative.Replace(Path.DirectorySeparatorChar, '/') };
    }

    internal byte[]? ReadAttachment(Entry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.AttachmentPath))
            return null;
        string relative = entry.AttachmentPath.Replace('/', Path.DirectorySeparatorChar);
        string full = Path.GetFullPath(Path.Combine(Root, relative));
        string root = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            return null;
        return File.ReadAllBytes(full);
    }
}
