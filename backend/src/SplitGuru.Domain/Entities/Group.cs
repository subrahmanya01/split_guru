using SplitGuru.Domain.Enums;

namespace SplitGuru.Domain.Entities;

public sealed class GroupPermissionsConfig
{
    public bool AdminCanEditAnyExpense { get; set; } = true;
    public bool AdminCanDeleteAnyExpense { get; set; } = true;
    public bool MemberCanAddMembers { get; set; } = false;
    public bool AdminCanChangeMemberRoles { get; set; } = true;
    public bool AdminCanArchiveGroup { get; set; } = false;
}

public sealed class Group
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public GroupCategory Category { get; set; } = GroupCategory.Other;
    public string DefaultCurrency { get; set; } = "INR";
    public string CreatedByUserId { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
    public GroupPermissionsConfig Permissions { get; set; } = new();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ETag { get; set; }
}

public sealed class GroupMember
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Partition key for GroupMembers container.</summary>
    public string GroupId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public GroupMemberRole Role { get; set; } = GroupMemberRole.Member;
    public GroupMemberStatus Status { get; set; } = GroupMemberStatus.Active;
    public string? InvitedByUserId { get; set; }
    public DateTimeOffset JoinedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? ETag { get; set; }
}
