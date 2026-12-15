using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SplitGuru.Application.Common;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Common;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;
using SplitGuru.Domain.Services;

namespace SplitGuru.Application.Services;

public sealed class ExpenseService
{
    private readonly IExpenseRepository _expenses;
    private readonly IGroupRepository _groups;
    private readonly IFriendshipRepository _friendships;
    private readonly IUserRepository _users;
    private readonly IIdempotencyRepository _idempotency;
    private readonly IAuditRepository _audit;
    private readonly SplitCalculator _splitCalculator;
    private readonly BalanceProjectionService _projections;

    public ExpenseService(
        IExpenseRepository expenses,
        IGroupRepository groups,
        IFriendshipRepository friendships,
        IUserRepository users,
        IIdempotencyRepository idempotency,
        IAuditRepository audit,
        SplitCalculator splitCalculator,
        BalanceProjectionService projections)
    {
        _expenses = expenses;
        _groups = groups;
        _friendships = friendships;
        _users = users;
        _idempotency = idempotency;
        _audit = audit;
        _splitCalculator = splitCalculator;
        _projections = projections;
    }

    public SplitPreviewDto PreviewSplit(SplitPreviewRequest request)
    {
        var splits = request.Splits
            .Select(s => new SplitParticipantInput(s.UserId, s.ExactAmountMinor, s.Percentage, s.Ratio))
            .ToList();
        var dummyPayers = new List<ExpensePayerInput> { new(splits[0].UserId, request.TotalAmountMinor) };
        var calculated = _splitCalculator.Calculate(request.TotalAmountMinor, dummyPayers, request.SplitMethod, splits);

        return new SplitPreviewDto(
            request.TotalAmountMinor,
            request.SplitMethod,
            calculated.Splits.Select(s => new ExpenseSplitDto(s.UserId, string.Empty, s.ShareMinor, s.Percentage, s.Ratio)).ToList());
    }

