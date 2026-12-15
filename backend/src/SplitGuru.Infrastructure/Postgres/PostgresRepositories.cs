using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SplitGuru.Application.Common;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Infrastructure.Postgres;

public sealed class PostgresDbInitializer
{
    private readonly SplitGuruDbContext _db;

    public PostgresDbInitializer(SplitGuruDbContext db) => _db = db;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var script = _db.Database.GenerateCreateScript();
        var idempotentScript = script
            .Replace("CREATE TABLE ", "CREATE TABLE IF NOT EXISTS ", StringComparison.Ordinal)
            .Replace("CREATE UNIQUE INDEX ", "CREATE UNIQUE INDEX IF NOT EXISTS ", StringComparison.Ordinal)
            .Replace("CREATE INDEX ", "CREATE INDEX IF NOT EXISTS ", StringComparison.Ordinal);

        await _db.Database.ExecuteSqlRawAsync(idempotentScript, ct);
    }
}

internal static class PostgresErrorHelpers
{
    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation;
}

public sealed class PostgresUserRepository : IUserRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresUserRepository(SplitGuruDbContext db) => _db = db;

    public async Task<User?> GetByIdAsync(string userId, CancellationToken ct = default)
    {
        var row = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId, ct);
        return row?.ToDomain();
    }

    public async Task<IReadOnlyDictionary<string, User>> GetByIdsAsync(IEnumerable<string> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0) return new Dictionary<string, User>(StringComparer.Ordinal);

        var rows = await _db.Users.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        return rows.ToDictionary(r => r.Id, r => r.ToDomain(), StringComparer.Ordinal);
    }

    public async Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct = default)
    {
        var row = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.NormalizedEmail == normalizedEmail, ct);
        return row?.ToDomain();
    }

    public async Task<IReadOnlyList<User>> SearchAsync(string query, int limit = 20, CancellationToken ct = default)
    {
        var pattern = $"%{query.Trim()}%";
        var rows = await _db.Users.AsNoTracking()
            .Where(x => x.IsActive && (EF.Functions.ILike(x.Email, pattern) || EF.Functions.ILike(x.DisplayName, pattern)))
            .Take(limit)
            .ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<PagedResult<User>> ListAsync(string? query, int pageSize = 25, string? continuationToken = null, CancellationToken ct = default)
    {
        var q = _db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var pattern = $"%{query.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.Email, pattern) || EF.Functions.ILike(x.DisplayName, pattern));
        }

        var total = await q.CountAsync(ct);
        var offset = int.TryParse(continuationToken, out var parsed) && parsed >= 0 ? parsed : 0;
        var rows = await q.OrderByDescending(x => x.CreatedAt).Skip(offset).Take(pageSize).ToListAsync(ct);
        var next = offset + rows.Count;
        var hasMore = next < total;

        return new PagedResult<User>(
            rows.Select(r => r.ToDomain()).ToList(),
            hasMore ? next.ToString(CultureInfo.InvariantCulture) : null,
            hasMore,
            total);
    }

    public async Task<User> CreateAsync(User user, CancellationToken ct = default)
    {
        var row = user.ToRow(PostgresMappers.NewETag());
        _db.Users.Add(row);
        try
        {
            await _db.SaveChangesAsync(ct);
            _db.Entry(row).State = EntityState.Detached;
            return row.ToDomain();
        }
        catch (DbUpdateException ex) when (PostgresErrorHelpers.IsUniqueViolation(ex))
        {
            _db.Entry(row).State = EntityState.Detached;
            throw new ConflictDomainException("An account with this email already exists.", "email_already_exists");
        }
    }

    public async Task<User> UpdateAsync(User user, CancellationToken ct = default)
    {
        var newTag = PostgresMappers.NewETag();
        var row = user.ToRow(newTag);
        _db.Users.Attach(row);
        var entry = _db.Entry(row);
        entry.State = EntityState.Modified;
        if (!string.IsNullOrWhiteSpace(user.ETag))
        {
            entry.Property(x => x.ETag).OriginalValue = user.ETag;
        }
        else
        {
            entry.Property(x => x.ETag).IsModified = true;
        }

        try
        {
            await _db.SaveChangesAsync(ct);
            entry.State = EntityState.Detached;
            return row.ToDomain();
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
        }
    }

    public async Task SaveRefreshTokenAsync(RefreshToken token, CancellationToken ct = default)
    {
        var row = new AuthTokenRow
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "Refresh",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt.ToUniversalTime(),
            IsRevokedOrUsed = token.IsRevoked,
            RevokedAt = token.RevokedAt?.ToUniversalTime(),
            ReplacedByTokenId = token.ReplacedByTokenId,
            CreatedAt = token.CreatedAt.ToUniversalTime()
        };
        _db.AuthTokens.Add(row);
        await _db.SaveChangesAsync(ct);
        _db.Entry(row).State = EntityState.Detached;
    }

    public async Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var d = await _db.AuthTokens.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TokenType == "Refresh" && x.TokenHash == tokenHash, ct);
        return d is null ? null : new RefreshToken
        {
            Id = d.Id,
            UserId = d.UserId,
            TokenHash = d.TokenHash,
            ExpiresAt = d.ExpiresAt,
            IsRevoked = d.IsRevokedOrUsed,
            RevokedAt = d.RevokedAt,
            ReplacedByTokenId = d.ReplacedByTokenId,
            CreatedAt = d.CreatedAt
        };
    }

    public async Task UpdateRefreshTokenAsync(RefreshToken token, CancellationToken ct = default)
    {
        await _db.AuthTokens
            .Where(x => x.Id == token.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsRevokedOrUsed, token.IsRevoked)
                .SetProperty(x => x.RevokedAt, token.RevokedAt.HasValue ? token.RevokedAt.Value.ToUniversalTime() : null)
                .SetProperty(x => x.ReplacedByTokenId, token.ReplacedByTokenId), ct);
    }

    public async Task SavePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default)
    {
        var row = new AuthTokenRow
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "PasswordReset",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt.ToUniversalTime(),
            IsRevokedOrUsed = token.IsUsed,
            CreatedAt = token.CreatedAt.ToUniversalTime()
        };
        _db.AuthTokens.Add(row);
        await _db.SaveChangesAsync(ct);
        _db.Entry(row).State = EntityState.Detached;
    }

    public async Task<PasswordResetToken?> GetPasswordResetTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var d = await _db.AuthTokens.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TokenType == "PasswordReset" && x.TokenHash == tokenHash, ct);
        return d is null ? null : new PasswordResetToken
        {
            Id = d.Id,
            UserId = d.UserId,
            TokenHash = d.TokenHash,
            ExpiresAt = d.ExpiresAt,
            IsUsed = d.IsRevokedOrUsed,
            CreatedAt = d.CreatedAt
        };
    }

    public Task UpdatePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default) =>
        _db.AuthTokens
            .Where(x => x.Id == token.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRevokedOrUsed, token.IsUsed), ct);

    public async Task SaveEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default)
    {
        var row = new AuthTokenRow
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "EmailVerify",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt.ToUniversalTime(),
            IsRevokedOrUsed = token.IsUsed,
            CreatedAt = token.CreatedAt.ToUniversalTime()
        };
        _db.AuthTokens.Add(row);
        await _db.SaveChangesAsync(ct);
        _db.Entry(row).State = EntityState.Detached;
    }

    public async Task<EmailVerificationToken?> GetEmailVerificationTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var d = await _db.AuthTokens.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TokenType == "EmailVerify" && x.TokenHash == tokenHash, ct);
        return d is null ? null : new EmailVerificationToken
        {
            Id = d.Id,
            UserId = d.UserId,
            TokenHash = d.TokenHash,
            ExpiresAt = d.ExpiresAt,
            IsUsed = d.IsRevokedOrUsed,
            CreatedAt = d.CreatedAt
        };
    }

    public Task UpdateEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default) =>
        _db.AuthTokens
            .Where(x => x.Id == token.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRevokedOrUsed, token.IsUsed), ct);
}

