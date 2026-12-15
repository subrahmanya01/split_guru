using SplitGuru.Application.Common;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Application.Services;

public sealed class AdminService
{
    private readonly IUserRepository _users;
    private readonly IAuditRepository _audit;

    public AdminService(IUserRepository users, IAuditRepository audit)
    {
        _users = users;
        _audit = audit;
    }

    public async Task<PagedResult<AdminUserDto>> ListUsersAsync(
        string? query,
        int pageSize = 25,
        string? continuationToken = null,
        CancellationToken ct = default)
    {
        var paged = await _users.ListAsync(query, pageSize, continuationToken, ct);
        var items = paged.Items.Select(u => new AdminUserDto(
            u.Id,
            u.Email,
            u.DisplayName,
            u.Role,
            u.IsActive,
            u.IsSuspended,
            u.EmailVerified,
            u.CreatedAt)).ToList();

        return new PagedResult<AdminUserDto>(items, paged.ContinuationToken, paged.HasMore, paged.TotalCount);
    }

    public async Task<AdminUserDto> SetSuspensionAsync(
        string adminUserId,
        string targetUserId,
        AdminSuspendUserRequest request,
        CancellationToken ct = default)
    {
        if (adminUserId == targetUserId)
        {
            throw new ValidationDomainException("Administrators cannot suspend themselves.", "self_suspend_forbidden");
        }

        var user = await _users.GetByIdAsync(targetUserId, ct)
            ?? throw new NotFoundDomainException("User account was not found.");

        user.IsSuspended = request.Suspend;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        var updated = await _users.UpdateAsync(user, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = user.Id,
            AggregateType = "User",
            Action = request.Suspend ? "UserSuspended" : "UserReactivated",
            ActorUserId = adminUserId,
            Summary = request.Suspend
                ? $"Account suspended by admin. Reason: {request.Reason ?? "N/A"}"
                : "Account reactivated by admin."
        }, ct);

        return new AdminUserDto(
            updated.Id,
            updated.Email,
            updated.DisplayName,
            updated.Role,
            updated.IsActive,
            updated.IsSuspended,
            updated.EmailVerified,
            updated.CreatedAt);
    }

    public async Task<PagedResult<AuditEventDto>> ListAuditEventsAsync(
        string? aggregateType,
        int pageSize = 50,
        string? continuationToken = null,
        CancellationToken ct = default)
    {
        var paged = await _audit.QueryRecentAsync(aggregateType, pageSize, continuationToken, ct);
        var users = await _users.GetByIdsAsync(paged.Items.Select(e => e.ActorUserId).Distinct(), ct);

        var items = paged.Items.Select(e => new AuditEventDto(
            e.Id,
            e.AggregateId,
            e.AggregateType,
            e.Action,
            e.ActorUserId,
            users.TryGetValue(e.ActorUserId, out var u) ? u.DisplayName : "System",
            e.Summary,
            e.MetadataJson,
            e.CreatedAt)).ToList();

        return new PagedResult<AuditEventDto>(items, paged.ContinuationToken, paged.HasMore, paged.TotalCount);
    }
}
