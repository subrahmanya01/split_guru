using System.Net;
using Microsoft.Azure.Cosmos;
using SplitGuru.Application.Common;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Exceptions;
using User = SplitGuru.Domain.Entities.User;

namespace SplitGuru.Infrastructure.Cosmos;

public sealed class CosmosDbInitializer
{
    private readonly CosmosClient _client;
    private readonly string _databaseName;

    public CosmosDbInitializer(CosmosClient client, string databaseName)
    {
        _client = client;
        _databaseName = databaseName;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var dbResponse = await _client.CreateDatabaseIfNotExistsAsync(_databaseName, cancellationToken: ct);
        var db = dbResponse.Database;

        var containers = new (string Name, string PartitionKeyPath)[]
        {
            (CosmosContainerNames.Users, "/id"),
            (CosmosContainerNames.AuthTokens, "/userId"),
            (CosmosContainerNames.Friendships, "/userId"),
            (CosmosContainerNames.Groups, "/id"),
            (CosmosContainerNames.GroupMembers, "/groupId"),
            (CosmosContainerNames.Expenses, "/partitionKey"),
            (CosmosContainerNames.Settlements, "/partitionKey"),
            (CosmosContainerNames.IdempotencyRecords, "/userId"),
            (CosmosContainerNames.UserBalanceViews, "/userId"),
            (CosmosContainerNames.AuditEvents, "/aggregateId")
        };

        foreach (var (name, pk) in containers)
        {
            await db.CreateContainerIfNotExistsAsync(new ContainerProperties(name, pk), cancellationToken: ct);
        }
    }
}

internal static class CosmosQueryHelpers
{
    public static async Task<List<T>> ReadAllAsync<T>(FeedIterator<T> iterator, CancellationToken ct)
    {
        var results = new List<T>();
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            results.AddRange(page);
        }
        return results;
    }

    public static ConflictDomainException MapPreconditionFailed(CosmosException ex)
    {
        if (ex.StatusCode == HttpStatusCode.PreconditionFailed)
        {
            return new ConflictDomainException(
                "Concurrent modification conflict (ETag mismatch). Please refresh and try again.",
                "etag_mismatch");
        }
        if (ex.StatusCode == HttpStatusCode.Conflict)
        {
            return new ConflictDomainException("Resource already exists.", "cosmos_conflict");
        }
        throw ex;
    }
}

public sealed class CosmosUserRepository : IUserRepository
{
    private readonly Container _users;
    private readonly Container _tokens;

    public CosmosUserRepository(CosmosClient client, string dbName)
    {
        _users = client.GetContainer(dbName, CosmosContainerNames.Users);
        _tokens = client.GetContainer(dbName, CosmosContainerNames.AuthTokens);
    }

