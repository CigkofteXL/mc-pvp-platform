using Microsoft.EntityFrameworkCore;
using RevoltPvP.Api.Models;

namespace RevoltPvP.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<NewsArticle> News => Set<NewsArticle>();
    public DbSet<MatchLog> MatchLogs => Set<MatchLog>();
    public DbSet<TournamentEntity> Tournaments => Set<TournamentEntity>();
    public DbSet<PendingCommand> PendingCommands => Set<PendingCommand>();
    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();
    public DbSet<WallPost> WallPosts => Set<WallPost>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<LocalTierOverride> LocalTierOverrides => Set<LocalTierOverride>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<PlayerPunishment> PlayerPunishments => Set<PlayerPunishment>();
    public DbSet<PlayerMessageLog> PlayerMessageLogs => Set<PlayerMessageLog>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<OrderRecord> Orders => Set<OrderRecord>();
    public DbSet<PlayerStats> PlayerStats => Set<PlayerStats>();
    public DbSet<PlayerMatchRecord> PlayerMatches => Set<PlayerMatchRecord>();
    public DbSet<CreatorCode> CreatorCodes => Set<CreatorCode>();
    public DbSet<LiveStream> LiveStreams => Set<LiveStream>();
    public DbSet<ReferralRecord> ReferralRecords => Set<ReferralRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<MatchLog>().HasKey(m => m.DbId);
        modelBuilder.Entity<TournamentEntity>().HasKey(t => t.DbId);

        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(u => u.Username).UseCollation("NOCASE");
            entity.Property(u => u.TokenVersion).HasDefaultValue(1);
            entity.Property(u => u.IsWebBanned).HasDefaultValue(false);
            entity.HasIndex(u => u.Username).IsUnique();
            entity.HasIndex(u => u.DiscordId);
        });

        modelBuilder.Entity<PromoCode>(entity =>
        {
            entity.HasIndex(p => p.Code).IsUnique();
        });

        modelBuilder.Entity<PendingCommand>(entity =>
        {
            entity.HasIndex(c => new { c.Server, c.Status });
        });

        modelBuilder.Entity<PlayerPunishment>(entity =>
        {
            entity.Property(p => p.Username).UseCollation("NOCASE");
            entity.HasIndex(p => p.Username);
            entity.HasIndex(p => p.CreatedAt);
        });

        modelBuilder.Entity<PlayerMessageLog>(entity =>
        {
            entity.Property(m => m.Username).UseCollation("NOCASE");
            entity.HasIndex(m => m.Username);
            entity.HasIndex(m => m.CreatedAt);
        });

        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.Property(w => w.Username).UseCollation("NOCASE");
            entity.HasIndex(w => w.Username);
            entity.HasIndex(w => w.CreatedAt);
            entity.HasIndex(w => w.ReferenceId);
        });

        modelBuilder.Entity<OrderRecord>(entity =>
        {
            entity.Property(o => o.BuyerUsername).UseCollation("NOCASE");
            entity.Property(o => o.TargetUsername).UseCollation("NOCASE");
            entity.HasIndex(o => o.BuyerUsername);
            entity.HasIndex(o => o.TargetUsername);
            entity.HasIndex(o => o.CreatedAt);
        });

        modelBuilder.Entity<PlayerStats>(entity =>
        {
            entity.Property(s => s.Username).UseCollation("NOCASE");
            entity.HasIndex(s => s.Username).IsUnique();
            entity.HasIndex(s => s.Elo);
            entity.HasIndex(s => s.DuelElo);
            entity.HasIndex(s => s.UhcElo);
        });

        modelBuilder.Entity<PlayerMatchRecord>(entity =>
        {
            entity.Property(m => m.Username).UseCollation("NOCASE");
            entity.HasIndex(m => m.Username);
            entity.HasIndex(m => m.PlayedAt);
        });

        modelBuilder.Entity<CreatorCode>(entity =>
        {
            entity.Property(c => c.Code).UseCollation("NOCASE");
            entity.Property(c => c.OwnerUsername).UseCollation("NOCASE");
            entity.HasIndex(c => c.Code).IsUnique();
            entity.HasIndex(c => c.OwnerUsername);
        });

        modelBuilder.Entity<LiveStream>(entity =>
        {
            entity.Property(s => s.Username).UseCollation("NOCASE");
            entity.HasIndex(s => s.Username);
            entity.HasIndex(s => new { s.IsActive, s.ExpiresAt });
        });

        modelBuilder.Entity<ReferralRecord>(entity =>
        {
            entity.Property(r => r.InviterUsername).UseCollation("NOCASE");
            entity.Property(r => r.InvitedUsername).UseCollation("NOCASE");
            entity.HasIndex(r => r.InvitedUsername).IsUnique();
            entity.HasIndex(r => r.InviterUsername);
        });
    }
}
