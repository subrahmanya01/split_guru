using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Common;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;
using SplitGuru.Domain.Services;

namespace SplitGuru.Application.Services;

public sealed class GroupService
{
    private readonly IGroupRepository _groups;
    private readonly IUserRepository _users;
    private readonly IExpenseRepository _expenses;
    private readonly ISettlementRepository _settlements;
    private readonly IAuditRepository _audit;
    private readonly BalanceEngine _balanceEngine;

    public GroupService(
        IGroupRepository groups,
        IUserRepository users,
        IExpenseRepository expenses,
        ISettlementRepository settlements,
        IAuditRepository audit,
        BalanceEngine balanceEngine)
    {
        _groups = groups;
        _users = users;
        _expenses = expenses;
        _settlements = settlements;
        _audit = audit;
        _balanceEngine = balanceEngine;
    }

    public async Task<IReadOnlyList<GroupDto>> ListUserGroupsAsync(string actorUserId, bool includeArchived = true, CancellationToken ct = default)
    {
        var memberships = await _groups.GetMembershipsForUserAsync(actorUserId, ct);
        var activeMemberships = memberships.Where(m => m.Status == GroupMemberStatus.Active).ToList();
        if (activeMemberships.Count == 0)
        {
            return [];
        }

        var groupDict = await _groups.GetByIdsAsync(activeMemberships.Select(m => m.GroupId), ct);
        var result = new List<GroupDto>();

        foreach (var membership in activeMemberships)
        {
            if (!groupDict.TryGetValue(membership.GroupId, out var group))
            {
                continue;
            }

            if (!includeArchived && group.IsArchived)
            {
                continue;
            }

            var members = await _groups.GetGroupMembersAsync(group.Id, ct);
            var activeCount = members.Count(m => m.Status == GroupMemberStatus.Active);

            result.Add(new GroupDto(
                group.Id,
                group.Name,
                group.Description,
                group.ImageUrl,
                group.Category,
                group.DefaultCurrency,
                group.IsArchived,
                membership.Role,
                activeCount,
                group.CreatedAt,
                group.UpdatedAt,
                group.ETag));
        }

        return result.OrderByDescending(g => g.UpdatedAt).ToList();
    }

