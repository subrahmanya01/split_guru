using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Application.Services;

public sealed class FriendService
{
    private readonly IFriendshipRepository _friendships;
    private readonly IUserRepository _users;
    private readonly IAuditRepository _audit;

    public FriendService(
        IFriendshipRepository friendships,
        IUserRepository users,
        IAuditRepository audit)
    {
        _friendships = friendships;
        _users = users;
        _audit = audit;
    }

    public async Task<IReadOnlyList<UserSummaryDto>> SearchUsersAsync(
        string actorUserId,
        string query,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
        {
            return [];
        }

        var found = await _users.SearchAsync(query.Trim(), 20, ct);
        return found
            .Where(u => u.Id != actorUserId && u.IsActive && !u.IsSuspended)
            .Select(u => new UserSummaryDto(u.Id, u.DisplayName, u.Email, u.ProfileImageUrl))
            .ToList();
    }

    public async Task<IReadOnlyList<FriendDto>> ListFriendsAsync(string actorUserId, CancellationToken ct = default)
    {
        var records = await _friendships.GetForUserAsync(actorUserId, ct);
        var accepted = records.Where(f => f.Status == FriendshipStatus.Accepted).ToList();
        if (accepted.Count == 0)
        {
            return [];
        }

        var users = await _users.GetByIdsAsync(accepted.Select(f => f.FriendUserId), ct);
        return accepted
            .Where(f => users.ContainsKey(f.FriendUserId))
            .Select(f =>
            {
                var friend = users[f.FriendUserId];
                return new FriendDto(
                    friend.Id,
                    friend.DisplayName,
                    friend.Email,
                    friend.ProfileImageUrl,
                    f.Status,
                    f.UpdatedAt);
            })
            .OrderBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<FriendRequestDto>> ListFriendRequestsAsync(string actorUserId, CancellationToken ct = default)
    {
        var records = await _friendships.GetForUserAsync(actorUserId, ct);
        var pending = records.Where(f => f.Status == FriendshipStatus.Pending).ToList();
        if (pending.Count == 0)
        {
            return [];
        }

        var users = await _users.GetByIdsAsync(pending.Select(f => f.FriendUserId), ct);
        return pending
            .Where(f => users.ContainsKey(f.FriendUserId))
            .Select(f =>
            {
                var other = users[f.FriendUserId];
                return new FriendRequestDto(
                    f.RequestGroupId,
                    other.Id,
                    other.DisplayName,
                    other.Email,
                    other.ProfileImageUrl,
                    f.Direction,
                    f.Status,
                    f.CreatedAt);
            })
            .OrderByDescending(r => r.CreatedAt)
            .ToList();
    }

    public async Task<FriendRequestDto> SendFriendRequestAsync(
        string actorUserId,
        SendFriendRequestDto request,
        CancellationToken ct = default)
    {
        if (actorUserId == request.TargetUserId)
        {
            throw new ValidationDomainException("You cannot send a friend request to yourself.", "self_friend_request");
        }

        var targetUser = await _users.GetByIdAsync(request.TargetUserId, ct);
        if (targetUser is null || !targetUser.IsActive || targetUser.IsSuspended)
        {
            throw new NotFoundDomainException("Target user was not found.", "user_not_found");
        }

        var existingActor = await _friendships.GetByUserAndFriendAsync(actorUserId, request.TargetUserId, ct);
        var existingTarget = await _friendships.GetByUserAndFriendAsync(request.TargetUserId, actorUserId, ct);

        if (existingActor is not null)
        {
            if (existingActor.Status == FriendshipStatus.Accepted)
            {
                throw new ConflictDomainException("You are already friends with this user.", "already_friends");
            }

            if (existingActor.Status == FriendshipStatus.Pending)
            {
                throw new ConflictDomainException("A pending friend request already exists between you and this user.", "duplicate_friend_request");
            }
        }

        var now = DateTimeOffset.UtcNow;
        var requestGroupId = Guid.NewGuid().ToString("N");
        var pairKey = Friendship.BuildPairKey(actorUserId, request.TargetUserId);

        var actorDoc = existingActor ?? new Friendship
        {
            UserId = actorUserId,
            FriendUserId = request.TargetUserId,
            PairKey = pairKey
        };
        actorDoc.RequestGroupId = requestGroupId;
        actorDoc.Direction = FriendshipDirection.Outgoing;
        actorDoc.Status = FriendshipStatus.Pending;
        actorDoc.InitiatedByUserId = actorUserId;
        actorDoc.UpdatedAt = now;
        if (existingActor is null) actorDoc.CreatedAt = now;

        var targetDoc = existingTarget ?? new Friendship
        {
            UserId = request.TargetUserId,
            FriendUserId = actorUserId,
            PairKey = pairKey
        };
        targetDoc.RequestGroupId = requestGroupId;
        targetDoc.Direction = FriendshipDirection.Incoming;
        targetDoc.Status = FriendshipStatus.Pending;
        targetDoc.InitiatedByUserId = actorUserId;
        targetDoc.UpdatedAt = now;
        if (existingTarget is null) targetDoc.CreatedAt = now;

        await _friendships.UpsertPairAsync(actorDoc, targetDoc, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = pairKey,
            AggregateType = "Friendship",
            Action = "FriendRequestSent",
            ActorUserId = actorUserId,
            Summary = $"Friend request sent to {targetUser.DisplayName}."
        }, ct);

        return new FriendRequestDto(
            requestGroupId,
            targetUser.Id,
            targetUser.DisplayName,
            targetUser.Email,
            targetUser.ProfileImageUrl,
            FriendshipDirection.Outgoing,
            FriendshipStatus.Pending,
            actorDoc.CreatedAt);
    }