    public async Task<User?> GetByIdAsync(string userId, CancellationToken ct = default)
    {
        try
        {
            var resp = await _users.ReadItemAsync<UserDocument>(userId, new PartitionKey(userId), cancellationToken: ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyDictionary<string, User>> GetByIdsAsync(IEnumerable<string> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct(StringComparer.Ordinal).ToList();
        var dict = new Dictionary<string, User>(StringComparer.Ordinal);
        if (ids.Count == 0) return dict;

        var tasks = ids.Select(id => GetByIdAsync(id, ct));
        var results = await Task.WhenAll(tasks);
        foreach (var u in results)
        {
            if (u is not null) dict[u.Id] = u;
        }
        return dict;
    }

    public async Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.NormalizedEmail = @email")
            .WithParameter("@email", normalizedEmail);
        using var it = _users.GetItemQueryIterator<UserDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.FirstOrDefault()?.ToDomain();
    }

    public async Task<IReadOnlyList<User>> SearchAsync(string query, int limit = 20, CancellationToken ct = default)
    {
        var q = new QueryDefinition(
            "SELECT TOP @limit * FROM c WHERE c.IsActive = true AND (CONTAINS(c.NormalizedEmail, @upper) OR CONTAINS(LOWER(c.DisplayName), @lower))")
            .WithParameter("@limit", limit)
            .WithParameter("@upper", query.ToUpperInvariant())
            .WithParameter("@lower", query.ToLowerInvariant());

        using var it = _users.GetItemQueryIterator<UserDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<PagedResult<User>> ListAsync(string? query, int pageSize = 25, string? continuationToken = null, CancellationToken ct = default)
    {
        var sql = string.IsNullOrWhiteSpace(query)
            ? "SELECT * FROM c ORDER BY c.CreatedAt DESC"
            : "SELECT * FROM c WHERE CONTAINS(c.NormalizedEmail, @upper) OR CONTAINS(LOWER(c.DisplayName), @lower) ORDER BY c.CreatedAt DESC";

        var q = new QueryDefinition(sql);
        if (!string.IsNullOrWhiteSpace(query))
        {
            q = q.WithParameter("@upper", query.ToUpperInvariant())
                 .WithParameter("@lower", query.ToLowerInvariant());
        }

        using var it = _users.GetItemQueryIterator<UserDocument>(
            q,
            continuationToken: continuationToken,
            requestOptions: new QueryRequestOptions { MaxItemCount = pageSize });

        if (!it.HasMoreResults)
        {
            return new PagedResult<User>([], null, false);
        }

        var page = await it.ReadNextAsync(ct);
        var items = page.Select(d => d.ToDomain()).ToList();
        return new PagedResult<User>(items, page.ContinuationToken, !string.IsNullOrEmpty(page.ContinuationToken));
    }

    public async Task<User> CreateAsync(User user, CancellationToken ct = default)
    {
        try
        {
            var resp = await _users.CreateItemAsync(user.ToDoc(), new PartitionKey(user.Id), cancellationToken: ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed)
        {
            throw CosmosQueryHelpers.MapPreconditionFailed(ex);
        }
    }

    public async Task<User> UpdateAsync(User user, CancellationToken ct = default)
    {
        try
        {
            var opts = string.IsNullOrWhiteSpace(user.ETag)
                ? null
                : new ItemRequestOptions { IfMatchEtag = user.ETag };
            var resp = await _users.ReplaceItemAsync(user.ToDoc(), user.Id, new PartitionKey(user.Id), opts, ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict)
        {
            throw CosmosQueryHelpers.MapPreconditionFailed(ex);
        }
    }

    public async Task SaveRefreshTokenAsync(RefreshToken token, CancellationToken ct = default)
    {
        await _tokens.CreateItemAsync(new AuthTokenDocument
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "Refresh",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt,
            IsRevokedOrUsed = token.IsRevoked,
            RevokedAt = token.RevokedAt,
            ReplacedByTokenId = token.ReplacedByTokenId,
            CreatedAt = token.CreatedAt
        }, new PartitionKey(token.UserId), cancellationToken: ct);
    }

    public async Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var doc = await FindTokenByHashAsync("Refresh", tokenHash, ct);
        return doc is null ? null : new RefreshToken
        {
            Id = doc.Id,
            UserId = doc.UserId,
            TokenHash = doc.TokenHash,
            ExpiresAt = doc.ExpiresAt,
            IsRevoked = doc.IsRevokedOrUsed,
            RevokedAt = doc.RevokedAt,
            ReplacedByTokenId = doc.ReplacedByTokenId,
            CreatedAt = doc.CreatedAt
        };
    }

    public async Task UpdateRefreshTokenAsync(RefreshToken token, CancellationToken ct = default)
    {
        await _tokens.UpsertItemAsync(new AuthTokenDocument
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "Refresh",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt,
            IsRevokedOrUsed = token.IsRevoked,
            RevokedAt = token.RevokedAt,
            ReplacedByTokenId = token.ReplacedByTokenId,
            CreatedAt = token.CreatedAt
        }, new PartitionKey(token.UserId), cancellationToken: ct);
    }

    public async Task SavePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default)
    {
        await _tokens.CreateItemAsync(new AuthTokenDocument
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "PasswordReset",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt,
            IsRevokedOrUsed = token.IsUsed,
            CreatedAt = token.CreatedAt
        }, new PartitionKey(token.UserId), cancellationToken: ct);
    }