public sealed class PostgresFriendshipRepository : IFriendshipRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresFriendshipRepository(SplitGuruDbContext db) => _db = db;

    public async Task<IReadOnlyList<Friendship>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _db.Friendships.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<Friendship?> GetByUserAndFriendAsync(string userId, string friendUserId, CancellationToken ct = default)
    {
        var row = await _db.Friendships.AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId && x.FriendUserId == friendUserId, ct);
        return row?.ToDomain();
    }

    public async Task<Friendship?> GetByRequestGroupIdForUserAsync(string userId, string requestGroupId, CancellationToken ct = default)
    {
        var row = await _db.Friendships.AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId && x.RequestGroupId == requestGroupId, ct);
        return row?.ToDomain();
    }

    public async Task UpsertPairAsync(Friendship userPerspective, Friendship friendPerspective, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await UpsertSingleAsync(userPerspective, ct);
            await UpsertSingleAsync(friendPerspective, ct);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            _db.ChangeTracker.Clear();
        });
    }

    private async Task UpsertSingleAsync(Friendship f, CancellationToken ct)
    {
        var existing = await _db.Friendships.FirstOrDefaultAsync(x => x.UserId == f.UserId && x.FriendUserId == f.FriendUserId, ct);
        var newTag = PostgresMappers.NewETag();
        if (existing is null)
        {
            _db.Friendships.Add(f.ToRow(newTag));
        }
        else
        {
            existing.RequestGroupId = f.RequestGroupId;
            existing.Direction = f.Direction;
            existing.Status = f.Status;
            existing.InitiatedByUserId = f.InitiatedByUserId;
            existing.UpdatedAt = f.UpdatedAt.ToUniversalTime();
            existing.ETag = newTag;
        }
    }
}

