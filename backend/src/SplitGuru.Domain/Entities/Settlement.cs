using SplitGuru.Domain.Enums;

namespace SplitGuru.Domain.Entities;

public sealed class Settlement
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string PartitionKey { get; set; } = string.Empty;
    public string? GroupId { get; set; }
    public string PayerUserId { get; set; } = string.Empty;
    public string RecipientUserId { get; set; } = string.Empty;
    public long AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public string SettlementDate { get; set; } = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.UPI;
    public string? Notes { get; set; }
    public SettlementStatus Status { get; set; } = SettlementStatus.Recorded;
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
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ETag { get; set; }

    public bool IsEffective => Status is SettlementStatus.Recorded or SettlementStatus.Confirmed;

    public static string BuildPartitionKey(string? groupId, string payerUserId, string recipientUserId)
    {
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            return $"group:{groupId}";
        }

        return string.CompareOrdinal(payerUserId, recipientUserId) <= 0
            ? $"direct:{payerUserId}_{recipientUserId}"
            : $"direct:{recipientUserId}_{payerUserId}";
    }
}

public sealed class AuditEvent
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Partition key for AuditEvents container.</summary>
    public string AggregateId { get; set; } = string.Empty;
    public string AggregateType { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string ActorUserId { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? MetadataJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class IdempotencyRecord
{
    public string Id { get; set; } = string.Empty;
    /// <summary>Partition key: actor userId.</summary>
    public string UserId { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string ResponseJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class UserBalanceView
{
    public string Id { get; set; } = string.Empty;
    /// <summary>Partition key: userId.</summary>
    public string UserId { get; set; } = string.Empty;
    public List<CurrencyBalanceSummary> SummariesByCurrency { get; set; } = [];
    public DateTimeOffset RebuiltAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ETag { get; set; }
}

public sealed class CurrencyBalanceSummary
{
    public string Currency { get; set; } = "INR";
    public long TotalOwedToUserMinor { get; set; }
    public long TotalUserOwesMinor { get; set; }
    public long NetBalanceMinor { get; set; }
}
