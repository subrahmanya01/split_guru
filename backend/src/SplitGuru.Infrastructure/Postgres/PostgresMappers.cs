using System.Text.Json;
using SplitGuru.Domain.Entities;

namespace SplitGuru.Infrastructure.Postgres;

internal static class PostgresMappers
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static string NewETag() => $"\"{Guid.NewGuid():N}\"";

    public static User ToDomain(this UserRow r) => new()
    {
        Id = r.Id,
        Email = r.Email,
        NormalizedEmail = r.NormalizedEmail,
        DisplayName = r.DisplayName,
        PasswordHash = r.PasswordHash,
        PhoneNumber = r.PhoneNumber,
        ProfileImageUrl = r.ProfileImageUrl,
        PreferredCurrency = r.PreferredCurrency,
        Locale = r.Locale,
        Timezone = r.Timezone,
        EmailVerified = r.EmailVerified,
        IsActive = r.IsActive,
        IsSuspended = r.IsSuspended,
        Role = r.Role,
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
        ETag = r.ETag
    };

    public static UserRow ToRow(this User u, string etag) => new()
    {
        Id = u.Id,
        Email = u.Email,
        NormalizedEmail = u.NormalizedEmail,
        DisplayName = u.DisplayName,
        PasswordHash = u.PasswordHash,
        PhoneNumber = u.PhoneNumber,
        ProfileImageUrl = u.ProfileImageUrl,
        PreferredCurrency = u.PreferredCurrency,
        Locale = u.Locale,
        Timezone = u.Timezone,
        EmailVerified = u.EmailVerified,
        IsActive = u.IsActive,
        IsSuspended = u.IsSuspended,
        Role = u.Role,
        CreatedAt = u.CreatedAt.ToUniversalTime(),
        UpdatedAt = u.UpdatedAt.ToUniversalTime(),
        ETag = etag
    };

    public static Friendship ToDomain(this FriendshipRow r) => new()
    {
        Id = r.Id,
        UserId = r.UserId,
        FriendUserId = r.FriendUserId,
        PairKey = r.PairKey,
        RequestGroupId = r.RequestGroupId,
        Direction = r.Direction,
        Status = r.Status,
        InitiatedByUserId = r.InitiatedByUserId,
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
        ETag = r.ETag
    };

    public static FriendshipRow ToRow(this Friendship f, string etag) => new()
    {
        Id = f.Id,
        UserId = f.UserId,
        FriendUserId = f.FriendUserId,
        PairKey = f.PairKey,
        RequestGroupId = f.RequestGroupId,
        Direction = f.Direction,
        Status = f.Status,
        InitiatedByUserId = f.InitiatedByUserId,
        CreatedAt = f.CreatedAt.ToUniversalTime(),
        UpdatedAt = f.UpdatedAt.ToUniversalTime(),
        ETag = etag
    };

    public static Group ToDomain(this GroupRow r) => new()
    {
        Id = r.Id,
        Name = r.Name,
        Description = r.Description,
        ImageUrl = r.ImageUrl,
        Category = r.Category,
        DefaultCurrency = r.DefaultCurrency,
        CreatedByUserId = r.CreatedByUserId,
        IsArchived = r.IsArchived,
        Permissions = JsonSerializer.Deserialize<GroupPermissionsConfig>(r.PermissionsJson, JsonOpts) ?? new(),
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
        ETag = r.ETag
    };

    public static GroupRow ToRow(this Group g, string etag) => new()
    {
        Id = g.Id,
        Name = g.Name,
        Description = g.Description,
        ImageUrl = g.ImageUrl,
        Category = g.Category,
        DefaultCurrency = g.DefaultCurrency,
        CreatedByUserId = g.CreatedByUserId,
        IsArchived = g.IsArchived,
        PermissionsJson = JsonSerializer.Serialize(g.Permissions, JsonOpts),
        CreatedAt = g.CreatedAt.ToUniversalTime(),
        UpdatedAt = g.UpdatedAt.ToUniversalTime(),
        ETag = etag
    };

    public static GroupMember ToDomain(this GroupMemberRow r) => new()
    {
        Id = r.Id,
        GroupId = r.GroupId,
        UserId = r.UserId,
        Role = r.Role,
        Status = r.Status,
        InvitedByUserId = r.InvitedByUserId,
        JoinedAt = r.JoinedAt,
        UpdatedAt = r.UpdatedAt,
        ETag = r.ETag
    };

    public static GroupMemberRow ToRow(this GroupMember m, string etag) => new()
    {
        Id = m.Id,
        GroupId = m.GroupId,
        UserId = m.UserId,
        Role = m.Role,
        Status = m.Status,
        InvitedByUserId = m.InvitedByUserId,
        JoinedAt = m.JoinedAt.ToUniversalTime(),
        UpdatedAt = m.UpdatedAt.ToUniversalTime(),
        ETag = etag
    };

    public static Expense ToDomain(this ExpenseRow r) => new()
    {
        Id = r.Id,
        PartitionKey = r.PartitionKey,
        GroupId = r.GroupId,
        Description = r.Description,
        Currency = r.Currency,
        TotalAmountMinor = r.TotalAmountMinor,
        ExpenseDate = r.ExpenseDate,
        Category = r.Category,
        Notes = r.Notes,
        AttachmentUrl = r.AttachmentUrl,
        AttachmentFileName = r.AttachmentFileName,
        CreatedByUserId = r.CreatedByUserId,
        UpdatedByUserId = r.UpdatedByUserId,
        Payers = JsonSerializer.Deserialize<List<ExpensePayer>>(r.PayersJson, JsonOpts) ?? [],
        Splits = JsonSerializer.Deserialize<List<ExpenseSplit>>(r.SplitsJson, JsonOpts) ?? [],
        SplitMethod = r.SplitMethod,
        Status = r.Status,
        ReversalReason = r.ReversalReason,
        ReversedByUserId = r.ReversedByUserId,
        ReversedAt = r.ReversedAt,
        ParticipantUserIds = r.ParticipantUserIds.ToList(),
        IdempotencyKey = r.IdempotencyKey,
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
        ETag = r.ETag
    };

    public static ExpenseRow ToRow(this Expense e, string etag) => new()
    {
        Id = e.Id,
        PartitionKey = e.PartitionKey,
        GroupId = e.GroupId,
        Description = e.Description,
        Currency = e.Currency,
        TotalAmountMinor = e.TotalAmountMinor,
        ExpenseDate = e.ExpenseDate,
        Category = e.Category,
        Notes = e.Notes,
        AttachmentUrl = e.AttachmentUrl,
        AttachmentFileName = e.AttachmentFileName,
        CreatedByUserId = e.CreatedByUserId,
        UpdatedByUserId = e.UpdatedByUserId,
        PayersJson = JsonSerializer.Serialize(e.Payers, JsonOpts),
        SplitsJson = JsonSerializer.Serialize(e.Splits, JsonOpts),
        SplitMethod = e.SplitMethod,
        Status = e.Status,
        ReversalReason = e.ReversalReason,
        ReversedByUserId = e.ReversedByUserId,
        ReversedAt = e.ReversedAt?.ToUniversalTime(),
        ParticipantUserIds = e.ParticipantUserIds.ToArray(),
        IdempotencyKey = e.IdempotencyKey,
        CreatedAt = e.CreatedAt.ToUniversalTime(),
        UpdatedAt = e.UpdatedAt.ToUniversalTime(),
        ETag = etag
    };

    public static Settlement ToDomain(this SettlementRow r) => new()
    {
        Id = r.Id,
        PartitionKey = r.PartitionKey,
        GroupId = r.GroupId,
        PayerUserId = r.PayerUserId,
        RecipientUserId = r.RecipientUserId,
        AmountMinor = r.AmountMinor,
        Currency = r.Currency,
        SettlementDate = r.SettlementDate,
        PaymentMethod = r.PaymentMethod,
        Notes = r.Notes,
        Status = r.Status,
        CreatedByUserId = r.CreatedByUserId,
        ConfirmedByUserId = r.ConfirmedByUserId,
        ConfirmedAt = r.ConfirmedAt,
        DisputeReason = r.DisputeReason,
        DisputedByUserId = r.DisputedByUserId,
        DisputedAt = r.DisputedAt,
        ReversalReason = r.ReversalReason,
        ReversedByUserId = r.ReversedByUserId,
        ReversedAt = r.ReversedAt,
        IdempotencyKey = r.IdempotencyKey,
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
        ETag = r.ETag
    };

    public static SettlementRow ToRow(this Settlement s, string etag) => new()
    {
        Id = s.Id,
        PartitionKey = s.PartitionKey,
        GroupId = s.GroupId,
        PayerUserId = s.PayerUserId,
        RecipientUserId = s.RecipientUserId,
        AmountMinor = s.AmountMinor,
        Currency = s.Currency,
        SettlementDate = s.SettlementDate,
        PaymentMethod = s.PaymentMethod,
        Notes = s.Notes,
        Status = s.Status,
        CreatedByUserId = s.CreatedByUserId,
        ConfirmedByUserId = s.ConfirmedByUserId,
        ConfirmedAt = s.ConfirmedAt?.ToUniversalTime(),
        DisputeReason = s.DisputeReason,
        DisputedByUserId = s.DisputedByUserId,
        DisputedAt = s.DisputedAt?.ToUniversalTime(),
        ReversalReason = s.ReversalReason,
        ReversedByUserId = s.ReversedByUserId,
        ReversedAt = s.ReversedAt?.ToUniversalTime(),
        IdempotencyKey = s.IdempotencyKey,
        CreatedAt = s.CreatedAt.ToUniversalTime(),
        UpdatedAt = s.UpdatedAt.ToUniversalTime(),
        ETag = etag
    };

    public static List<CurrencyBalanceSummary> DeserializeSummaries(string json) =>
        JsonSerializer.Deserialize<List<CurrencyBalanceSummary>>(json, JsonOpts) ?? [];

    public static string SerializeSummaries(List<CurrencyBalanceSummary> summaries) =>
        JsonSerializer.Serialize(summaries, JsonOpts);
}
