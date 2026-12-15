using Newtonsoft.Json;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Infrastructure.Cosmos;

public static class CosmosContainerNames
{
    public const string Users = "Users";
    public const string AuthTokens = "AuthTokens";
    public const string Friendships = "Friendships";
    public const string Groups = "Groups";
    public const string GroupMembers = "GroupMembers";
    public const string Expenses = "Expenses";
    public const string Settlements = "Settlements";
    public const string IdempotencyRecords = "IdempotencyRecords";
    public const string UserBalanceViews = "UserBalanceViews";
    public const string AuditEvents = "AuditEvents";
}

public sealed class UserDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? ProfileImageUrl { get; set; }
    public string PreferredCurrency { get; set; } = "INR";
    public string Locale { get; set; } = "en-IN";
    public string Timezone { get; set; } = "Asia/Kolkata";
    public bool EmailVerified { get; set; }
    public bool IsActive { get; set; }
    public bool IsSuspended { get; set; }
    public UserRole Role { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }
}

public sealed class AuthTokenDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("userId")] public string UserId { get; set; } = string.Empty;
    public string TokenType { get; set; } = string.Empty; // "Refresh", "PasswordReset", "EmailVerify"
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsRevokedOrUsed { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? ReplacedByTokenId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class FriendshipDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("userId")] public string UserId { get; set; } = string.Empty;
    public string FriendUserId { get; set; } = string.Empty;
    public string PairKey { get; set; } = string.Empty;
    public string RequestGroupId { get; set; } = string.Empty;
    public FriendshipDirection Direction { get; set; }
    public FriendshipStatus Status { get; set; }
    public string InitiatedByUserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }
}

public sealed class GroupDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public GroupCategory Category { get; set; }
    public string DefaultCurrency { get; set; } = "INR";
    public string CreatedByUserId { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
    public GroupPermissionsConfig Permissions { get; set; } = new();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }
}

public sealed class GroupMemberDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("groupId")] public string GroupId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public GroupMemberRole Role { get; set; }
    public GroupMemberStatus Status { get; set; }
    public string? InvitedByUserId { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }
}

public sealed class ExpenseDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("partitionKey")] public string PartitionKey { get; set; } = string.Empty;
    public string? GroupId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";
    public long TotalAmountMinor { get; set; }
    public string ExpenseDate { get; set; } = string.Empty;
    public ExpenseCategory Category { get; set; }
    public string? Notes { get; set; }
    public string? AttachmentUrl { get; set; }
    public string? AttachmentFileName { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public string? UpdatedByUserId { get; set; }
    public List<ExpensePayer> Payers { get; set; } = [];
    public List<ExpenseSplit> Splits { get; set; } = [];
    public SplitMethod SplitMethod { get; set; }
    public ExpenseStatus Status { get; set; }
    public string? ReversalReason { get; set; }
    public string? ReversedByUserId { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
    public List<string> ParticipantUserIds { get; set; } = [];
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }
}

public sealed class SettlementDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("partitionKey")] public string PartitionKey { get; set; } = string.Empty;
    public string? GroupId { get; set; }
    public string PayerUserId { get; set; } = string.Empty;
    public string RecipientUserId { get; set; } = string.Empty;
    public long AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public string SettlementDate { get; set; } = string.Empty;
    public PaymentMethod PaymentMethod { get; set; }
    public string? Notes { get; set; }
    public SettlementStatus Status { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public string? ConfirmedByUserId { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public string? DisputeReason { get; set; }
    public string? DisputedByUserId { get; set; }
    public DateTimeOffset? DisputedAt { get; set; }
    public string? ReversalReason { get; set; }
    public string? ReversedByUserId { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }
}

public sealed class IdempotencyDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("userId")] public string UserId { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string ResponseJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class UserBalanceViewDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("userId")] public string UserId { get; set; } = string.Empty;
    public List<CurrencyBalanceSummary> SummariesByCurrency { get; set; } = [];
    public DateTimeOffset RebuiltAt { get; set; }
    [JsonProperty("_etag")] public string? ETag { get; set; }
}

public sealed class AuditEventDocument
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("aggregateId")] public string AggregateId { get; set; } = string.Empty;
    public string AggregateType { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string ActorUserId { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? MetadataJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
