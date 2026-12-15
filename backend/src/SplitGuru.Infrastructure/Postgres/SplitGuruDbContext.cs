using Microsoft.EntityFrameworkCore;

namespace SplitGuru.Infrastructure.Postgres;

public sealed class SplitGuruDbContext : DbContext
{
    public SplitGuruDbContext(DbContextOptions<SplitGuruDbContext> options) : base(options) { }

    public DbSet<UserRow> Users => Set<UserRow>();
    public DbSet<AuthTokenRow> AuthTokens => Set<AuthTokenRow>();
    public DbSet<FriendshipRow> Friendships => Set<FriendshipRow>();
    public DbSet<GroupRow> Groups => Set<GroupRow>();
    public DbSet<GroupMemberRow> GroupMembers => Set<GroupMemberRow>();
    public DbSet<ExpenseRow> Expenses => Set<ExpenseRow>();
    public DbSet<SettlementRow> Settlements => Set<SettlementRow>();
    public DbSet<IdempotencyRow> IdempotencyRecords => Set<IdempotencyRow>();
    public DbSet<UserBalanceViewRow> UserBalanceViews => Set<UserBalanceViewRow>();
    public DbSet<AuditEventRow> AuditEvents => Set<AuditEventRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserRow>(b =>
        {
            b.ToTable("users");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.Email).HasMaxLength(256).IsRequired();
            b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            b.Property(x => x.PreferredCurrency).HasMaxLength(10).IsRequired();
            b.Property(x => x.Locale).HasMaxLength(20).IsRequired();
            b.Property(x => x.Timezone).HasMaxLength(64).IsRequired();
            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.ETag).IsConcurrencyToken().HasMaxLength(64);
            b.HasIndex(x => x.NormalizedEmail).IsUnique();
        });

        modelBuilder.Entity<AuthTokenRow>(b =>
        {
            b.ToTable("auth_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
            b.Property(x => x.TokenType).HasMaxLength(32).IsRequired();
            b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.TokenType, x.TokenHash }).IsUnique();
            b.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<FriendshipRow>(b =>
        {
            b.ToTable("friendships");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
            b.Property(x => x.FriendUserId).HasMaxLength(64).IsRequired();
            b.Property(x => x.PairKey).HasMaxLength(140).IsRequired();
            b.Property(x => x.RequestGroupId).HasMaxLength(64).IsRequired();
            b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(16);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            b.Property(x => x.ETag).IsConcurrencyToken().HasMaxLength(64);
            b.HasIndex(x => new { x.UserId, x.FriendUserId }).IsUnique();
            b.HasIndex(x => new { x.UserId, x.RequestGroupId });
        });

        modelBuilder.Entity<GroupRow>(b =>
        {
            b.ToTable("groups");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.DefaultCurrency).HasMaxLength(10).IsRequired();
            b.Property(x => x.PermissionsJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ETag).IsConcurrencyToken().HasMaxLength(64);
        });

        modelBuilder.Entity<GroupMemberRow>(b =>
        {
            b.ToTable("group_members");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.GroupId).HasMaxLength(64).IsRequired();
            b.Property(x => x.UserId).HasMaxLength(64).IsRequired();
            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            b.Property(x => x.ETag).IsConcurrencyToken().HasMaxLength(64);
            b.HasIndex(x => new { x.GroupId, x.UserId }).IsUnique();
            b.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<ExpenseRow>(b =>
        {
            b.ToTable("expenses");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.PartitionKey).HasMaxLength(200).IsRequired();
            b.Property(x => x.GroupId).HasMaxLength(64);
            b.Property(x => x.Description).HasMaxLength(200).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
            b.Property(x => x.ExpenseDate).HasMaxLength(16).IsRequired();
            b.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.SplitMethod).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.PayersJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.SplitsJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ParticipantUserIds).HasColumnType("text[]").IsRequired();
            b.Property(x => x.ETag).IsConcurrencyToken().HasMaxLength(64);
            b.HasIndex(x => x.GroupId);
            b.HasIndex(x => x.PartitionKey);
            b.HasIndex(x => x.ParticipantUserIds).HasMethod("gin");
        });

        modelBuilder.Entity<SettlementRow>(b =>
        {
            b.ToTable("settlements");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.PartitionKey).HasMaxLength(200).IsRequired();
            b.Property(x => x.GroupId).HasMaxLength(64);
            b.Property(x => x.PayerUserId).HasMaxLength(64).IsRequired();
            b.Property(x => x.RecipientUserId).HasMaxLength(64).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
            b.Property(x => x.SettlementDate).HasMaxLength(16).IsRequired();
            b.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.ETag).IsConcurrencyToken().HasMaxLength(64);
            b.HasIndex(x => x.GroupId);
            b.HasIndex(x => x.PayerUserId);
            b.HasIndex(x => x.RecipientUserId);
            b.HasIndex(x => x.PartitionKey);
        });

        modelBuilder.Entity<IdempotencyRow>(b =>
        {
            b.ToTable("idempotency_records");
            b.HasKey(x => new { x.UserId, x.Id });
            b.Property(x => x.Id).HasMaxLength(200);
            b.Property(x => x.UserId).HasMaxLength(64);
            b.Property(x => x.Operation).HasMaxLength(64).IsRequired();
            b.Property(x => x.RequestHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.ResourceId).HasMaxLength(64).IsRequired();
            b.Property(x => x.ResponseJson).HasColumnType("jsonb").IsRequired();
        });

        modelBuilder.Entity<UserBalanceViewRow>(b =>
        {
            b.ToTable("user_balance_views");
            b.HasKey(x => x.UserId);
            b.Property(x => x.UserId).HasMaxLength(64);
            b.Property(x => x.SummariesJson).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.ETag).IsConcurrencyToken().HasMaxLength(64);
        });

        modelBuilder.Entity<AuditEventRow>(b =>
        {
            b.ToTable("audit_events");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(64);
            b.Property(x => x.AggregateId).HasMaxLength(140).IsRequired();
            b.Property(x => x.AggregateType).HasMaxLength(48).IsRequired();
            b.Property(x => x.Action).HasMaxLength(64).IsRequired();
            b.Property(x => x.ActorUserId).HasMaxLength(64).IsRequired();
            b.HasIndex(x => x.AggregateId);
            b.HasIndex(x => new { x.AggregateType, x.CreatedAt });
        });
    }
}