public sealed class PostgresGroupRepository : IGroupRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresGroupRepository(SplitGuruDbContext db) => _db = db;

    public async Task<Group?> GetByIdAsync(string groupId, CancellationToken ct = default)
    {
        var row = await _db.Groups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == groupId, ct);
        return row?.ToDomain();
    }

    public async Task<IReadOnlyDictionary<string, Group>> GetByIdsAsync(IEnumerable<string> groupIds, CancellationToken ct = default)
    {
        var ids = groupIds.Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0) return new Dictionary<string, Group>(StringComparer.Ordinal);

        var rows = await _db.Groups.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        return rows.ToDictionary(r => r.Id, r => r.ToDomain(), StringComparer.Ordinal);
    }

    public async Task CreateGroupWithOwnerAsync(Group group, GroupMember ownerMember, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            _db.Groups.Add(group.ToRow(PostgresMappers.NewETag()));
            _db.GroupMembers.Add(ownerMember.ToRow(PostgresMappers.NewETag()));
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            _db.ChangeTracker.Clear();
        });
    }

    public async Task<Group> UpdateAsync(Group group, CancellationToken ct = default)
    {
        var row = group.ToRow(PostgresMappers.NewETag());
        _db.Groups.Attach(row);
        var entry = _db.Entry(row);
        entry.State = EntityState.Modified;
        if (!string.IsNullOrWhiteSpace(group.ETag))
        {
            entry.Property(x => x.ETag).OriginalValue = group.ETag;
        }

        try
        {
            await _db.SaveChangesAsync(ct);
            entry.State = EntityState.Detached;
            return row.ToDomain();
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
        }
    }

    public async Task DeleteAsync(string groupId, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await _db.GroupMembers.Where(x => x.GroupId == groupId).ExecuteDeleteAsync(ct);
            await _db.Groups.Where(x => x.Id == groupId).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<IReadOnlyList<GroupMember>> GetGroupMembersAsync(string groupId, CancellationToken ct = default)
    {
        var rows = await _db.GroupMembers.AsNoTracking().Where(x => x.GroupId == groupId).ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<GroupMember?> GetMemberAsync(string groupId, string userId, CancellationToken ct = default)
    {
        var row = await _db.GroupMembers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.GroupId == groupId && x.UserId == userId, ct);
        return row?.ToDomain();
    }

    public async Task<IReadOnlyList<GroupMember>> GetMembershipsForUserAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _db.GroupMembers.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<GroupMember> UpsertMemberAsync(GroupMember member, CancellationToken ct = default)
    {
        var existing = await _db.GroupMembers
            .FirstOrDefaultAsync(x => x.GroupId == member.GroupId && x.UserId == member.UserId, ct);
        var newTag = PostgresMappers.NewETag();

        if (existing is null)
        {
            var row = member.ToRow(newTag);
            _db.GroupMembers.Add(row);
            await _db.SaveChangesAsync(ct);
            _db.Entry(row).State = EntityState.Detached;
            return row.ToDomain();
        }

        existing.Role = member.Role;
        existing.Status = member.Status;
        existing.InvitedByUserId = member.InvitedByUserId;
        existing.JoinedAt = member.JoinedAt.ToUniversalTime();
        existing.UpdatedAt = member.UpdatedAt.ToUniversalTime();
        existing.ETag = newTag;

        await _db.SaveChangesAsync(ct);
        _db.Entry(existing).State = EntityState.Detached;
        return existing.ToDomain();
    }
}