    public async Task<PasswordResetToken?> GetPasswordResetTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var doc = await FindTokenByHashAsync("PasswordReset", tokenHash, ct);
        return doc is null ? null : new PasswordResetToken
        {
            Id = doc.Id,
            UserId = doc.UserId,
            TokenHash = doc.TokenHash,
            ExpiresAt = doc.ExpiresAt,
            IsUsed = doc.IsRevokedOrUsed,
            CreatedAt = doc.CreatedAt
        };
    }

    public async Task UpdatePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default)
    {
        await _tokens.UpsertItemAsync(new AuthTokenDocument
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "PasswordReset",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt,
            IsRevokedOrUsed = token.IsUsed,
            CreatedAt = token.CreatedAt
        }, new PartitionKey(token.UserId), cancellationToken: ct);
    }

    public async Task SaveEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default)
    {
        await _tokens.CreateItemAsync(new AuthTokenDocument
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "EmailVerify",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt,
            IsRevokedOrUsed = token.IsUsed,
            CreatedAt = token.CreatedAt
        }, new PartitionKey(token.UserId), cancellationToken: ct);
    }

    public async Task<EmailVerificationToken?> GetEmailVerificationTokenByHashAsync(string tokenHash, CancellationToken ct = default)
    {
        var doc = await FindTokenByHashAsync("EmailVerify", tokenHash, ct);
        return doc is null ? null : new EmailVerificationToken
        {
            Id = doc.Id,
            UserId = doc.UserId,
            TokenHash = doc.TokenHash,
            ExpiresAt = doc.ExpiresAt,
            IsUsed = doc.IsRevokedOrUsed,
            CreatedAt = doc.CreatedAt
        };
    }

    public async Task UpdateEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default)
    {
        await _tokens.UpsertItemAsync(new AuthTokenDocument
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenType = "EmailVerify",
            TokenHash = token.TokenHash,
            ExpiresAt = token.ExpiresAt,
            IsRevokedOrUsed = token.IsUsed,
            CreatedAt = token.CreatedAt
        }, new PartitionKey(token.UserId), cancellationToken: ct);
    }

    private async Task<AuthTokenDocument?> FindTokenByHashAsync(string tokenType, string tokenHash, CancellationToken ct)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.TokenType = @type AND c.TokenHash = @hash")
            .WithParameter("@type", tokenType)
            .WithParameter("@hash", tokenHash);
        using var it = _tokens.GetItemQueryIterator<AuthTokenDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.FirstOrDefault();
    }
}

public sealed class CosmosFriendshipRepository : IFriendshipRepository
{
    private readonly Container _container;

    public CosmosFriendshipRepository(CosmosClient client, string dbName)
    {
        _container = client.GetContainer(dbName, CosmosContainerNames.Friendships);
    }

    public async Task<IReadOnlyList<Friendship>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.userId = @uid").WithParameter("@uid", userId);
        using var it = _container.GetItemQueryIterator<FriendshipDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<Friendship?> GetByUserAndFriendAsync(string userId, string friendUserId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.userId = @uid AND c.FriendUserId = @fid")
            .WithParameter("@uid", userId)
            .WithParameter("@fid", friendUserId);
        using var it = _container.GetItemQueryIterator<FriendshipDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.FirstOrDefault()?.ToDomain();
    }

    public async Task<Friendship?> GetByRequestGroupIdForUserAsync(string userId, string requestGroupId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.userId = @uid AND c.RequestGroupId = @rid")
            .WithParameter("@uid", userId)
            .WithParameter("@rid", requestGroupId);
        using var it = _container.GetItemQueryIterator<FriendshipDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(userId) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.FirstOrDefault()?.ToDomain();
    }

    public async Task UpsertPairAsync(Friendship userPerspective, Friendship friendPerspective, CancellationToken ct = default)
    {
        await _container.UpsertItemAsync(userPerspective.ToDoc(), new PartitionKey(userPerspective.UserId), cancellationToken: ct);
        await _container.UpsertItemAsync(friendPerspective.ToDoc(), new PartitionKey(friendPerspective.UserId), cancellationToken: ct);
    }
}

public sealed class CosmosGroupRepository : IGroupRepository
{
    private readonly Container _groups;
    private readonly Container _members;

    public CosmosGroupRepository(CosmosClient client, string dbName)
    {
        _groups = client.GetContainer(dbName, CosmosContainerNames.Groups);
        _members = client.GetContainer(dbName, CosmosContainerNames.GroupMembers);
    }

