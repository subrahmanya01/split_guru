using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using SplitGuru.Application.Common;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Infrastructure.InMemory;

public sealed class InMemoryCosmosStore
{
    public ConcurrentDictionary<string, User> Users { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, RefreshToken> RefreshTokens { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, PasswordResetToken> PasswordResetTokens { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, EmailVerificationToken> EmailVerificationTokens { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, Friendship> Friendships { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, Group> Groups { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, GroupMember> GroupMembers { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, Expense> Expenses { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, Settlement> Settlements { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, IdempotencyRecord> IdempotencyRecords { get; } = new(StringComparer.Ordinal);
    public ConcurrentDictionary<string, UserBalanceView> BalanceViews { get; } = new(StringComparer.Ordinal);
    public ConcurrentQueue<AuditEvent> AuditEvents { get; } = new();

    private readonly object _concurrencyLock = new();

    public T Clone<T>(T value)
    {
        var json = JsonSerializer.Serialize(value);
        return JsonSerializer.Deserialize<T>(json)!;
    }

    public string NextETag() => $"\"{Guid.NewGuid():N}\"";

    public TResult WithLock<TResult>(Func<TResult> action)
    {
        lock (_concurrencyLock)
        {
            return action();
        }
    }
}

public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemoryUserRepository(InMemoryCosmosStore store) => _store = store;

    public Task<User?> GetByIdAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(_store.Users.TryGetValue(userId, out var u) ? _store.Clone(u) : null);

    public Task<IReadOnlyDictionary<string, User>> GetByIdsAsync(IEnumerable<string> userIds, CancellationToken ct = default)
    {
        var dict = new Dictionary<string, User>(StringComparer.Ordinal);
        foreach (var id in userIds.Distinct(StringComparer.Ordinal))
        {
            if (_store.Users.TryGetValue(id, out var u))
            {
                dict[id] = _store.Clone(u);
            }
        }
        return Task.FromResult<IReadOnlyDictionary<string, User>>(dict);
    }

    public Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct = default)
    {
        var user = _store.Users.Values.FirstOrDefault(u => u.NormalizedEmail == normalizedEmail);
        return Task.FromResult(user is null ? null : _store.Clone(user));
    }

    public Task<IReadOnlyList<User>> SearchAsync(string query, int limit = 20, CancellationToken ct = default)
    {
        var term = query.Trim();
        var results = _store.Users.Values
            .Where(u => u.IsActive &&
                (u.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                 u.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .Take(limit)
            .Select(_store.Clone)
            .ToList();
        return Task.FromResult<IReadOnlyList<User>>(results);
    }

    public Task<PagedResult<User>> ListAsync(string? query, int pageSize = 25, string? continuationToken = null, CancellationToken ct = default)
    {
        var filtered = _store.Users.Values.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            filtered = filtered.Where(u =>
                u.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                u.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = filtered.OrderByDescending(u => u.CreatedAt).ToList();
        var offset = int.TryParse(continuationToken, out var parsed) && parsed >= 0 ? parsed : 0;
        var page = ordered.Skip(offset).Take(pageSize).Select(_store.Clone).ToList();
        var next = offset + page.Count;
        var hasMore = next < ordered.Count;
        return Task.FromResult(new PagedResult<User>(page, hasMore ? next.ToString(CultureInfo.InvariantCulture) : null, hasMore, ordered.Count));
    }

    public Task<User> CreateAsync(User user, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            if (_store.Users.Values.Any(u => u.NormalizedEmail == user.NormalizedEmail))
            {
                throw new ConflictDomainException("An account with this email already exists.", "email_already_exists");
            }
            var clone = _store.Clone(user);
            clone.ETag = _store.NextETag();
            _store.Users[clone.Id] = clone;
            return _store.Clone(clone);
        }));
    }

    public Task<User> UpdateAsync(User user, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            if (!_store.Users.TryGetValue(user.Id, out var existing))
            {
                throw new NotFoundDomainException("User not found.");
            }
            if (!string.IsNullOrWhiteSpace(user.ETag) && !string.Equals(existing.ETag, user.ETag, StringComparison.Ordinal))
            {
                throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
            }
            var clone = _store.Clone(user);
            clone.ETag = _store.NextETag();
            _store.Users[clone.Id] = clone;
            return _store.Clone(clone);
        }));
    }

    public Task SaveRefreshTokenAsync(RefreshToken token, CancellationToken ct = default)
    {
        _store.RefreshTokens[token.Id] = _store.Clone(token);
        return Task.CompletedTask;
    }

    public Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var found = _store.RefreshTokens.Values.FirstOrDefault(t => t.TokenHash == tokenHash);
        return Task.FromResult(found is null ? null : _store.Clone(found));
    }

    public Task UpdateRefreshTokenAsync(RefreshToken token, CancellationToken ct = default)
    {
        _store.RefreshTokens[token.Id] = _store.Clone(token);
        return Task.CompletedTask;
    }

    public Task SavePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default)
    {
        _store.PasswordResetTokens[token.Id] = _store.Clone(token);
        return Task.CompletedTask;
    }

    public Task<PasswordResetToken?> GetPasswordResetTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var found = _store.PasswordResetTokens.Values.FirstOrDefault(t => t.TokenHash == tokenHash);
        return Task.FromResult(found is null ? null : _store.Clone(found));
    }

    public Task UpdatePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default)
    {
        _store.PasswordResetTokens[token.Id] = _store.Clone(token);
        return Task.CompletedTask;
    }

