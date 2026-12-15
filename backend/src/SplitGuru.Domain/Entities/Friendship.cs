using SplitGuru.Domain.Enums;

namespace SplitGuru.Domain.Entities;

public sealed class Friendship
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Partition key: owner of this perspective record.</summary>
    public string UserId { get; set; } = string.Empty;
    public string FriendUserId { get; set; } = string.Empty;
    /// <summary>Canonical pair key: min(UserA, UserB) + "_" + max(UserA, UserB).</summary>
    public string PairKey { get; set; } = string.Empty;
    public string RequestGroupId { get; set; } = string.Empty;
    public FriendshipDirection Direction { get; set; }
    public FriendshipStatus Status { get; set; } = FriendshipStatus.Pending;
    public string InitiatedByUserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ETag { get; set; }

    public static string BuildPairKey(string userA, string userB)
    {
        return string.CompareOrdinal(userA, userB) <= 0
            ? $"{userA}_{userB}"
            : $"{userB}_{userA}";
    }
}