    public async Task<Group?> GetByIdAsync(string groupId, CancellationToken ct = default)
    {
        try
        {
            var resp = await _groups.ReadItemAsync<GroupDocument>(groupId, new PartitionKey(groupId), cancellationToken: ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyDictionary<string, Group>> GetByIdsAsync(IEnumerable<string> groupIds, CancellationToken ct = default)
    {
        var ids = groupIds.Distinct(StringComparer.Ordinal).ToList();
        var dict = new Dictionary<string, Group>(StringComparer.Ordinal);
        if (ids.Count == 0) return dict;

        var results = await Task.WhenAll(ids.Select(id => GetByIdAsync(id, ct)));
        foreach (var g in results)
        {
            if (g is not null) dict[g.Id] = g;
        }
        return dict;
    }

    public async Task CreateGroupWithOwnerAsync(Group group, GroupMember ownerMember, CancellationToken ct = default)
    {
        await _groups.CreateItemAsync(group.ToDoc(), new PartitionKey(group.Id), cancellationToken: ct);
        await _members.CreateItemAsync(ownerMember.ToDoc(), new PartitionKey(ownerMember.GroupId), cancellationToken: ct);
    }

    public async Task<Group> UpdateAsync(Group group, CancellationToken ct = default)
    {
        try
        {
            var opts = string.IsNullOrWhiteSpace(group.ETag) ? null : new ItemRequestOptions { IfMatchEtag = group.ETag };
            var resp = await _groups.ReplaceItemAsync(group.ToDoc(), group.Id, new PartitionKey(group.Id), opts, ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict)
        {
            throw CosmosQueryHelpers.MapPreconditionFailed(ex);
        }
    }

    public async Task DeleteAsync(string groupId, CancellationToken ct = default)
    {
        try
        {
            await _groups.DeleteItemAsync<GroupDocument>(groupId, new PartitionKey(groupId), cancellationToken: ct);
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Ignore if already deleted
        }
    }

    public async Task<IReadOnlyList<GroupMember>> GetGroupMembersAsync(string groupId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.groupId = @gid").WithParameter("@gid", groupId);
        using var it = _members.GetItemQueryIterator<GroupMemberDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(groupId) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<GroupMember?> GetMemberAsync(string groupId, string userId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.groupId = @gid AND c.UserId = @uid")
            .WithParameter("@gid", groupId)
            .WithParameter("@uid", userId);
        using var it = _members.GetItemQueryIterator<GroupMemberDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(groupId) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.FirstOrDefault()?.ToDomain();
    }

    public async Task<IReadOnlyList<GroupMember>> GetMembershipsForUserAsync(string userId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.UserId = @uid").WithParameter("@uid", userId);
        using var it = _members.GetItemQueryIterator<GroupMemberDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<GroupMember> UpsertMemberAsync(GroupMember member, CancellationToken ct = default)
    {
        var resp = await _members.UpsertItemAsync(member.ToDoc(), new PartitionKey(member.GroupId), cancellationToken: ct);
        return resp.Resource.ToDomain();
    }
}

public sealed class CosmosExpenseRepository : IExpenseRepository
{
    private readonly Container _container;

    public CosmosExpenseRepository(CosmosClient client, string dbName)
    {
        _container = client.GetContainer(dbName, CosmosContainerNames.Expenses);
    }

    public async Task<Expense?> GetByIdAsync(string expenseId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.id = @id").WithParameter("@id", expenseId);
        using var it = _container.GetItemQueryIterator<ExpenseDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.FirstOrDefault()?.ToDomain();
    }

    public async Task<IReadOnlyList<Expense>> GetByGroupIdAsync(string groupId, CancellationToken ct = default)
    {
        var pk = $"group:{groupId}";
        var q = new QueryDefinition("SELECT * FROM c WHERE c.partitionKey = @pk").WithParameter("@pk", pk);
        using var it = _container.GetItemQueryIterator<ExpenseDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(pk) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Expense>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE ARRAY_CONTAINS(c.ParticipantUserIds, @uid)")
            .WithParameter("@uid", userId);
        using var it = _container.GetItemQueryIterator<ExpenseDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Expense>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default)
    {
        var pk = Expense.BuildPartitionKey(null, [userAId, userBId]);
        var q = new QueryDefinition("SELECT * FROM c WHERE c.partitionKey = @pk").WithParameter("@pk", pk);
        using var it = _container.GetItemQueryIterator<ExpenseDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(pk) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<Expense> CreateAsync(Expense expense, CancellationToken ct = default)
    {
        var resp = await _container.CreateItemAsync(expense.ToDoc(), new PartitionKey(expense.PartitionKey), cancellationToken: ct);
        return resp.Resource.ToDomain();
    }

    public async Task<Expense> UpdateAsync(Expense expense, CancellationToken ct = default)
    {
        try
        {
            var opts = string.IsNullOrWhiteSpace(expense.ETag) ? null : new ItemRequestOptions { IfMatchEtag = expense.ETag };
            var resp = await _container.ReplaceItemAsync(expense.ToDoc(), expense.Id, new PartitionKey(expense.PartitionKey), opts, ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict)
        {
            throw CosmosQueryHelpers.MapPreconditionFailed(ex);
        }
    }
}

public sealed class CosmosSettlementRepository : ISettlementRepository
{
    private readonly Container _container;

    public CosmosSettlementRepository(CosmosClient client, string dbName)
    {
        _container = client.GetContainer(dbName, CosmosContainerNames.Settlements);
    }

    public async Task<Settlement?> GetByIdAsync(string settlementId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.id = @id").WithParameter("@id", settlementId);
        using var it = _container.GetItemQueryIterator<SettlementDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.FirstOrDefault()?.ToDomain();
    }

    public async Task<IReadOnlyList<Settlement>> GetByGroupIdAsync(string groupId, CancellationToken ct = default)
    {
        var pk = $"group:{groupId}";
        var q = new QueryDefinition("SELECT * FROM c WHERE c.partitionKey = @pk").WithParameter("@pk", pk);
        using var it = _container.GetItemQueryIterator<SettlementDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(pk) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Settlement>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.PayerUserId = @uid OR c.RecipientUserId = @uid")
            .WithParameter("@uid", userId);
        using var it = _container.GetItemQueryIterator<SettlementDocument>(q);
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<Settlement>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default)
    {
        var pk = Settlement.BuildPartitionKey(null, userAId, userBId);
        var q = new QueryDefinition("SELECT * FROM c WHERE c.partitionKey = @pk").WithParameter("@pk", pk);
        using var it = _container.GetItemQueryIterator<SettlementDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(pk) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => d.ToDomain()).ToList();
    }

    public async Task<Settlement> CreateAsync(Settlement settlement, CancellationToken ct = default)
    {
        var resp = await _container.CreateItemAsync(settlement.ToDoc(), new PartitionKey(settlement.PartitionKey), cancellationToken: ct);
        return resp.Resource.ToDomain();
    }

    public async Task<Settlement> UpdateAsync(Settlement settlement, CancellationToken ct = default)
    {
        try
        {
            var opts = string.IsNullOrWhiteSpace(settlement.ETag) ? null : new ItemRequestOptions { IfMatchEtag = settlement.ETag };
            var resp = await _container.ReplaceItemAsync(settlement.ToDoc(), settlement.Id, new PartitionKey(settlement.PartitionKey), opts, ct);
            return resp.Resource.ToDomain();
        }
        catch (CosmosException ex) when (ex.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict)
        {
            throw CosmosQueryHelpers.MapPreconditionFailed(ex);
        }
    }
}

public sealed class CosmosIdempotencyRepository : IIdempotencyRepository
{
    private readonly Container _container;

    public CosmosIdempotencyRepository(CosmosClient client, string dbName)
    {
        _container = client.GetContainer(dbName, CosmosContainerNames.IdempotencyRecords);
    }

    public async Task<IdempotencyRecord?> GetAsync(string userId, string operation, string idempotencyKey, CancellationToken ct = default)
    {
        var id = $"{operation}:{idempotencyKey}";
        try
        {
            var resp = await _container.ReadItemAsync<IdempotencyDocument>(id, new PartitionKey(userId), cancellationToken: ct);
            var d = resp.Resource;
            return new IdempotencyRecord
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
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task SaveAsync(IdempotencyRecord record, CancellationToken ct = default)
    {
        await _container.UpsertItemAsync(new IdempotencyDocument
        {
            Id = record.Id,
            UserId = record.UserId,
            Operation = record.Operation,
            RequestHash = record.RequestHash,
            ResourceId = record.ResourceId,
            ResponseJson = record.ResponseJson,
            CreatedAt = record.CreatedAt
        }, new PartitionKey(record.UserId), cancellationToken: ct);
    }
}

public sealed class CosmosAuditRepository : IAuditRepository
{
    private readonly Container _container;

    public CosmosAuditRepository(CosmosClient client, string dbName)
    {
        _container = client.GetContainer(dbName, CosmosContainerNames.AuditEvents);
    }

    public async Task AppendAsync(AuditEvent auditEvent, CancellationToken ct = default)
    {
        await _container.CreateItemAsync(new AuditEventDocument
        {
            Id = auditEvent.Id,
            AggregateId = auditEvent.AggregateId,
            AggregateType = auditEvent.AggregateType,
            Action = auditEvent.Action,
            ActorUserId = auditEvent.ActorUserId,
            Summary = auditEvent.Summary,
            MetadataJson = auditEvent.MetadataJson,
            CreatedAt = auditEvent.CreatedAt
        }, new PartitionKey(auditEvent.AggregateId), cancellationToken: ct);
    }

    public async Task<IReadOnlyList<AuditEvent>> GetByAggregateIdAsync(string aggregateId, CancellationToken ct = default)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.aggregateId = @aid ORDER BY c.CreatedAt DESC")
            .WithParameter("@aid", aggregateId);
        using var it = _container.GetItemQueryIterator<AuditEventDocument>(q, requestOptions: new QueryRequestOptions { PartitionKey = new PartitionKey(aggregateId) });
        var list = await CosmosQueryHelpers.ReadAllAsync(it, ct);
        return list.Select(d => new AuditEvent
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
        var sql = string.IsNullOrWhiteSpace(aggregateType)
            ? "SELECT * FROM c ORDER BY c.CreatedAt DESC"
            : "SELECT * FROM c WHERE c.AggregateType = @type ORDER BY c.CreatedAt DESC";
        var q = new QueryDefinition(sql);
        if (!string.IsNullOrWhiteSpace(aggregateType))
        {
            q = q.WithParameter("@type", aggregateType);
        }

        using var it = _container.GetItemQueryIterator<AuditEventDocument>(
            q,
            continuationToken: continuationToken,
            requestOptions: new QueryRequestOptions { MaxItemCount = pageSize });

        if (!it.HasMoreResults)
        {
            return new PagedResult<AuditEvent>([], null, false);
        }

        var page = await it.ReadNextAsync(ct);
        var items = page.Select(d => new AuditEvent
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

        return new PagedResult<AuditEvent>(items, page.ContinuationToken, !string.IsNullOrEmpty(page.ContinuationToken));
    }
}

public sealed class CosmosUserBalanceViewRepository : IUserBalanceViewRepository
{
    private readonly Container _container;

    public CosmosUserBalanceViewRepository(CosmosClient client, string dbName)
    {
        _container = client.GetContainer(dbName, CosmosContainerNames.UserBalanceViews);
    }

    public async Task<UserBalanceView?> GetByUserIdAsync(string userId, CancellationToken ct = default)
    {
        try
        {
            var resp = await _container.ReadItemAsync<UserBalanceViewDocument>(userId, new PartitionKey(userId), cancellationToken: ct);
            var d = resp.Resource;
            return new UserBalanceView
            {
                Id = d.Id,
                UserId = d.UserId,
                SummariesByCurrency = d.SummariesByCurrency,
                RebuiltAt = d.RebuiltAt,
                ETag = d.ETag
            };
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task UpsertAsync(UserBalanceView view, CancellationToken ct = default)
    {
        await _container.UpsertItemAsync(new UserBalanceViewDocument
        {
            Id = view.Id,
            UserId = view.UserId,
            SummariesByCurrency = view.SummariesByCurrency,
            RebuiltAt = view.RebuiltAt,
            ETag = view.ETag
        }, new PartitionKey(view.UserId), cancellationToken: ct);
    }
}