    public Task SaveEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default)
    {
        _store.EmailVerificationTokens[token.Id] = _store.Clone(token);
        return Task.CompletedTask;
    }

    public Task<EmailVerificationToken?> GetEmailVerificationTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var found = _store.EmailVerificationTokens.Values.FirstOrDefault(t => t.TokenHash == tokenHash);
        return Task.FromResult(found is null ? null : _store.Clone(found));
    }

    public Task UpdateEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default)
    {
        _store.EmailVerificationTokens[token.Id] = _store.Clone(token);
        return Task.CompletedTask;
    }
}

public sealed class InMemoryFriendshipRepository : IFriendshipRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemoryFriendshipRepository(InMemoryCosmosStore store) => _store = store;

    private static string Key(string userId, string friendId) => $"{userId}:{friendId}";

    public Task<IReadOnlyList<Friendship>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var list = _store.Friendships.Values
            .Where(f => f.UserId == userId)
            .Select(_store.Clone)
            .ToList();
        return Task.FromResult<IReadOnlyList<Friendship>>(list);
    }

    public Task<Friendship?> GetByUserAndFriendAsync(string userId, string friendUserId, CancellationToken ct = default)
    {
        return Task.FromResult(_store.Friendships.TryGetValue(Key(userId, friendUserId), out var f) ? _store.Clone(f) : null);
    }

    public Task<Friendship?> GetByRequestGroupIdForUserAsync(string userId, string requestGroupId, CancellationToken ct = default)
    {
        var found = _store.Friendships.Values.FirstOrDefault(f => f.UserId == userId && f.RequestGroupId == requestGroupId);
        return Task.FromResult(found is null ? null : _store.Clone(found));
    }

    public Task UpsertPairAsync(Friendship userPerspective, Friendship friendPerspective, CancellationToken ct = default)
    {
        _store.WithLock(() =>
        {
            var u = _store.Clone(userPerspective);
            u.ETag = _store.NextETag();
            var f = _store.Clone(friendPerspective);
            f.ETag = _store.NextETag();
            _store.Friendships[Key(u.UserId, u.FriendUserId)] = u;
            _store.Friendships[Key(f.UserId, f.FriendUserId)] = f;
            return true;
        });
        return Task.CompletedTask;
    }
}