    public async Task<GroupDetailDto> CreateGroupAsync(string actorUserId, CreateGroupRequest request, CancellationToken ct = default)
    {
        var creator = await _users.GetByIdAsync(actorUserId, ct)
            ?? throw new NotFoundDomainException("User account not found.");

        var now = DateTimeOffset.UtcNow;
        var group = new Group
        {
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            ImageUrl = string.IsNullOrWhiteSpace(request.ImageUrl) ? null : request.ImageUrl.Trim(),
            Category = request.Category,
            DefaultCurrency = CurrencyRegistry.Normalize(request.DefaultCurrency),
            CreatedByUserId = actorUserId,
            IsArchived = false,
            Permissions = ToPermissionsEntity(request.Permissions),
            CreatedAt = now,
            UpdatedAt = now
        };

        var ownerMember = new GroupMember
        {
            GroupId = group.Id,
            UserId = actorUserId,
            Role = GroupMemberRole.Owner,
            Status = GroupMemberStatus.Active,
            InvitedByUserId = actorUserId,
            JoinedAt = now,
            UpdatedAt = now
        };

        await _groups.CreateGroupWithOwnerAsync(group, ownerMember, ct);

        if (request.InitialMemberUserIds is { Count: > 0 })
        {
            var distinctIds = request.InitialMemberUserIds
                .Where(id => !string.IsNullOrWhiteSpace(id) && id != actorUserId)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var usersMap = await _users.GetByIdsAsync(distinctIds, ct);
            foreach (var memberId in distinctIds)
            {
                if (!usersMap.TryGetValue(memberId, out var u) || !u.IsActive || u.IsSuspended)
                {
                    throw new NotFoundDomainException($"User '{memberId}' was not found or is inactive.");
                }

                await _groups.UpsertMemberAsync(new GroupMember
                {
                    GroupId = group.Id,
                    UserId = memberId,
                    Role = GroupMemberRole.Member,
                    Status = GroupMemberStatus.Active,
                    InvitedByUserId = actorUserId,
                    JoinedAt = now,
                    UpdatedAt = now
                }, ct);
            }
        }

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = group.Id,
            AggregateType = "Group",
            Action = "GroupCreated",
            ActorUserId = actorUserId,
            Summary = $"Group '{group.Name}' created by {creator.DisplayName}."
        }, ct);

        return await GetGroupDetailAsync(actorUserId, group.Id, ct);
    }

    public async Task<GroupDetailDto> GetGroupDetailAsync(string actorUserId, string groupId, CancellationToken ct = default)
    {
        var (group, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);
        var members = await _groups.GetGroupMembersAsync(groupId, ct);
        var visibleMembers = members.Where(m => m.Status is GroupMemberStatus.Active or GroupMemberStatus.Invited).ToList();
        var usersMap = await _users.GetByIdsAsync(visibleMembers.Select(m => m.UserId), ct);

        var memberDtos = visibleMembers
            .Where(m => usersMap.ContainsKey(m.UserId))
            .Select(m =>
            {
                var u = usersMap[m.UserId];
                return new GroupMemberDto(
                    u.Id,
                    u.DisplayName,
                    u.Email,
                    u.ProfileImageUrl,
                    m.Role,
                    m.Status,
                    m.JoinedAt);
            })
            .OrderByDescending(m => m.Role)
            .ThenBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new GroupDetailDto(
            group.Id,
            group.Name,
            group.Description,
            group.ImageUrl,
            group.Category,
            group.DefaultCurrency,
            group.CreatedByUserId,
            group.IsArchived,
            ToPermissionsDto(group.Permissions),
            actorMembership.Role,
            memberDtos,
            group.CreatedAt,
            group.UpdatedAt,
            group.ETag);
    }

    public async Task<GroupDetailDto> UpdateGroupAsync(string actorUserId, string groupId, UpdateGroupRequest request, CancellationToken ct = default)
    {
        var (group, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);
        if (actorMembership.Role is not (GroupMemberRole.Owner or GroupMemberRole.Admin))
        {
            throw new ForbiddenDomainException("Only group owners or administrators can update group settings.", "group_update_forbidden");
        }

        group.Name = request.Name.Trim();
        group.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        group.ImageUrl = string.IsNullOrWhiteSpace(request.ImageUrl) ? null : request.ImageUrl.Trim();
        group.Category = request.Category;
        group.DefaultCurrency = CurrencyRegistry.Normalize(request.DefaultCurrency);
        if (request.Permissions is not null && actorMembership.Role == GroupMemberRole.Owner)
        {
            group.Permissions = ToPermissionsEntity(request.Permissions);
        }
        group.UpdatedAt = DateTimeOffset.UtcNow;

        await _groups.UpdateAsync(group, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = group.Id,
            AggregateType = "Group",
            Action = "GroupUpdated",
            ActorUserId = actorUserId,
            Summary = $"Group '{group.Name}' settings updated."
        }, ct);

        return await GetGroupDetailAsync(actorUserId, groupId, ct);
    }

    public async Task<IReadOnlyList<GroupMemberDto>> ListMembersAsync(string actorUserId, string groupId, CancellationToken ct = default)
    {
        var detail = await GetGroupDetailAsync(actorUserId, groupId, ct);
        return detail.Members;
    }

    public async Task<GroupMemberDto> AddMemberAsync(string actorUserId, string groupId, AddGroupMemberRequest request, CancellationToken ct = default)
    {
        var (group, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);
        if (group.IsArchived)
        {
            throw new ValidationDomainException("Cannot add members to an archived group.", "group_archived");
        }

        var canAdd = actorMembership.Role is GroupMemberRole.Owner or GroupMemberRole.Admin
            || (actorMembership.Role == GroupMemberRole.Member && group.Permissions.MemberCanAddMembers);
        if (!canAdd)
        {
            throw new ForbiddenDomainException("You do not have permission to add members to this group.", "add_member_forbidden");
        }

        if (request.Role == GroupMemberRole.Owner)
        {
            throw new ValidationDomainException("Cannot add a member directly as Owner.", "cannot_assign_owner");
        }

        if (request.Role == GroupMemberRole.Admin && actorMembership.Role != GroupMemberRole.Owner && !group.Permissions.AdminCanChangeMemberRoles)
        {
            throw new ForbiddenDomainException("Only the group owner can assign Admin roles.", "role_change_forbidden");
        }

        var targetUser = await _users.GetByIdAsync(request.UserId, ct);
        if (targetUser is null || !targetUser.IsActive || targetUser.IsSuspended)
        {
            throw new NotFoundDomainException("Target user was not found or is inactive.", "user_not_found");
        }

        var existing = await _groups.GetMemberAsync(groupId, request.UserId, ct);
        if (existing is not null && existing.Status == GroupMemberStatus.Active)
        {
            throw new ConflictDomainException("User is already an active member of this group.", "already_group_member");
        }

        var now = DateTimeOffset.UtcNow;
        var member = existing ?? new GroupMember
        {
            GroupId = groupId,
            UserId = request.UserId
        };
        member.Role = request.Role;
        member.Status = GroupMemberStatus.Active;
        member.InvitedByUserId = actorUserId;
        member.JoinedAt = now;
        member.UpdatedAt = now;

        await _groups.UpsertMemberAsync(member, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = group.Id,
            AggregateType = "Group",
            Action = "MemberAdded",
            ActorUserId = actorUserId,
            Summary = $"Added {targetUser.DisplayName} as {member.Role}."
        }, ct);

        return new GroupMemberDto(
            targetUser.Id,
            targetUser.DisplayName,
            targetUser.Email,
            targetUser.ProfileImageUrl,
            member.Role,
            member.Status,
            member.JoinedAt);
    }

    public async Task RemoveMemberAsync(string actorUserId, string groupId, string targetUserId, CancellationToken ct = default)
    {
        var (_, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);

        if (actorUserId == targetUserId)
        {
            await LeaveGroupAsync(actorUserId, groupId, ct);
            return;
        }

        if (actorMembership.Role is not (GroupMemberRole.Owner or GroupMemberRole.Admin))
        {
            throw new ForbiddenDomainException("Only group owners or admins can remove members.", "remove_member_forbidden");
        }

        var target = await _groups.GetMemberAsync(groupId, targetUserId, ct);
        if (target is null || target.Status != GroupMemberStatus.Active)
        {
            throw new NotFoundDomainException("Group member was not found.", "member_not_found");
        }

        if (target.Role == GroupMemberRole.Owner)
        {
            throw new ForbiddenDomainException("The group owner cannot be removed.", "cannot_remove_owner");
        }

        if (target.Role == GroupMemberRole.Admin && actorMembership.Role != GroupMemberRole.Owner)
        {
            throw new ForbiddenDomainException("Only the group owner can remove an administrator.", "cannot_remove_admin");
        }

        // BR-014: Preserve historical expenses and settlements; only update membership status.
        target.Status = GroupMemberStatus.Removed;
        target.UpdatedAt = DateTimeOffset.UtcNow;
        await _groups.UpsertMemberAsync(target, ct);

        var targetUser = await _users.GetByIdAsync(targetUserId, ct);
        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = groupId,
            AggregateType = "Group",
            Action = "MemberRemoved",
            ActorUserId = actorUserId,
            Summary = $"Removed {targetUser?.DisplayName ?? targetUserId} from group."
        }, ct);
    }

    public async Task LeaveGroupAsync(string actorUserId, string groupId, CancellationToken ct = default)
    {
        var (_, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);
        if (actorMembership.Role == GroupMemberRole.Owner)
        {
            throw new ValidationDomainException("Group owner cannot leave the group.", "owner_cannot_leave");
        }

        // GROUP-010: Check outstanding balances in the group before leaving.
        var groupExpenses = await _expenses.GetByGroupIdAsync(groupId, ct);
        var groupSettlements = await _settlements.GetByGroupIdAsync(groupId, ct);
        var balanceReports = _balanceEngine.CalculateGroupBalances(groupId, groupExpenses, groupSettlements);

        var hasOutstanding = balanceReports.Any(r =>
            r.MemberBalances.Any(mb => mb.UserId == actorUserId && mb.NetBalanceMinor != 0));

        if (hasOutstanding)
        {
            throw new ValidationDomainException(
                "You must settle all outstanding balances in this group before leaving.",
                "outstanding_group_balance");
        }

        actorMembership.Status = GroupMemberStatus.Left;
        actorMembership.UpdatedAt = DateTimeOffset.UtcNow;
        await _groups.UpsertMemberAsync(actorMembership, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = groupId,
            AggregateType = "Group",
            Action = "MemberLeft",
            ActorUserId = actorUserId,
            Summary = "Member left the group."
        }, ct);
    }

    public async Task<GroupMemberDto> UpdateMemberRoleAsync(
        string actorUserId,
        string groupId,
        string targetUserId,
        UpdateMemberRoleRequest request,
        CancellationToken ct = default)
    {
        var (group, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);

        var canChange = actorMembership.Role == GroupMemberRole.Owner
            || (actorMembership.Role == GroupMemberRole.Admin && group.Permissions.AdminCanChangeMemberRoles);
        if (!canChange)
        {
            throw new ForbiddenDomainException("You do not have permission to change member roles.", "role_change_forbidden");
        }

        if (request.Role == GroupMemberRole.Owner)
        {
            throw new ValidationDomainException("Ownership cannot be assigned via role change.", "cannot_assign_owner");
        }

        var target = await _groups.GetMemberAsync(groupId, targetUserId, ct);
        if (target is null || target.Status != GroupMemberStatus.Active)
        {
            throw new NotFoundDomainException("Group member was not found.", "member_not_found");
        }

        if (target.Role == GroupMemberRole.Owner)
        {
            throw new ForbiddenDomainException("Owner role cannot be modified.", "cannot_modify_owner");
        }

        target.Role = request.Role;
        target.UpdatedAt = DateTimeOffset.UtcNow;
        await _groups.UpsertMemberAsync(target, ct);

        var targetUser = await _users.GetByIdAsync(targetUserId, ct)
            ?? throw new NotFoundDomainException("User not found.");

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = groupId,
            AggregateType = "Group",
            Action = "MemberRoleChanged",
            ActorUserId = actorUserId,
            Summary = $"Changed {targetUser.DisplayName}'s role to {target.Role}."
        }, ct);

        return new GroupMemberDto(
            targetUser.Id,
            targetUser.DisplayName,
            targetUser.Email,
            targetUser.ProfileImageUrl,
            target.Role,
            target.Status,
            target.JoinedAt);
    }

    public async Task<GroupDetailDto> SetArchiveStateAsync(string actorUserId, string groupId, bool archive, CancellationToken ct = default)
    {
        var (group, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);
        var canArchive = actorMembership.Role == GroupMemberRole.Owner
            || (actorMembership.Role == GroupMemberRole.Admin && group.Permissions.AdminCanArchiveGroup);
        if (!canArchive)
        {
            throw new ForbiddenDomainException("You do not have permission to archive or restore this group.", "archive_forbidden");
        }

        group.IsArchived = archive;
        group.UpdatedAt = DateTimeOffset.UtcNow;
        await _groups.UpdateAsync(group, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = group.Id,
            AggregateType = "Group",
            Action = archive ? "GroupArchived" : "GroupRestored",
            ActorUserId = actorUserId,
            Summary = archive ? $"Group '{group.Name}' archived." : $"Group '{group.Name}' restored."
        }, ct);

        return await GetGroupDetailAsync(actorUserId, groupId, ct);
    }

    public async Task DeleteGroupAsync(string actorUserId, string groupId, CancellationToken ct = default)
    {
        var (group, actorMembership) = await RequireActiveMemberAsync(actorUserId, groupId, ct);
        if (actorMembership.Role != GroupMemberRole.Owner)
        {
            throw new ForbiddenDomainException("Only the group owner can delete a group.", "delete_group_forbidden");
        }

        // GROUP-011: Prevent deletion when deletion would destroy required financial history.
        var expenses = await _expenses.GetByGroupIdAsync(groupId, ct);
        var settlements = await _settlements.GetByGroupIdAsync(groupId, ct);
        if (expenses.Count > 0 || settlements.Count > 0)
        {
            throw new ConflictDomainException(
                "Groups with financial history cannot be deleted. Archive the group instead.",
                "group_has_financial_history");
        }

        await _groups.DeleteAsync(group.Id, ct);
    }

    public async Task<IReadOnlyList<AuditEventDto>> GetActivityAsync(string actorUserId, string groupId, CancellationToken ct = default)
    {
        await RequireActiveMemberAsync(actorUserId, groupId, ct);
        var events = await _audit.GetByAggregateIdAsync(groupId, ct);
        var groupExpenses = await _expenses.GetByGroupIdAsync(groupId, ct);
        var groupSettlements = await _settlements.GetByGroupIdAsync(groupId, ct);

        var allEvents = new List<AuditEvent>(events);
        foreach (var exp in groupExpenses)
        {
            allEvents.AddRange(await _audit.GetByAggregateIdAsync(exp.Id, ct));
        }
        foreach (var set in groupSettlements)
        {
            allEvents.AddRange(await _audit.GetByAggregateIdAsync(set.Id, ct));
        }

        var users = await _users.GetByIdsAsync(allEvents.Select(e => e.ActorUserId).Distinct(), ct);
        return allEvents
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new AuditEventDto(
                e.Id,
                e.AggregateId,
                e.AggregateType,
                e.Action,
                e.ActorUserId,
                users.TryGetValue(e.ActorUserId, out var u) ? u.DisplayName : "Unknown",
                e.Summary,
                e.MetadataJson,
                e.CreatedAt))
            .ToList();
    }

    public async Task<(Group Group, GroupMember Membership)> RequireActiveMemberAsync(
        string actorUserId,
        string groupId,
        CancellationToken ct = default)
    {
        var group = await _groups.GetByIdAsync(groupId, ct)
            ?? throw new NotFoundDomainException("Group was not found.", "group_not_found");

        var membership = await _groups.GetMemberAsync(groupId, actorUserId, ct);
        if (membership is null || membership.Status != GroupMemberStatus.Active)
        {
            throw new ForbiddenDomainException("You do not have access to this group.", "group_access_denied");
        }

        return (group, membership);
    }

    private static GroupPermissionsConfig ToPermissionsEntity(GroupPermissionsDto? dto)
    {
        if (dto is null) return new GroupPermissionsConfig();
        return new GroupPermissionsConfig
        {
            AdminCanEditAnyExpense = dto.AdminCanEditAnyExpense,
            AdminCanDeleteAnyExpense = dto.AdminCanDeleteAnyExpense,
            MemberCanAddMembers = dto.MemberCanAddMembers,
            AdminCanChangeMemberRoles = dto.AdminCanChangeMemberRoles,
            AdminCanArchiveGroup = dto.AdminCanArchiveGroup
        };
    }

    private static GroupPermissionsDto ToPermissionsDto(GroupPermissionsConfig cfg) => new(
        cfg.AdminCanEditAnyExpense,
        cfg.AdminCanDeleteAnyExpense,
        cfg.MemberCanAddMembers,
        cfg.AdminCanChangeMemberRoles,
        cfg.AdminCanArchiveGroup);
}