public sealed class PostgresExpenseRepository : IExpenseRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresExpenseRepository(SplitGuruDbContext db) => _db = db;

    public async Task<Expense?> GetByIdAsync(string expenseId, CancellationToken ct = default)
    {
        var row = await _db.Expenses.AsNoTracking().FirstOrDefaultAsync(x => x.Id == expenseId, ct);
        return row?.ToDomain();
    }

    public async Task<IReadOnlyList<Expense>> GetByGroupIdAsync(string groupId, CancellationToken ct = default)
    {
        var rows = await _db.Expenses.AsNoTracking().Where(x => x.GroupId == groupId).ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Expense>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _db.Expenses.AsNoTracking()
            .Where(x => x.ParticipantUserIds.Contains(userId))
            .ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Expense>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default)
    {
        var pk = Expense.BuildPartitionKey(null, [userAId, userBId]);
        var rows = await _db.Expenses.AsNoTracking().Where(x => x.PartitionKey == pk).ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<Expense> CreateAsync(Expense expense, CancellationToken ct = default)
    {
        var row = expense.ToRow(PostgresMappers.NewETag());
        _db.Expenses.Add(row);
        await _db.SaveChangesAsync(ct);
        _db.Entry(row).State = EntityState.Detached;
        return row.ToDomain();
    }

    public async Task<Expense> UpdateAsync(Expense expense, CancellationToken ct = default)
    {
        var row = expense.ToRow(PostgresMappers.NewETag());
        _db.Expenses.Attach(row);
        var entry = _db.Entry(row);
        entry.State = EntityState.Modified;
        if (!string.IsNullOrWhiteSpace(expense.ETag))
        {
            entry.Property(x => x.ETag).OriginalValue = expense.ETag;
        }

        try
        {
            await _db.SaveChangesAsync(ct);
            entry.State = EntityState.Detached;
            return row.ToDomain();
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
        }
    }
}

public sealed class PostgresSettlementRepository : ISettlementRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresSettlementRepository(SplitGuruDbContext db) => _db = db;

    public async Task<Settlement?> GetByIdAsync(string settlementId, CancellationToken ct = default)
    {
        var row = await _db.Settlements.AsNoTracking().FirstOrDefaultAsync(x => x.Id == settlementId, ct);
        return row?.ToDomain();
    }

    public async Task<IReadOnlyList<Settlement>> GetByGroupIdAsync(string groupId, CancellationToken ct = default)
    {
        var rows = await _db.Settlements.AsNoTracking().Where(x => x.GroupId == groupId).ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Settlement>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _db.Settlements.AsNoTracking()
            .Where(x => x.PayerUserId == userId || x.RecipientUserId == userId)
            .ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Settlement>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default)
    {
        var pk = Settlement.BuildPartitionKey(null, userAId, userBId);
        var rows = await _db.Settlements.AsNoTracking().Where(x => x.PartitionKey == pk).ToListAsync(ct);
        return rows.Select(r => r.ToDomain()).ToList();
    }

    public async Task<Settlement> CreateAsync(Settlement settlement, CancellationToken ct = default)
    {
        var row = settlement.ToRow(PostgresMappers.NewETag());
        _db.Settlements.Add(row);
        await _db.SaveChangesAsync(ct);
        _db.Entry(row).State = EntityState.Detached;
        return row.ToDomain();
    }

    public async Task<Settlement> UpdateAsync(Settlement settlement, CancellationToken ct = default)
    {
        var row = settlement.ToRow(PostgresMappers.NewETag());
        _db.Settlements.Attach(row);
        var entry = _db.Entry(row);
        entry.State = EntityState.Modified;
        if (!string.IsNullOrWhiteSpace(settlement.ETag))
        {
            entry.Property(x => x.ETag).OriginalValue = settlement.ETag;
        }

        try
        {
            await _db.SaveChangesAsync(ct);
            entry.State = EntityState.Detached;
            return row.ToDomain();
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            throw new ConflictDomainException("Concurrent modification conflict (ETag mismatch).", "etag_mismatch");
        }
    }
}

public sealed class PostgresIdempotencyRepository : IIdempotencyRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresIdempotencyRepository(SplitGuruDbContext db) => _db = db;

    public async Task<IdempotencyRecord?> GetAsync(string userId, string operation, string idempotencyKey, CancellationToken ct = default)
    {
        var id = $"{operation}:{idempotencyKey}";
        var d = await _db.IdempotencyRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId && x.Id == id, ct);
        return d is null ? null : new IdempotencyRecord
        {
            Id = d.Id,
            UserId = d.UserId,
            Operation = d.Operation,
            RequestHash = d.RequestHash,
            ResourceId = d.ResourceId,
            ResponseJson = d.ResponseJson,
            CreatedAt = d.CreatedAt
        };
    }

    public async Task SaveAsync(IdempotencyRecord record, CancellationToken ct = default)
    {
        var existing = await _db.IdempotencyRecords
            .FirstOrDefaultAsync(x => x.UserId == record.UserId && x.Id == record.Id, ct);
        if (existing is null)
        {
            _db.IdempotencyRecords.Add(new IdempotencyRow
            {
                Id = record.Id,
                UserId = record.UserId,
                Operation = record.Operation,
                RequestHash = record.RequestHash,
                ResourceId = record.ResourceId,
                ResponseJson = record.ResponseJson,
                CreatedAt = record.CreatedAt.ToUniversalTime()
            });
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();
        }
    }
}

