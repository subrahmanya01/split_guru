using System.ComponentModel.DataAnnotations;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.DTOs;

public sealed record GroupPermissionsDto(
    bool AdminCanEditAnyExpense = true,
    bool AdminCanDeleteAnyExpense = true,
    bool MemberCanAddMembers = false,
    bool AdminCanChangeMemberRoles = true,
    bool AdminCanArchiveGroup = false);

public sealed record CreateGroupRequest(
    [Required, MinLength(2), MaxLength(120)] string Name,
    [MaxLength(500)] string? Description = null,
    [MaxLength(2048)] string? ImageUrl = null,
    GroupCategory Category = GroupCategory.Other,
    [MaxLength(10)] string DefaultCurrency = "INR",
    List<string>? InitialMemberUserIds = null,
    GroupPermissionsDto? Permissions = null);

public sealed record UpdateGroupRequest(
    [Required, MinLength(2), MaxLength(120)] string Name,
    [MaxLength(500)] string? Description,
    [MaxLength(2048)] string? ImageUrl,
    GroupCategory Category,
    [Required, MaxLength(10)] string DefaultCurrency,
    GroupPermissionsDto? Permissions);

public sealed record AddGroupMemberRequest(
    [Required] string UserId,
    GroupMemberRole Role = GroupMemberRole.Member);

public sealed record UpdateMemberRoleRequest(
    GroupMemberRole Role);

public sealed record GroupMemberDto(
    string UserId,
    string DisplayName,
    string Email,
    string? ProfileImageUrl,
    GroupMemberRole Role,
    GroupMemberStatus Status,
    DateTimeOffset JoinedAt);

public sealed record GroupDto(
    string Id,
    string Name,
    string? Description,
    string? ImageUrl,
    GroupCategory Category,
    string DefaultCurrency,
    bool IsArchived,
    GroupMemberRole CurrentUserRole,
    int ActiveMemberCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? ETag);

public sealed record GroupDetailDto(
    string Id,
    string Name,
    string? Description,
    string? ImageUrl,
    GroupCategory Category,
    string DefaultCurrency,
    string CreatedByUserId,
    bool IsArchived,
    GroupPermissionsDto Permissions,
    GroupMemberRole CurrentUserRole,
    List<GroupMemberDto> Members,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? ETag);