public sealed class InMemoryGroupRepository : IGroupRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemoryGroupRepository(InMemoryCosmosStore store) => _store = store;

    private static string MemberKey(string groupId, string userId) => $"{groupId}:{userId}";

    public Task<Group?> GetByIdAsync(string groupId, CancellationToken ct = default) =>
        Task.FromResult(_store.Groups.TryGetValue(groupId, out var g) ? _store.Clone(g) : null);

    public Task<IReadOnlyDictionary<string, Group>> GetByIdsAsync(IEnumerable<string> groupIds, CancellationToken ct = default)
    {
        var dict = new Dictionary<string, Group>(StringComparer.Ordinal);
        foreach (var id in groupIds.Distinct(StringComparer.Ordinal))
        {
            if (_store.Groups.TryGetValue(id, out var g))
            {
                dict[id] = _store.Clone(g);
            }
        }
        return Task.FromResult<IReadOnlyDictionary<string, Group>>(dict);
    }

    public Task CreateGroupWithOwnerAsync(Group group, GroupMember ownerMember, CancellationToken ct = default)
    {
        _store.WithLock(() =>
        {
            var g = _store.Clone(group);
            g.ETag = _store.NextETag();
            var m = _store.Clone(ownerMember);
            m.ETag = _store.NextETag();
            _store.Groups[g.Id] = g;
            _store.GroupMembers[MemberKey(m.GroupId, m.UserId)] = m;
            return true;
        });
        return Task.CompletedTask;
    }

    public Task<Group> UpdateAsync(Group group, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            if (!_store.Groups.TryGetValue(group.Id, out var existing))
            {
                throw new NotFoundDomainException("Group not found.");
            }
            if (!string.IsNullOrWhiteSpace(group.ETag) && !string.Equals(existing.ETag, group.ETag, StringComparison.Ordinal))
            {
                throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
            }
            var clone = _store.Clone(group);
            clone.ETag = _store.NextETag();
            _store.Groups[clone.Id] = clone;
            return _store.Clone(clone);
        }));
    }

    public Task DeleteAsync(string groupId, CancellationToken ct = default)
    {
        _store.Groups.TryRemove(groupId, out _);
        foreach (var key in _store.GroupMembers.Keys.Where(k => k.StartsWith(groupId + ":", StringComparison.Ordinal)).ToList())
        {
            _store.GroupMembers.TryRemove(key, out _);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<GroupMember>> GetGroupMembersAsync(string groupId, CancellationToken ct = default)
    {
        var list = _store.GroupMembers.Values
            .Where(m => m.GroupId == groupId)
            .Select(_store.Clone)
            .ToList();
        return Task.FromResult<IReadOnlyList<GroupMember>>(list);
    }

    public Task<GroupMember?> GetMemberAsync(string groupId, string userId, CancellationToken ct = default) =>
        Task.FromResult(_store.GroupMembers.TryGetValue(MemberKey(groupId, userId), out var m) ? _store.Clone(m) : null);

    public Task<IReadOnlyList<GroupMember>> GetMembershipsForUserAsync(string userId, CancellationToken ct = default)
    {
        var list = _store.GroupMembers.Values
            .Where(m => m.UserId == userId)
            .Select(_store.Clone)
            .ToList();
        return Task.FromResult<IReadOnlyList<GroupMember>>(list);
    }

    public Task<GroupMember> UpsertMemberAsync(GroupMember member, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            var clone = _store.Clone(member);
            clone.ETag = _store.NextETag();
            _store.GroupMembers[MemberKey(clone.GroupId, clone.UserId)] = clone;
            return _store.Clone(clone);
        }));
    }
}

public sealed class InMemoryExpenseRepository : IExpenseRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemoryExpenseRepository(InMemoryCosmosStore store) => _store = store;

    public Task<Expense?> GetByIdAsync(string expenseId, CancellationToken ct = default) =>
        Task.FromResult(_store.Expenses.TryGetValue(expenseId, out var e) ? _store.Clone(e) : null);

    public Task<IReadOnlyList<Expense>> GetByGroupIdAsync(string groupId, CancellationToken ct = default)
    {
        var list = _store.Expenses.Values.Where(e => e.GroupId == groupId).Select(_store.Clone).ToList();
        return Task.FromResult<IReadOnlyList<Expense>>(list);
    }

    public Task<IReadOnlyList<Expense>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var list = _store.Expenses.Values.Where(e => e.ParticipantUserIds.Contains(userId)).Select(_store.Clone).ToList();
        return Task.FromResult<IReadOnlyList<Expense>>(list);
    }

    public Task<IReadOnlyList<Expense>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default)
    {
        var pk = Expense.BuildPartitionKey(null, [userAId, userBId]);
        var list = _store.Expenses.Values.Where(e => e.PartitionKey == pk).Select(_store.Clone).ToList();
        return Task.FromResult<IReadOnlyList<Expense>>(list);
    }

    public Task<Expense> CreateAsync(Expense expense, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            var clone = _store.Clone(expense);
            clone.ETag = _store.NextETag();
            _store.Expenses[clone.Id] = clone;
            return _store.Clone(clone);
        }));
    }

    public Task<Expense> UpdateAsync(Expense expense, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            if (!_store.Expenses.TryGetValue(expense.Id, out var existing))
            {
                throw new NotFoundDomainException("Expense not found.");
            }
            if (!string.IsNullOrWhiteSpace(expense.ETag) && !string.Equals(existing.ETag, expense.ETag, StringComparison.Ordinal))
            {
                throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
            }
            var clone = _store.Clone(expense);
            clone.ETag = _store.NextETag();
            _store.Expenses[clone.Id] = clone;
            return _store.Clone(clone);
        }));
    }
}

