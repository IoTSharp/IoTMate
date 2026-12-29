using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace IoTMate.OnlineApi.Data;

public sealed class ApplicationUser : IdentityUser
{
    public long? Sub2ApiUserId { get; set; }
    public string? DisplayName { get; set; }
    public string? AvatarUrl { get; set; }
    public decimal Balance { get; set; }
    public DateTimeOffset? LastSub2ApiSyncAt { get; set; }
}

public sealed class Sub2ApiSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string? RefreshToken { get; set; }
    public string? GatewayKey { get; set; }
    public long? GatewayKeyId { get; set; }
    public DateTimeOffset AccessTokenExpiresAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public ApplicationUser User { get; set; } = null!;
}

public sealed class LoginChallenge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string TempToken { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
}

public sealed class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = "新会话";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ApplicationUser User { get; set; } = null!;
    public List<ConversationMessage> Messages { get; set; } = [];
}

public sealed class ConversationMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Role { get; set; } = "user";
    public string Mode { get; set; } = "chat";
    public string Content { get; set; } = string.Empty;
    public string? Model { get; set; }
    public Guid? ImageAssetId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Conversation Conversation { get; set; } = null!;
    public ImageAsset? ImageAsset { get; set; }
}

public sealed class ImageAsset
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string ContentType { get; set; } = "image/png";
    public string Sha256 { get; set; } = string.Empty;
    public long Size { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public byte[] Data { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class PromptLibraryItem
{
    public string Id { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string? PreviewImageUrl { get; set; }
    public string SearchText { get; set; } = string.Empty;
    public bool Featured { get; set; }
}

public sealed class IoTMateDbContext(DbContextOptions<IoTMateDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole, string>(options)
{
    public DbSet<Sub2ApiSession> Sub2ApiSessions => Set<Sub2ApiSession>();
    public DbSet<LoginChallenge> LoginChallenges => Set<LoginChallenge>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationMessage> ConversationMessages => Set<ConversationMessage>();
    public DbSet<ImageAsset> ImageAssets => Set<ImageAsset>();
    public DbSet<PromptLibraryItem> PromptLibraryItems => Set<PromptLibraryItem>();
    public DbSet<PoseLibraryItem> PoseLibraryItems => Set<PoseLibraryItem>();
    public DbSet<PoseReferenceImage> PoseReferenceImages => Set<PoseReferenceImage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(item => item.Balance).HasColumnType("DECIMAL(18, 6)");
            entity.HasIndex(item => item.Sub2ApiUserId).IsUnique();
        });
        builder.Entity<Sub2ApiSession>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => item.UserId).IsUnique();
            entity.HasOne(item => item.User).WithOne().HasForeignKey<Sub2ApiSession>(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<LoginChallenge>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => item.ExpiresAtUtc);
        });
        builder.Entity<Conversation>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.UserId, item.UpdatedAt });
            entity.HasOne(item => item.User).WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ConversationMessage>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.ConversationId, item.CreatedAt });
            entity.HasOne(item => item.Conversation).WithMany(item => item.Messages).HasForeignKey(item => item.ConversationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.ImageAsset).WithMany().HasForeignKey(item => item.ImageAssetId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<ImageAsset>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.UserId, item.CreatedAt });
            entity.Property(item => item.Data).HasColumnType("BLOB");
        });
        builder.Entity<PromptLibraryItem>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasMaxLength(180);
            entity.HasIndex(item => new { item.Kind, item.Category });
            entity.HasIndex(item => new { item.Kind, item.Featured });
            entity.Property(item => item.PreviewImageUrl).HasMaxLength(2000);
        });
        builder.Entity<PoseLibraryItem>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => item.GroupId);
            entity.HasIndex(item => new { item.Category, item.Angle });
        });
        builder.Entity<PoseReferenceImage>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Data).HasColumnType("BLOB");
        });
    }
}