    public async Task<FriendDto> AcceptFriendRequestAsync(
        string actorUserId,
        string requestId,
        CancellationToken ct = default)
    {
        var actorDoc = await _friendships.GetByRequestGroupIdForUserAsync(actorUserId, requestId, ct)
            ?? throw new NotFoundDomainException("Friend request was not found.", "friend_request_not_found");

        if (actorDoc.Status != FriendshipStatus.Pending || actorDoc.Direction != FriendshipDirection.Incoming)
        {
            throw new ForbiddenDomainException("Only the recipient of a pending friend request can accept it.", "invalid_friend_request_action");
        }

        var senderDoc = await _friendships.GetByUserAndFriendAsync(actorDoc.FriendUserId, actorUserId, ct)
            ?? throw new NotFoundDomainException("Corresponding friend request record was not found.");

        var now = DateTimeOffset.UtcNow;
        actorDoc.Status = FriendshipStatus.Accepted;
        actorDoc.UpdatedAt = now;

        senderDoc.Status = FriendshipStatus.Accepted;
        senderDoc.UpdatedAt = now;

        await _friendships.UpsertPairAsync(actorDoc, senderDoc, ct);

        var friendUser = await _users.GetByIdAsync(actorDoc.FriendUserId, ct)
            ?? throw new NotFoundDomainException("Friend user was not found.");

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = actorDoc.PairKey,
            AggregateType = "Friendship",
            Action = "FriendRequestAccepted",
            ActorUserId = actorUserId,
            Summary = $"Friend request accepted with {friendUser.DisplayName}."
        }, ct);

        return new FriendDto(
            friendUser.Id,
            friendUser.DisplayName,
            friendUser.Email,
            friendUser.ProfileImageUrl,
            FriendshipStatus.Accepted,
            now);
    }

    public async Task RejectFriendRequestAsync(
        string actorUserId,
        string requestId,
        CancellationToken ct = default)
    {
        var actorDoc = await _friendships.GetByRequestGroupIdForUserAsync(actorUserId, requestId, ct)
            ?? throw new NotFoundDomainException("Friend request was not found.", "friend_request_not_found");

        if (actorDoc.Status != FriendshipStatus.Pending || actorDoc.Direction != FriendshipDirection.Incoming)
        {
            throw new ForbiddenDomainException("Only the recipient of a pending friend request can reject it.", "invalid_friend_request_action");
        }

        var senderDoc = await _friendships.GetByUserAndFriendAsync(actorDoc.FriendUserId, actorUserId, ct)
            ?? throw new NotFoundDomainException("Corresponding friend request record was not found.");

        var now = DateTimeOffset.UtcNow;
        actorDoc.Status = FriendshipStatus.Rejected;
        actorDoc.UpdatedAt = now;

        senderDoc.Status = FriendshipStatus.Rejected;
        senderDoc.UpdatedAt = now;

        await _friendships.UpsertPairAsync(actorDoc, senderDoc, ct);
    }

    public async Task RemoveFriendAsync(
        string actorUserId,
        string friendUserId,
        CancellationToken ct = default)
    {
        var actorDoc = await _friendships.GetByUserAndFriendAsync(actorUserId, friendUserId, ct);
        var targetDoc = await _friendships.GetByUserAndFriendAsync(friendUserId, actorUserId, ct);

        if (actorDoc is null || actorDoc.Status != FriendshipStatus.Accepted || targetDoc is null)
        {
            throw new NotFoundDomainException("Active friendship was not found.", "friendship_not_found");
        }

        var now = DateTimeOffset.UtcNow;
        actorDoc.Status = FriendshipStatus.Removed;
        actorDoc.UpdatedAt = now;

        targetDoc.Status = FriendshipStatus.Removed;
        targetDoc.UpdatedAt = now;

        await _friendships.UpsertPairAsync(actorDoc, targetDoc, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = actorDoc.PairKey,
            AggregateType = "Friendship",
            Action = "FriendRemoved",
            ActorUserId = actorUserId,
            Summary = "Friendship removed."
        }, ct);
    }
}