public sealed class InMemorySettlementRepository : ISettlementRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemorySettlementRepository(InMemoryCosmosStore store) => _store = store;

    public Task<Settlement?> GetByIdAsync(string settlementId, CancellationToken ct = default) =>
        Task.FromResult(_store.Settlements.TryGetValue(settlementId, out var s) ? _store.Clone(s) : null);

    public Task<IReadOnlyList<Settlement>> GetByGroupIdAsync(string groupId, CancellationToken ct = default)
    {
        var list = _store.Settlements.Values.Where(s => s.GroupId == groupId).Select(_store.Clone).ToList();
        return Task.FromResult<IReadOnlyList<Settlement>>(list);
    }

    public Task<IReadOnlyList<Settlement>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var list = _store.Settlements.Values
            .Where(s => s.PayerUserId == userId || s.RecipientUserId == userId)
            .Select(_store.Clone)
            .ToList();
        return Task.FromResult<IReadOnlyList<Settlement>>(list);
    }

    public Task<IReadOnlyList<Settlement>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default)
    {
        var pk = Settlement.BuildPartitionKey(null, userAId, userBId);
        var list = _store.Settlements.Values.Where(s => s.PartitionKey == pk).Select(_store.Clone).ToList();
        return Task.FromResult<IReadOnlyList<Settlement>>(list);
    }

    public Task<Settlement> CreateAsync(Settlement settlement, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            var clone = _store.Clone(settlement);
            clone.ETag = _store.NextETag();
            _store.Settlements[clone.Id] = clone;
            return _store.Clone(clone);
        }));
    }

    public Task<Settlement> UpdateAsync(Settlement settlement, CancellationToken ct = default)
    {
        return Task.FromResult(_store.WithLock(() =>
        {
            if (!_store.Settlements.TryGetValue(settlement.Id, out var existing))
            {
                throw new NotFoundDomainException("Settlement not found.");
            }
            if (!string.IsNullOrWhiteSpace(settlement.ETag) && !string.Equals(existing.ETag, settlement.ETag, StringComparison.Ordinal))
            {
                throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
            }
            var clone = _store.Clone(settlement);
            clone.ETag = _store.NextETag();
            _store.Settlements[clone.Id] = clone;
            return _store.Clone(clone);
        }));
    }
}

public sealed class InMemoryIdempotencyRepository : IIdempotencyRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemoryIdempotencyRepository(InMemoryCosmosStore store) => _store = store;

    private static string Key(string userId, string operation, string idemKey) => $"{userId}:{operation}:{idemKey}";

    public Task<IdempotencyRecord?> GetAsync(string userId, string operation, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(_store.IdempotencyRecords.TryGetValue(Key(userId, operation, idempotencyKey), out var r) ? _store.Clone(r) : null);

    public Task SaveAsync(IdempotencyRecord record, CancellationToken ct = default)
    {
        var key = $"{record.UserId}:{record.Id}";
        _store.IdempotencyRecords[key] = _store.Clone(record);
        return Task.CompletedTask;
    }
}

public sealed class InMemoryAuditRepository : IAuditRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemoryAuditRepository(InMemoryCosmosStore store) => _store = store;

    public Task AppendAsync(AuditEvent auditEvent, CancellationToken ct = default)
    {
        _store.AuditEvents.Enqueue(_store.Clone(auditEvent));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditEvent>> GetByAggregateIdAsync(string aggregateId, CancellationToken ct = default)
    {
        var list = _store.AuditEvents
            .Where(e => e.AggregateId == aggregateId)
            .OrderByDescending(e => e.CreatedAt)
            .Select(_store.Clone)
            .ToList();
        return Task.FromResult<IReadOnlyList<AuditEvent>>(list);
    }

    public Task<PagedResult<AuditEvent>> QueryRecentAsync(string? aggregateType = null, int pageSize = 50, string? continuationToken = null, CancellationToken ct = default)
    {
        var filtered = _store.AuditEvents.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(aggregateType))
        {
            filtered = filtered.Where(e => string.Equals(e.AggregateType, aggregateType, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = filtered.OrderByDescending(e => e.CreatedAt).ToList();
        var offset = int.TryParse(continuationToken, out var parsed) && parsed >= 0 ? parsed : 0;
        var page = ordered.Skip(offset).Take(pageSize).Select(_store.Clone).ToList();
        var next = offset + page.Count;
        var hasMore = next < ordered.Count;
        return Task.FromResult(new PagedResult<AuditEvent>(page, hasMore ? next.ToString(CultureInfo.InvariantCulture) : null, hasMore, ordered.Count));
    }
}

public sealed class InMemoryUserBalanceViewRepository : IUserBalanceViewRepository
{
    private readonly InMemoryCosmosStore _store;

    public InMemoryUserBalanceViewRepository(InMemoryCosmosStore store) => _store = store;

    public Task<UserBalanceView?> GetByUserIdAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(_store.BalanceViews.TryGetValue(userId, out var v) ? _store.Clone(v) : null);

    public Task UpsertAsync(UserBalanceView view, CancellationToken ct = default)
    {
        var clone = _store.Clone(view);
        clone.ETag = _store.NextETag();
        _store.BalanceViews[view.UserId] = clone;
        return Task.CompletedTask;
    }
}
