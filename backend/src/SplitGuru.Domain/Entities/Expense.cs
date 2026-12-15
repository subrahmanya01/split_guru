using SplitGuru.Domain.Enums;

namespace SplitGuru.Domain.Entities;

public sealed class ExpensePayer
{
    public string UserId { get; set; } = string.Empty;
    public long AmountMinor { get; set; }
}

public sealed class ExpenseSplit
{
    public string UserId { get; set; } = string.Empty;
    public long ShareMinor { get; set; }
    public decimal? Percentage { get; set; }
    public decimal? Ratio { get; set; }
}

public sealed class Expense
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>
    /// Logical partition key in Cosmos DB:
    /// "group:{groupId}" for group expenses, or "direct:{minUserId}_{maxUserId}" (or "direct:{creatorUserId}") for direct expenses.
    /// </summary>
    public string PartitionKey { get; set; } = string.Empty;
    public string? GroupId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";
    public long TotalAmountMinor { get; set; }
    public string ExpenseDate { get; set; } = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
    public ExpenseCategory Category { get; set; } = ExpenseCategory.Other;
    public string? Notes { get; set; }
    public string? AttachmentUrl { get; set; }
    public string? AttachmentFileName { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public string? UpdatedByUserId { get; set; }
    public List<ExpensePayer> Payers { get; set; } = [];
    public List<ExpenseSplit> Splits { get; set; } = [];
    public SplitMethod SplitMethod { get; set; } = SplitMethod.Equal;
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Active;
    public string? ReversalReason { get; set; }
    public string? ReversedByUserId { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
    public List<string> ParticipantUserIds { get; set; } = [];
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ETag { get; set; }

    public static string BuildPartitionKey(string? groupId, IEnumerable<string> involvedUserIds)
    {
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            return $"group:{groupId}";
        }

        var distinct = involvedUserIds.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
        return distinct.Count switch
        {
            0 => "direct:unknown",
            1 => $"direct:{distinct[0]}",
            2 => $"direct:{distinct[0]}_{distinct[1]}",
            _ => $"direct:{string.Join("_", distinct)}"
        };
    }
}