public sealed class PostgresAuditRepository : IAuditRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresAuditRepository(SplitGuruDbContext db) => _db = db;

    public async Task AppendAsync(AuditEvent auditEvent, CancellationToken ct = default)
    {
        var row = new AuditEventRow
        {
            Id = auditEvent.Id,
            AggregateId = auditEvent.AggregateId,
            AggregateType = auditEvent.AggregateType,
            Action = auditEvent.Action,
            ActorUserId = auditEvent.ActorUserId,
            Summary = auditEvent.Summary,
            MetadataJson = auditEvent.MetadataJson,
            CreatedAt = auditEvent.CreatedAt.ToUniversalTime()
        };
        _db.AuditEvents.Add(row);
        await _db.SaveChangesAsync(ct);
        _db.Entry(row).State = EntityState.Detached;
    }

    public async Task<IReadOnlyList<AuditEvent>> GetByAggregateIdAsync(string aggregateId, CancellationToken ct = default)
    {
        var rows = await _db.AuditEvents.AsNoTracking()
            .Where(x => x.AggregateId == aggregateId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

        return rows.Select(d => new AuditEvent
        {
            Id = d.Id,
            AggregateId = d.AggregateId,
            AggregateType = d.AggregateType,
            Action = d.Action,
            ActorUserId = d.ActorUserId,
            Summary = d.Summary,
            MetadataJson = d.MetadataJson,
            CreatedAt = d.CreatedAt
        }).ToList();
    }

    public async Task<PagedResult<AuditEvent>> QueryRecentAsync(string? aggregateType = null, int pageSize = 50, string? continuationToken = null, CancellationToken ct = default)
    {
        var q = _db.AuditEvents.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(aggregateType))
        {
            q = q.Where(x => x.AggregateType == aggregateType);
        }

        var total = await q.CountAsync(ct);
        var offset = int.TryParse(continuationToken, out var parsed) && parsed >= 0 ? parsed : 0;
        var rows = await q.OrderByDescending(x => x.CreatedAt).Skip(offset).Take(pageSize).ToListAsync(ct);
        var next = offset + rows.Count;
        var hasMore = next < total;

        var items = rows.Select(d => new AuditEvent
        {
            Id = d.Id,
            AggregateId = d.AggregateId,
            AggregateType = d.AggregateType,
            Action = d.Action,
            ActorUserId = d.ActorUserId,
            Summary = d.Summary,
            MetadataJson = d.MetadataJson,
            CreatedAt = d.CreatedAt
        }).ToList();

        return new PagedResult<AuditEvent>(items, hasMore ? next.ToString(CultureInfo.InvariantCulture) : null, hasMore, total);
    }
}

public sealed class PostgresUserBalanceViewRepository : IUserBalanceViewRepository
{
    private readonly SplitGuruDbContext _db;

    public PostgresUserBalanceViewRepository(SplitGuruDbContext db) => _db = db;

    public async Task<UserBalanceView?> GetByUserIdAsync(string userId, CancellationToken ct = default)
    {
        var row = await _db.UserBalanceViews.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId, ct);
        return row is null ? null : new UserBalanceView
        {
            Id = row.UserId,
            UserId = row.UserId,
            SummariesByCurrency = PostgresMappers.DeserializeSummaries(row.SummariesJson),
            RebuiltAt = row.RebuiltAt,
            ETag = row.ETag
        };
    }

    public async Task UpsertAsync(UserBalanceView view, CancellationToken ct = default)
    {
        var existing = await _db.UserBalanceViews.FirstOrDefaultAsync(x => x.UserId == view.UserId, ct);
        var json = PostgresMappers.SerializeSummaries(view.SummariesByCurrency);
        var newTag = PostgresMappers.NewETag();

        if (existing is null)
        {
            _db.UserBalanceViews.Add(new UserBalanceViewRow
            {
                UserId = view.UserId,
                SummariesJson = json,
                RebuiltAt = view.RebuiltAt.ToUniversalTime(),
                ETag = newTag
            });
        }
        else
        {
            existing.SummariesJson = json;
            existing.RebuiltAt = view.RebuiltAt.ToUniversalTime();
            existing.ETag = newTag;
        }

        await _db.SaveChangesAsync(ct);
        _db.ChangeTracker.Clear();
    }
}