    public async Task<ExpenseDto> CreateExpenseAsync(
        string actorUserId,
        CreateExpenseRequest request,
        CancellationToken ct = default)
    {
        string? requestHash = null;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            requestHash = ComputeRequestHash(new
            {
                request.GroupId,
                request.Description,
                request.TotalAmountMinor,
                request.Currency,
                request.ExpenseDate,
                request.Category,
                request.Notes,
                request.SplitMethod,
                request.Payers,
                request.Splits
            });

            var existingIdem = await _idempotency.GetAsync(actorUserId, "CreateExpense", request.IdempotencyKey, ct);
            if (existingIdem is not null)
            {
                if (!string.Equals(existingIdem.RequestHash, requestHash, StringComparison.Ordinal))
                {
                    throw new ConflictDomainException(
                        "Idempotency key was already used for a different expense request.",
                        "idempotency_conflict");
                }

                var cached = JsonSerializer.Deserialize<ExpenseDto>(existingIdem.ResponseJson);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        var currency = CurrencyRegistry.Normalize(request.Currency);
        var expenseDate = ValidateDate(request.ExpenseDate);

        var payerInputs = request.Payers
            .Select(p => new ExpensePayerInput(p.UserId, p.AmountMinor))
            .ToList();
        var splitInputs = request.Splits
            .Select(s => new SplitParticipantInput(s.UserId, s.ExactAmountMinor, s.Percentage, s.Ratio))
            .ToList();

        var calculated = _splitCalculator.Calculate(
            request.TotalAmountMinor,
            payerInputs,
            request.SplitMethod,
            splitInputs);

        var involvedIds = calculated.Payers.Select(p => p.UserId)
            .Concat(calculated.Splits.Select(s => s.UserId))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        await AuthorizeExpenseParticipantsAsync(actorUserId, request.GroupId, involvedIds, ct);

        var now = DateTimeOffset.UtcNow;
        var expense = new Expense
        {
            PartitionKey = Expense.BuildPartitionKey(request.GroupId, involvedIds),
            GroupId = string.IsNullOrWhiteSpace(request.GroupId) ? null : request.GroupId,
            Description = request.Description.Trim(),
            Currency = currency,
            TotalAmountMinor = request.TotalAmountMinor,
            ExpenseDate = expenseDate,
            Category = request.Category,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            AttachmentUrl = string.IsNullOrWhiteSpace(request.AttachmentUrl) ? null : request.AttachmentUrl.Trim(),
            AttachmentFileName = string.IsNullOrWhiteSpace(request.AttachmentFileName) ? null : request.AttachmentFileName.Trim(),
            CreatedByUserId = actorUserId,
            Payers = calculated.Payers,
            Splits = calculated.Splits,
            SplitMethod = request.SplitMethod,
            Status = ExpenseStatus.Active,
            ParticipantUserIds = involvedIds,
            IdempotencyKey = request.IdempotencyKey,
            CreatedAt = now,
            UpdatedAt = now
        };

        var created = await _expenses.CreateAsync(expense, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = created.Id,
            AggregateType = "Expense",
            Action = "ExpenseCreated",
            ActorUserId = actorUserId,
            Summary = $"Created expense '{created.Description}' for {created.Currency} {created.TotalAmountMinor} (minor units).",
            MetadataJson = JsonSerializer.Serialize(new
            {
                created.TotalAmountMinor,
                created.Currency,
                created.SplitMethod,
                created.Payers,
                created.Splits
            })
        }, ct);

        await _projections.RebuildForUsersAsync(involvedIds, ct);

        var dto = await MapExpenseAsync(actorUserId, created, ct);

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey) && requestHash is not null)
        {
            await _idempotency.SaveAsync(new IdempotencyRecord
            {
                Id = $"CreateExpense:{request.IdempotencyKey}",
                UserId = actorUserId,
                Operation = "CreateExpense",
                RequestHash = requestHash,
                ResourceId = created.Id,
                ResponseJson = JsonSerializer.Serialize(dto)
            }, ct);
        }

        return dto;
    }

    public async Task<ExpenseDto> UpdateExpenseAsync(
        string actorUserId,
        string expenseId,
        UpdateExpenseRequest request,
        CancellationToken ct = default)
    {
        var expense = await _expenses.GetByIdAsync(expenseId, ct)
            ?? throw new NotFoundDomainException("Expense was not found.", "expense_not_found");

        if (expense.Status == ExpenseStatus.Reversed)
        {
            throw new ConflictDomainException("Reversed expenses cannot be edited.", "expense_reversed");
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedETag) &&
            !string.Equals(expense.ETag, request.ExpectedETag, StringComparison.Ordinal))
        {
            throw new ConflictDomainException(
                "This expense was modified by someone else. Please refresh and try again.",
                "etag_mismatch");
        }

        await EnsureCanModifyExpenseAsync(actorUserId, expense, isDeleteOrReverse: false, ct);

        var currency = CurrencyRegistry.Normalize(request.Currency);
        var expenseDate = ValidateDate(request.ExpenseDate);

        var payerInputs = request.Payers.Select(p => new ExpensePayerInput(p.UserId, p.AmountMinor)).ToList();
        var splitInputs = request.Splits.Select(s => new SplitParticipantInput(s.UserId, s.ExactAmountMinor, s.Percentage, s.Ratio)).ToList();
        var calculated = _splitCalculator.Calculate(request.TotalAmountMinor, payerInputs, request.SplitMethod, splitInputs);

        var newInvolved = calculated.Payers.Select(p => p.UserId)
            .Concat(calculated.Splits.Select(s => s.UserId))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        await AuthorizeExpenseParticipantsAsync(actorUserId, expense.GroupId, newInvolved, ct);

        var affectedUsers = expense.ParticipantUserIds.Concat(newInvolved).Distinct(StringComparer.Ordinal).ToList();
        var previousSnapshot = new
        {
            expense.Description,
            expense.TotalAmountMinor,
            expense.Currency,
            expense.SplitMethod,
            expense.Payers,
            expense.Splits
        };

        expense.Description = request.Description.Trim();
        expense.Currency = currency;
        expense.TotalAmountMinor = request.TotalAmountMinor;
        expense.ExpenseDate = expenseDate;
        expense.Category = request.Category;
        expense.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        expense.AttachmentUrl = string.IsNullOrWhiteSpace(request.AttachmentUrl) ? null : request.AttachmentUrl.Trim();
        expense.AttachmentFileName = string.IsNullOrWhiteSpace(request.AttachmentFileName) ? null : request.AttachmentFileName.Trim();
        expense.Payers = calculated.Payers;
        expense.Splits = calculated.Splits;
        expense.SplitMethod = request.SplitMethod;
        expense.ParticipantUserIds = newInvolved;
        expense.UpdatedByUserId = actorUserId;
        expense.UpdatedAt = DateTimeOffset.UtcNow;

        var updated = await _expenses.UpdateAsync(expense, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = updated.Id,
            AggregateType = "Expense",
            Action = "ExpenseUpdated",
            ActorUserId = actorUserId,
            Summary = $"Updated expense '{updated.Description}' ({updated.Currency} {updated.TotalAmountMinor}).",
            MetadataJson = JsonSerializer.Serialize(new
            {
                Previous = previousSnapshot,
                Updated = new
                {
                    updated.Description,
                    updated.TotalAmountMinor,
                    updated.Currency,
                    updated.SplitMethod,
                    updated.Payers,
                    updated.Splits
                }
            })
        }, ct);

        await _projections.RebuildForUsersAsync(affectedUsers, ct);
        return await MapExpenseAsync(actorUserId, updated, ct);
    }

    public async Task<ExpenseDto> ReverseExpenseAsync(
        string actorUserId,
        string expenseId,
        ReverseExpenseRequest request,
        CancellationToken ct = default)
    {
        var expense = await _expenses.GetByIdAsync(expenseId, ct)
            ?? throw new NotFoundDomainException("Expense was not found.", "expense_not_found");

        if (expense.Status == ExpenseStatus.Reversed)
        {
            throw new ConflictDomainException("Expense has already been reversed.", "already_reversed");
        }

        await EnsureCanModifyExpenseAsync(actorUserId, expense, isDeleteOrReverse: true, ct);

        var now = DateTimeOffset.UtcNow;
        expense.Status = ExpenseStatus.Reversed;
        expense.ReversalReason = string.IsNullOrWhiteSpace(request.Reason) ? "Reversed by user" : request.Reason.Trim();
        expense.ReversedByUserId = actorUserId;
        expense.ReversedAt = now;
        expense.UpdatedByUserId = actorUserId;
        expense.UpdatedAt = now;

        var updated = await _expenses.UpdateAsync(expense, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = updated.Id,
            AggregateType = "Expense",
            Action = "ExpenseReversed",
            ActorUserId = actorUserId,
            Summary = $"Reversed expense '{updated.Description}': {updated.ReversalReason}"
        }, ct);

        await _projections.RebuildForUsersAsync(updated.ParticipantUserIds, ct);
        return await MapExpenseAsync(actorUserId, updated, ct);
    }

    public async Task<ExpenseDetailDto> GetExpenseDetailAsync(string actorUserId, string expenseId, CancellationToken ct = default)
    {
        var expense = await _expenses.GetByIdAsync(expenseId, ct)
            ?? throw new NotFoundDomainException("Expense was not found.", "expense_not_found");

        await EnsureCanViewExpenseAsync(actorUserId, expense, ct);

        var dto = await MapExpenseAsync(actorUserId, expense, ct);
        var events = await _audit.GetByAggregateIdAsync(expenseId, ct);
        var actorUsers = await _users.GetByIdsAsync(events.Select(e => e.ActorUserId).Distinct(), ct);

        var auditDtos = events
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new AuditEventDto(
                e.Id,
                e.AggregateId,
                e.AggregateType,
                e.Action,
                e.ActorUserId,
                actorUsers.TryGetValue(e.ActorUserId, out var u) ? u.DisplayName : "Unknown",
                e.Summary,
                e.MetadataJson,
                e.CreatedAt))
            .ToList();

        return new ExpenseDetailDto(dto, auditDtos);
    }

    public async Task<PagedResult<ExpenseDto>> ListExpensesAsync(
        string actorUserId,
        ExpenseFilterQuery filter,
        CancellationToken ct = default)
    {
        IReadOnlyList<Expense> source;
        if (!string.IsNullOrWhiteSpace(filter.GroupId))
        {
            await EnsureActiveGroupMemberAsync(actorUserId, filter.GroupId, ct);
            source = await _expenses.GetByGroupIdAsync(filter.GroupId, ct);
        }
        else
        {
            source = await GetAllAccessibleExpensesAsync(actorUserId, ct);
        }

        var filtered = source.AsEnumerable();

        if (!filter.IncludeReversed)
        {
            filtered = filtered.Where(e => e.Status == ExpenseStatus.Active);
        }

        if (!string.IsNullOrWhiteSpace(filter.FriendUserId))
        {
            filtered = filtered.Where(e =>
                e.ParticipantUserIds.Contains(actorUserId) &&
                e.ParticipantUserIds.Contains(filter.FriendUserId));
        }

        if (!string.IsNullOrWhiteSpace(filter.PayerUserId))
        {
            filtered = filtered.Where(e => e.Payers.Any(p => p.UserId == filter.PayerUserId));
        }

        if (!string.IsNullOrWhiteSpace(filter.ParticipantUserId))
        {
            filtered = filtered.Where(e => e.Splits.Any(s => s.UserId == filter.ParticipantUserId));
        }

        if (filter.Category.HasValue)
        {
            filtered = filtered.Where(e => e.Category == filter.Category.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.FromDate))
        {
            filtered = filtered.Where(e => string.CompareOrdinal(e.ExpenseDate, filter.FromDate) >= 0);
        }

        if (!string.IsNullOrWhiteSpace(filter.ToDate))
        {
            filtered = filtered.Where(e => string.CompareOrdinal(e.ExpenseDate, filter.ToDate) <= 0);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            filtered = filtered.Where(e =>
                e.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (e.Notes?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var ordered = filtered
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.CreatedAt)
            .ToList();

        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = 0;
        if (!string.IsNullOrWhiteSpace(filter.ContinuationToken) &&
            int.TryParse(filter.ContinuationToken, out var parsed) &&
            parsed >= 0)
        {
            offset = parsed;
        }

        var page = ordered.Skip(offset).Take(pageSize).ToList();
        var nextOffset = offset + page.Count;
        var hasMore = nextOffset < ordered.Count;
        var mapped = await MapExpensesAsync(actorUserId, page, ct);

        return new PagedResult<ExpenseDto>(
            mapped,
            hasMore ? nextOffset.ToString(CultureInfo.InvariantCulture) : null,
            hasMore,
            ordered.Count);
    }

    public async Task<IReadOnlyList<Expense>> GetAllAccessibleExpensesAsync(string actorUserId, CancellationToken ct = default)
    {
        var userExpenses = await _expenses.GetForUserAsync(actorUserId, ct);
        var memberships = await _groups.GetMembershipsForUserAsync(actorUserId, ct);
        var activeGroupIds = memberships
            .Where(m => m.Status == GroupMemberStatus.Active)
            .Select(m => m.GroupId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var allById = new Dictionary<string, Expense>(StringComparer.Ordinal);
        foreach (var exp in userExpenses)
        {
            allById[exp.Id] = exp;
        }

        foreach (var groupId in activeGroupIds)
        {
            var groupExps = await _expenses.GetByGroupIdAsync(groupId, ct);
            foreach (var exp in groupExps)
            {
                allById[exp.Id] = exp;
            }
        }

        return allById.Values.ToList();
    }

    private async Task AuthorizeExpenseParticipantsAsync(
        string actorUserId,
        string? groupId,
        IReadOnlyList<string> involvedIds,
        CancellationToken ct)
    {
        var usersMap = await _users.GetByIdsAsync(involvedIds, ct);
        foreach (var id in involvedIds)
        {
            if (!usersMap.TryGetValue(id, out var u) || !u.IsActive)
            {
                throw new NotFoundDomainException($"User '{id}' was not found or is inactive.", "user_not_found");
            }
        }

        if (!string.IsNullOrWhiteSpace(groupId))
        {
            var group = await _groups.GetByIdAsync(groupId, ct)
                ?? throw new NotFoundDomainException("Group was not found.", "group_not_found");
            if (group.IsArchived)
            {
                throw new ValidationDomainException("Cannot add or edit expenses in an archived group.", "group_archived");
            }

            var members = await _groups.GetGroupMembersAsync(groupId, ct);
            var activeMemberIds = members
                .Where(m => m.Status == GroupMemberStatus.Active)
                .Select(m => m.UserId)
                .ToHashSet(StringComparer.Ordinal);

            if (!activeMemberIds.Contains(actorUserId))
            {
                throw new ForbiddenDomainException("You must be an active member of the group to manage group expenses.", "group_access_denied");
            }

            foreach (var id in involvedIds)
            {
                if (!activeMemberIds.Contains(id))
                {
                    throw new ValidationDomainException(
                        $"User '{usersMap[id].DisplayName}' is not an active member of this group.",
                        "non_member_participant");
                }
            }
        }
        else
        {
            // Direct expense (FRIEND-007): actor must be involved, and other participants must be accepted friends
            if (!involvedIds.Contains(actorUserId))
            {
                throw new ForbiddenDomainException("You must be a payer or participant in a direct expense.", "direct_expense_forbidden");
            }

            var friendships = await _friendships.GetForUserAsync(actorUserId, ct);
            var acceptedFriendIds = friendships
                .Where(f => f.Status == FriendshipStatus.Accepted)
                .Select(f => f.FriendUserId)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var otherId in involvedIds.Where(id => id != actorUserId))
            {
                if (!acceptedFriendIds.Contains(otherId))
                {
                    throw new ForbiddenDomainException(
                        $"Direct expenses require an accepted friendship with '{usersMap[otherId].DisplayName}'.",
                        "not_friends");
                }
            }
        }
    }

    private async Task EnsureCanViewExpenseAsync(string actorUserId, Expense expense, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(expense.GroupId))
        {
            await EnsureActiveGroupMemberAsync(actorUserId, expense.GroupId, ct);
            return;
        }

        if (!expense.ParticipantUserIds.Contains(actorUserId) && expense.CreatedByUserId != actorUserId)
        {
            throw new ForbiddenDomainException("You do not have access to this expense.", "expense_access_denied");
        }
    }

    private async Task EnsureCanModifyExpenseAsync(
        string actorUserId,
        Expense expense,
        bool isDeleteOrReverse,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(expense.GroupId))
        {
            if (expense.CreatedByUserId != actorUserId && !expense.ParticipantUserIds.Contains(actorUserId))
            {
                throw new ForbiddenDomainException("You do not have permission to modify this expense.", "expense_modify_forbidden");
            }
            return;
        }

        var (group, membership) = await EnsureActiveGroupMemberAsync(actorUserId, expense.GroupId, ct);
        if (group.IsArchived)
        {
            throw new ValidationDomainException("Expenses in an archived group cannot be modified.", "group_archived");
        }

        if (expense.CreatedByUserId == actorUserId || membership.Role == GroupMemberRole.Owner)
        {
            return;
        }

        if (membership.Role == GroupMemberRole.Admin)
        {
            var allowed = isDeleteOrReverse
                ? group.Permissions.AdminCanDeleteAnyExpense
                : group.Permissions.AdminCanEditAnyExpense;
            if (allowed)
            {
                return;
            }
        }

        throw new ForbiddenDomainException(
            "You do not have permission to modify another member's expense.",
            "expense_modify_forbidden");
    }

    private async Task<(Group Group, GroupMember Membership)> EnsureActiveGroupMemberAsync(
        string actorUserId,
        string groupId,
        CancellationToken ct)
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

    public async Task<IReadOnlyList<ExpenseDto>> MapExpensesAsync(
        string actorUserId,
        IReadOnlyList<Expense> expenses,
        CancellationToken ct = default)
    {
        if (expenses.Count == 0) return [];

        var userIds = expenses
            .SelectMany(e => e.ParticipantUserIds.Append(e.CreatedByUserId))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var usersMap = await _users.GetByIdsAsync(userIds, ct);

        var groupIds = expenses
            .Where(e => !string.IsNullOrWhiteSpace(e.GroupId))
            .Select(e => e.GroupId!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var groupsMap = groupIds.Count > 0
            ? await _groups.GetByIdsAsync(groupIds, ct)
            : new Dictionary<string, Group>();

        return expenses.Select(e => BuildExpenseDto(actorUserId, e, usersMap, groupsMap)).ToList();
    }

    private async Task<ExpenseDto> MapExpenseAsync(string actorUserId, Expense expense, CancellationToken ct)
    {
        var list = await MapExpensesAsync(actorUserId, [expense], ct);
        return list[0];
    }

    private static ExpenseDto BuildExpenseDto(
        string actorUserId,
        Expense expense,
        IReadOnlyDictionary<string, User> usersMap,
        IReadOnlyDictionary<string, Group> groupsMap)
    {
        var paid = expense.Payers.Where(p => p.UserId == actorUserId).Sum(p => p.AmountMinor);
        var share = expense.Splits.Where(s => s.UserId == actorUserId).Sum(s => s.ShareMinor);

        string NameOf(string uid) => usersMap.TryGetValue(uid, out var u) ? u.DisplayName : "Unknown";

        var groupName = !string.IsNullOrWhiteSpace(expense.GroupId) && groupsMap.TryGetValue(expense.GroupId, out var g)
            ? g.Name
            : null;

        return new ExpenseDto(
            expense.Id,
            expense.GroupId,
            groupName,
            expense.Description,
            expense.Currency,
            expense.TotalAmountMinor,
            expense.ExpenseDate,
            expense.Category,
            expense.Notes,
            expense.AttachmentUrl,
            expense.AttachmentFileName,
            expense.CreatedByUserId,
            NameOf(expense.CreatedByUserId),
            expense.SplitMethod,
            expense.Status,
            expense.Payers.Select(p => new ExpensePayerDto(p.UserId, NameOf(p.UserId), p.AmountMinor)).ToList(),
            expense.Splits.Select(s => new ExpenseSplitDto(s.UserId, NameOf(s.UserId), s.ShareMinor, s.Percentage, s.Ratio)).ToList(),
            paid - share,
            expense.CreatedAt,
            expense.UpdatedAt,
            expense.ETag);
    }

    private static string ValidateDate(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (!DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            throw new ValidationDomainException("Date must be in YYYY-MM-DD format.", "invalid_date");
        }

        return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string ComputeRequestHash(object payload)
    {
        var json = JsonSerializer.Serialize(payload);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }
}
