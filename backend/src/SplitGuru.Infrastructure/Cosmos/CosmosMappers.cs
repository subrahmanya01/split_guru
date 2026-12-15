using SplitGuru.Domain.Entities;

namespace SplitGuru.Infrastructure.Cosmos;

internal static class CosmosMappers
{
    public static User ToDomain(this UserDocument d) => new()
    {
        Id = d.Id,
        Email = d.Email,
        NormalizedEmail = d.NormalizedEmail,
        DisplayName = d.DisplayName,
        PasswordHash = d.PasswordHash,
        PhoneNumber = d.PhoneNumber,
        ProfileImageUrl = d.ProfileImageUrl,
        PreferredCurrency = d.PreferredCurrency,
        Locale = d.Locale,
        Timezone = d.Timezone,
        EmailVerified = d.EmailVerified,
        IsActive = d.IsActive,
        IsSuspended = d.IsSuspended,
        Role = d.Role,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt,
        ETag = d.ETag
    };

    public static UserDocument ToDoc(this User u) => new()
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
        CreatedAt = u.CreatedAt,
        UpdatedAt = u.UpdatedAt,
        ETag = u.ETag
    };

    public static Friendship ToDomain(this FriendshipDocument d) => new()
    {
        Id = d.Id,
        UserId = d.UserId,
        FriendUserId = d.FriendUserId,
        PairKey = d.PairKey,
        RequestGroupId = d.RequestGroupId,
        Direction = d.Direction,
        Status = d.Status,
        InitiatedByUserId = d.InitiatedByUserId,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt,
        ETag = d.ETag
    };

    public static FriendshipDocument ToDoc(this Friendship f) => new()
    {
        Id = f.Id,
        UserId = f.UserId,
        FriendUserId = f.FriendUserId,
        PairKey = f.PairKey,
        RequestGroupId = f.RequestGroupId,
        Direction = f.Direction,
        Status = f.Status,
        InitiatedByUserId = f.InitiatedByUserId,
        CreatedAt = f.CreatedAt,
        UpdatedAt = f.UpdatedAt,
        ETag = f.ETag
    };

    public static Group ToDomain(this GroupDocument d) => new()
    {
        Id = d.Id,
        Name = d.Name,
        Description = d.Description,
        ImageUrl = d.ImageUrl,
        Category = d.Category,
        DefaultCurrency = d.DefaultCurrency,
        CreatedByUserId = d.CreatedByUserId,
        IsArchived = d.IsArchived,
        Permissions = d.Permissions,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt,
        ETag = d.ETag
    };

    public static GroupDocument ToDoc(this Group g) => new()
    {
        Id = g.Id,
        Name = g.Name,
        Description = g.Description,
        ImageUrl = g.ImageUrl,
        Category = g.Category,
        DefaultCurrency = g.DefaultCurrency,
        CreatedByUserId = g.CreatedByUserId,
        IsArchived = g.IsArchived,
        Permissions = g.Permissions,
        CreatedAt = g.CreatedAt,
        UpdatedAt = g.UpdatedAt,
        ETag = g.ETag
    };

    public static GroupMember ToDomain(this GroupMemberDocument d) => new()
    {
        Id = d.Id,
        GroupId = d.GroupId,
        UserId = d.UserId,
        Role = d.Role,
        Status = d.Status,
        InvitedByUserId = d.InvitedByUserId,
        JoinedAt = d.JoinedAt,
        UpdatedAt = d.UpdatedAt,
        ETag = d.ETag
    };

    public static GroupMemberDocument ToDoc(this GroupMember m) => new()
    {
        Id = m.Id,
        GroupId = m.GroupId,
        UserId = m.UserId,
        Role = m.Role,
        Status = m.Status,
        InvitedByUserId = m.InvitedByUserId,
        JoinedAt = m.JoinedAt,
        UpdatedAt = m.UpdatedAt,
        ETag = m.ETag
    };

    public static Expense ToDomain(this ExpenseDocument d) => new()
    {
        Id = d.Id,
        PartitionKey = d.PartitionKey,
        GroupId = d.GroupId,
        Description = d.Description,
        Currency = d.Currency,
        TotalAmountMinor = d.TotalAmountMinor,
        ExpenseDate = d.ExpenseDate,
        Category = d.Category,
        Notes = d.Notes,
        AttachmentUrl = d.AttachmentUrl,
        AttachmentFileName = d.AttachmentFileName,
        CreatedByUserId = d.CreatedByUserId,
        UpdatedByUserId = d.UpdatedByUserId,
        Payers = d.Payers,
        Splits = d.Splits,
        SplitMethod = d.SplitMethod,
        Status = d.Status,
        ReversalReason = d.ReversalReason,
        ReversedByUserId = d.ReversedByUserId,
        ReversedAt = d.ReversedAt,
        ParticipantUserIds = d.ParticipantUserIds,
        IdempotencyKey = d.IdempotencyKey,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt,
        ETag = d.ETag
    };

    public static ExpenseDocument ToDoc(this Expense e) => new()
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
        Payers = e.Payers,
        Splits = e.Splits,
        SplitMethod = e.SplitMethod,
        Status = e.Status,
        ReversalReason = e.ReversalReason,
        ReversedByUserId = e.ReversedByUserId,
        ReversedAt = e.ReversedAt,
        ParticipantUserIds = e.ParticipantUserIds,
        IdempotencyKey = e.IdempotencyKey,
        CreatedAt = e.CreatedAt,
        UpdatedAt = e.UpdatedAt,
        ETag = e.ETag
    };

    public static Settlement ToDomain(this SettlementDocument d) => new()
    {
        Id = d.Id,
        PartitionKey = d.PartitionKey,
        GroupId = d.GroupId,
        PayerUserId = d.PayerUserId,
        RecipientUserId = d.RecipientUserId,
        AmountMinor = d.AmountMinor,
        Currency = d.Currency,
        SettlementDate = d.SettlementDate,
        PaymentMethod = d.PaymentMethod,
        Notes = d.Notes,
        Status = d.Status,
        CreatedByUserId = d.CreatedByUserId,
        ConfirmedByUserId = d.ConfirmedByUserId,
        ConfirmedAt = d.ConfirmedAt,
        DisputeReason = d.DisputeReason,
        DisputedByUserId = d.DisputedByUserId,
        DisputedAt = d.DisputedAt,
        ReversalReason = d.ReversalReason,
        ReversedByUserId = d.ReversedByUserId,
        ReversedAt = d.ReversedAt,
        IdempotencyKey = d.IdempotencyKey,
        CreatedAt = d.CreatedAt,
        UpdatedAt = d.UpdatedAt,
        ETag = d.ETag
    };

    public static SettlementDocument ToDoc(this Settlement s) => new()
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
        ConfirmedAt = s.ConfirmedAt,
        DisputeReason = s.DisputeReason,
        DisputedByUserId = s.DisputedByUserId,
        DisputedAt = s.DisputedAt,
        ReversalReason = s.ReversalReason,
        ReversedByUserId = s.ReversedByUserId,
        ReversedAt = s.ReversedAt,
        IdempotencyKey = s.IdempotencyKey,
        CreatedAt = s.CreatedAt,
        UpdatedAt = s.UpdatedAt,
        ETag = s.ETag
    };
}
