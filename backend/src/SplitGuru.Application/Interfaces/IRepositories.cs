using SplitGuru.Application.Common;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, User>> GetByIdsAsync(IEnumerable<string> userIds, CancellationToken ct = default);
    Task<User?> GetByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct = default);
    Task<IReadOnlyList<User>> SearchAsync(string query, int limit = 20, CancellationToken ct = default);
    Task<PagedResult<User>> ListAsync(string? query, int pageSize = 25, string? continuationToken = null, CancellationToken ct = default);
    Task<User> CreateAsync(User user, CancellationToken ct = default);
    Task<User> UpdateAsync(User user, CancellationToken ct = default);

    Task SaveRefreshTokenAsync(RefreshToken token, CancellationToken ct = default);
    Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken ct = default);
    Task UpdateRefreshTokenAsync(RefreshToken token, CancellationToken ct = default);

    Task SavePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default);
    Task<PasswordResetToken?> GetPasswordResetTokenByHashAsync(string tokenHash, CancellationToken ct = default);
    Task UpdatePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default);

    Task SaveEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default);
    Task<EmailVerificationToken?> GetEmailVerificationTokenByHashAsync(string tokenHash, CancellationToken ct = default);
    Task UpdateEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken ct = default);
}

public interface IFriendshipRepository
{
    Task<IReadOnlyList<Friendship>> GetForUserAsync(string userId, CancellationToken ct = default);
    Task<Friendship?> GetByUserAndFriendAsync(string userId, string friendUserId, CancellationToken ct = default);
    Task<Friendship?> GetByRequestGroupIdForUserAsync(string userId, string requestGroupId, CancellationToken ct = default);
    Task UpsertPairAsync(Friendship userPerspective, Friendship friendPerspective, CancellationToken ct = default);
}

public interface IGroupRepository
{
    Task<Group?> GetByIdAsync(string groupId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string, Group>> GetByIdsAsync(IEnumerable<string> groupIds, CancellationToken ct = default);
    Task CreateGroupWithOwnerAsync(Group group, GroupMember ownerMember, CancellationToken ct = default);
    Task<Group> UpdateAsync(Group group, CancellationToken ct = default);
    Task DeleteAsync(string groupId, CancellationToken ct = default);

    Task<IReadOnlyList<GroupMember>> GetGroupMembersAsync(string groupId, CancellationToken ct = default);
    Task<GroupMember?> GetMemberAsync(string groupId, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<GroupMember>> GetMembershipsForUserAsync(string userId, CancellationToken ct = default);
    Task<GroupMember> UpsertMemberAsync(GroupMember member, CancellationToken ct = default);
}

public interface IExpenseRepository
{
    Task<Expense?> GetByIdAsync(string expenseId, CancellationToken ct = default);
    Task<IReadOnlyList<Expense>> GetByGroupIdAsync(string groupId, CancellationToken ct = default);
    Task<IReadOnlyList<Expense>> GetForUserAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Expense>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default);
    Task<Expense> CreateAsync(Expense expense, CancellationToken ct = default);
    Task<Expense> UpdateAsync(Expense expense, CancellationToken ct = default);
}

public interface ISettlementRepository
{
    Task<Settlement?> GetByIdAsync(string settlementId, CancellationToken ct = default);
    Task<IReadOnlyList<Settlement>> GetByGroupIdAsync(string groupId, CancellationToken ct = default);
    Task<IReadOnlyList<Settlement>> GetForUserAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Settlement>> GetDirectBetweenUsersAsync(string userAId, string userBId, CancellationToken ct = default);
    Task<Settlement> CreateAsync(Settlement settlement, CancellationToken ct = default);
    Task<Settlement> UpdateAsync(Settlement settlement, CancellationToken ct = default);
}

public interface IIdempotencyRepository
{
    Task<IdempotencyRecord?> GetAsync(string userId, string operation, string idempotencyKey, CancellationToken ct = default);
    Task SaveAsync(IdempotencyRecord record, CancellationToken ct = default);
}

public interface IAuditRepository
{
    Task AppendAsync(AuditEvent auditEvent, CancellationToken ct = default);
    Task<IReadOnlyList<AuditEvent>> GetByAggregateIdAsync(string aggregateId, CancellationToken ct = default);
    Task<PagedResult<AuditEvent>> QueryRecentAsync(string? aggregateType = null, int pageSize = 50, string? continuationToken = null, CancellationToken ct = default);
}

public interface IUserBalanceViewRepository
{
    Task<UserBalanceView?> GetByUserIdAsync(string userId, CancellationToken ct = default);
    Task UpsertAsync(UserBalanceView view, CancellationToken ct = default);
}

public interface IPasswordHasherService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string passwordHash, string providedPassword);
}

public interface ITokenService
{
    (string Token, DateTimeOffset ExpiresAt) GenerateAccessToken(User user);
    string GenerateOpaqueToken();
    string HashToken(string rawToken);
}
