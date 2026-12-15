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

public sealed class SettlementService
{
    private readonly ISettlementRepository _settlements;
    private readonly IExpenseRepository _expenses;
    private readonly IGroupRepository _groups;
    private readonly IFriendshipRepository _friendships;
    private readonly IUserRepository _users;
    private readonly IIdempotencyRepository _idempotency;
    private readonly IAuditRepository _audit;
    private readonly BalanceEngine _balanceEngine;
    private readonly BalanceProjectionService _projections;

    public SettlementService(
        ISettlementRepository settlements,
        IExpenseRepository expenses,
        IGroupRepository groups,
        IFriendshipRepository friendships,
        IUserRepository users,
        IIdempotencyRepository idempotency,
        IAuditRepository audit,
        BalanceEngine balanceEngine,
        BalanceProjectionService projections)
    {
        _settlements = settlements;
        _expenses = expenses;
        _groups = groups;
        _friendships = friendships;
        _users = users;
        _idempotency = idempotency;
        _audit = audit;
        _balanceEngine = balanceEngine;
        _projections = projections;
    }

    public async Task<SettlementDto> CreateSettlementAsync(
        string actorUserId,
        CreateSettlementRequest request,
        CancellationToken ct = default)
    {
        string? requestHash = null;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            requestHash = ComputeRequestHash(new
            {
                request.GroupId,
                request.PayerUserId,
                request.RecipientUserId,
                request.AmountMinor,
                request.Currency,
                request.SettlementDate,
                request.PaymentMethod,
                request.Notes
            });

            var existingIdem = await _idempotency.GetAsync(actorUserId, "CreateSettlement", request.IdempotencyKey, ct);
            if (existingIdem is not null)
            {
                if (!string.Equals(existingIdem.RequestHash, requestHash, StringComparison.Ordinal))
                {
                    throw new ConflictDomainException(
                        "Idempotency key was already used for a different settlement request.",
                        "idempotency_conflict");
                }

                var cached = JsonSerializer.Deserialize<SettlementDto>(existingIdem.ResponseJson);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        if (request.PayerUserId == request.RecipientUserId)
        {
            throw new ValidationDomainException("Payer and recipient cannot be the same user.", "self_settlement");
        }

        if (request.AmountMinor <= 0)
        {
            throw new ValidationDomainException("Settlement amount must be greater than zero.", "invalid_amount");
        }

        var currency = CurrencyRegistry.Normalize(request.Currency);
        var settlementDate = ValidateDate(request.SettlementDate);

        var usersMap = await _users.GetByIdsAsync([request.PayerUserId, request.RecipientUserId], ct);
        if (!usersMap.ContainsKey(request.PayerUserId) || !usersMap.ContainsKey(request.RecipientUserId))
        {
            throw new NotFoundDomainException("Payer or recipient user was not found.", "user_not_found");
        }

        long maxAllowedMinor;
        if (!string.IsNullOrWhiteSpace(request.GroupId))
        {
            var group = await _groups.GetByIdAsync(request.GroupId, ct)
                ?? throw new NotFoundDomainException("Group was not found.", "group_not_found");
            if (group.IsArchived)
            {
                throw new ValidationDomainException("Cannot record settlements in an archived group.", "group_archived");
            }

            var actorMember = await _groups.GetMemberAsync(request.GroupId, actorUserId, ct);
            if (actorMember is null || actorMember.Status != GroupMemberStatus.Active)
            {
                throw new ForbiddenDomainException("You do not have access to this group.", "group_access_denied");
            }

            if (actorUserId != request.PayerUserId &&
                actorUserId != request.RecipientUserId &&
                actorMember.Role is not (GroupMemberRole.Owner or GroupMemberRole.Admin))
            {
                throw new ForbiddenDomainException("Only the payer, recipient, or group admin/owner can record this settlement.", "settlement_forbidden");
            }

            var groupExpenses = await _expenses.GetByGroupIdAsync(request.GroupId, ct);
            var groupSettlements = await _settlements.GetByGroupIdAsync(request.GroupId, ct);
            var reports = _balanceEngine.CalculateGroupBalances(request.GroupId, groupExpenses, groupSettlements);
            var curReport = reports.FirstOrDefault(r => string.Equals(r.Currency, currency, StringComparison.OrdinalIgnoreCase));

            maxAllowedMinor = ComputeAllowedGroupSettlementMinor(curReport, request.PayerUserId, request.RecipientUserId);
        }
        else
        {
            if (actorUserId != request.PayerUserId && actorUserId != request.RecipientUserId)
            {
                throw new ForbiddenDomainException("You can only record direct settlements involving yourself.", "settlement_forbidden");
            }

            var payerExpenses = await _expenses.GetForUserAsync(request.PayerUserId, ct);
            var payerSettlements = await _settlements.GetForUserAsync(request.PayerUserId, ct);
            var friendReports = _balanceEngine.CalculateFriendBalances(
                request.RecipientUserId,
                request.PayerUserId,
                payerExpenses,
                payerSettlements);

            var curReport = friendReports.FirstOrDefault(r => string.Equals(r.Currency, currency, StringComparison.OrdinalIgnoreCase));
            // curReport.NetBalanceMinor > 0 means recipient is owed by payer
            maxAllowedMinor = curReport is { NetBalanceMinor: > 0 } ? curReport.NetBalanceMinor : 0;
        }

        // SET-006: Prevent a settlement from reducing a balance below the allowed amount
        if (maxAllowedMinor <= 0 || request.AmountMinor > maxAllowedMinor)
        {
            throw new ValidationDomainException(
                $"Settlement amount ({request.AmountMinor}) exceeds the outstanding balance owed ({maxAllowedMinor}) in {currency}.",
                "over_settlement");
        }

        var now = DateTimeOffset.UtcNow;
        var settlement = new Settlement
        {
            PartitionKey = Settlement.BuildPartitionKey(request.GroupId, request.PayerUserId, request.RecipientUserId),
            GroupId = string.IsNullOrWhiteSpace(request.GroupId) ? null : request.GroupId,
            PayerUserId = request.PayerUserId,
            RecipientUserId = request.RecipientUserId,
            AmountMinor = request.AmountMinor,
            Currency = currency,
            SettlementDate = settlementDate,
            PaymentMethod = request.PaymentMethod,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            Status = SettlementStatus.Recorded,
            CreatedByUserId = actorUserId,
            IdempotencyKey = request.IdempotencyKey,
            CreatedAt = now,
            UpdatedAt = now
        };

        var created = await _settlements.CreateAsync(settlement, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = created.Id,
            AggregateType = "Settlement",
            Action = "SettlementRecorded",
            ActorUserId = actorUserId,
            Summary = $"Recorded {created.PaymentMethod} settlement of {created.Currency} {created.AmountMinor} from {usersMap[created.PayerUserId].DisplayName} to {usersMap[created.RecipientUserId].DisplayName}."
        }, ct);

        await _projections.RebuildForUsersAsync([created.PayerUserId, created.RecipientUserId], ct);

        var dto = await MapSettlementAsync(created, ct);

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey) && requestHash is not null)
        {
            await _idempotency.SaveAsync(new IdempotencyRecord
            {
                Id = $"CreateSettlement:{request.IdempotencyKey}",
                UserId = actorUserId,
                Operation = "CreateSettlement",
                RequestHash = requestHash,
                ResourceId = created.Id,
                ResponseJson = JsonSerializer.Serialize(dto)
            }, ct);
        }

        return dto;
    }

    public async Task<SettlementDto> ConfirmSettlementAsync(
        string actorUserId,
        string settlementId,
        CancellationToken ct = default)
    {
        var settlement = await _settlements.GetByIdAsync(settlementId, ct)
            ?? throw new NotFoundDomainException("Settlement was not found.", "settlement_not_found");

        if (settlement.RecipientUserId != actorUserId)
        {
            throw new ForbiddenDomainException("Only the recipient can confirm a recorded settlement.", "confirm_forbidden");
        }

        if (settlement.Status != SettlementStatus.Recorded)
        {
            throw new ConflictDomainException($"Settlement in status '{settlement.Status}' cannot be confirmed.", "invalid_settlement_status");
        }

        var now = DateTimeOffset.UtcNow;
        settlement.Status = SettlementStatus.Confirmed;
        settlement.ConfirmedByUserId = actorUserId;
        settlement.ConfirmedAt = now;
        settlement.UpdatedAt = now;

        var updated = await _settlements.UpdateAsync(settlement, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = updated.Id,
            AggregateType = "Settlement",
            Action = "SettlementConfirmed",
            ActorUserId = actorUserId,
            Summary = "Recipient confirmed the recorded settlement."
        }, ct);

        return await MapSettlementAsync(updated, ct);
    }

    public async Task<SettlementDto> DisputeSettlementAsync(
        string actorUserId,
        string settlementId,
        DisputeSettlementRequest request,
        CancellationToken ct = default)
    {
        var settlement = await _settlements.GetByIdAsync(settlementId, ct)
            ?? throw new NotFoundDomainException("Settlement was not found.", "settlement_not_found");

        if (settlement.RecipientUserId != actorUserId)
        {
            throw new ForbiddenDomainException("Only the recipient can dispute a recorded settlement.", "dispute_forbidden");
        }

        if (settlement.Status is SettlementStatus.Disputed or SettlementStatus.Reversed)
        {
            throw new ConflictDomainException($"Settlement in status '{settlement.Status}' cannot be disputed.", "invalid_settlement_status");
        }

        var now = DateTimeOffset.UtcNow;
        settlement.Status = SettlementStatus.Disputed;
        settlement.DisputeReason = request.Reason.Trim();
        settlement.DisputedByUserId = actorUserId;
        settlement.DisputedAt = now;
        settlement.UpdatedAt = now;

        var updated = await _settlements.UpdateAsync(settlement, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = updated.Id,
            AggregateType = "Settlement",
            Action = "SettlementDisputed",
            ActorUserId = actorUserId,
            Summary = $"Settlement disputed: {updated.DisputeReason}"
        }, ct);

        await _projections.RebuildForUsersAsync([updated.PayerUserId, updated.RecipientUserId], ct);
        return await MapSettlementAsync(updated, ct);
    }

    public async Task<SettlementDto> ReverseSettlementAsync(
        string actorUserId,
        string settlementId,
        ReverseSettlementRequest request,
        CancellationToken ct = default)
    {
        var settlement = await _settlements.GetByIdAsync(settlementId, ct)
            ?? throw new NotFoundDomainException("Settlement was not found.", "settlement_not_found");

        if (settlement.Status == SettlementStatus.Reversed)
        {
            throw new ConflictDomainException("Settlement has already been reversed.", "already_reversed");
        }

        var authorized = settlement.CreatedByUserId == actorUserId
            || settlement.PayerUserId == actorUserId
            || settlement.RecipientUserId == actorUserId;

        if (!authorized && !string.IsNullOrWhiteSpace(settlement.GroupId))
        {
            var member = await _groups.GetMemberAsync(settlement.GroupId, actorUserId, ct);
            authorized = member is { Status: GroupMemberStatus.Active, Role: GroupMemberRole.Owner or GroupMemberRole.Admin };
        }

        if (!authorized)
        {
            throw new ForbiddenDomainException("You do not have permission to reverse this settlement.", "reverse_settlement_forbidden");
        }

        var now = DateTimeOffset.UtcNow;
        settlement.Status = SettlementStatus.Reversed;
        settlement.ReversalReason = request.Reason.Trim();
        settlement.ReversedByUserId = actorUserId;
        settlement.ReversedAt = now;
        settlement.UpdatedAt = now;

        var updated = await _settlements.UpdateAsync(settlement, ct);

        await _audit.AppendAsync(new AuditEvent
        {
            AggregateId = updated.Id,
            AggregateType = "Settlement",
            Action = "SettlementReversed",
            ActorUserId = actorUserId,
            Summary = $"Settlement reversed: {updated.ReversalReason}"
        }, ct);

        await _projections.RebuildForUsersAsync([updated.PayerUserId, updated.RecipientUserId], ct);
        return await MapSettlementAsync(updated, ct);
    }

    public async Task<SettlementDto> GetSettlementAsync(string actorUserId, string settlementId, CancellationToken ct = default)
    {
        var settlement = await _settlements.GetByIdAsync(settlementId, ct)
            ?? throw new NotFoundDomainException("Settlement was not found.", "settlement_not_found");

        await EnsureCanViewAsync(actorUserId, settlement, ct);
        return await MapSettlementAsync(settlement, ct);
    }

    public async Task<PagedResult<SettlementDto>> ListSettlementsAsync(
        string actorUserId,
        SettlementFilterQuery filter,
        CancellationToken ct = default)
    {
        IReadOnlyList<Settlement> source;
        if (!string.IsNullOrWhiteSpace(filter.GroupId))
        {
            var member = await _groups.GetMemberAsync(filter.GroupId, actorUserId, ct);
            if (member is null || member.Status != GroupMemberStatus.Active)
            {
                throw new ForbiddenDomainException("You do not have access to this group.", "group_access_denied");
            }
            source = await _settlements.GetByGroupIdAsync(filter.GroupId, ct);
        }
        else
        {
            source = await GetAllAccessibleSettlementsAsync(actorUserId, ct);
        }

        var filtered = source.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(filter.FriendUserId))
        {
            filtered = filtered.Where(s =>
                (s.PayerUserId == actorUserId && s.RecipientUserId == filter.FriendUserId) ||
                (s.RecipientUserId == actorUserId && s.PayerUserId == filter.FriendUserId));
        }

        if (filter.Status.HasValue)
        {
            filtered = filtered.Where(s => s.Status == filter.Status.Value);
        }

        var ordered = filtered
            .OrderByDescending(s => s.SettlementDate)
            .ThenByDescending(s => s.CreatedAt)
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
        var mapped = await MapSettlementsAsync(page, ct);

        return new PagedResult<SettlementDto>(
            mapped,
            hasMore ? nextOffset.ToString(CultureInfo.InvariantCulture) : null,
            hasMore,
            ordered.Count);
    }

    public async Task<IReadOnlyList<Settlement>> GetAllAccessibleSettlementsAsync(string actorUserId, CancellationToken ct = default)
    {
        var userSettlements = await _settlements.GetForUserAsync(actorUserId, ct);
        var memberships = await _groups.GetMembershipsForUserAsync(actorUserId, ct);
        var activeGroupIds = memberships
            .Where(m => m.Status == GroupMemberStatus.Active)
            .Select(m => m.GroupId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var byId = new Dictionary<string, Settlement>(StringComparer.Ordinal);
        foreach (var s in userSettlements)
        {
            byId[s.Id] = s;
        }
        foreach (var gid in activeGroupIds)
        {
            foreach (var s in await _settlements.GetByGroupIdAsync(gid, ct))
            {
                byId[s.Id] = s;
            }
        }
        return byId.Values.ToList();
    }

    private static long ComputeAllowedGroupSettlementMinor(
        GroupBalanceReport? report,
        string payerUserId,
        string recipientUserId)
    {
        if (report is null) return 0;

        // Check pairwise balance between payer & recipient
        long pairwiseOwed = 0;
        foreach (var p in report.PairwiseBalances)
        {
            if (p.UserAId == recipientUserId && p.UserBId == payerUserId && p.NetAmountMinor > 0)
            {
                pairwiseOwed = p.NetAmountMinor;
            }
            else if (p.UserAId == payerUserId && p.UserBId == recipientUserId && p.NetAmountMinor < 0)
            {
                pairwiseOwed = -p.NetAmountMinor;
            }
        }

        // Also check net-balance cap for simplified debts
        var payerNet = report.MemberBalances.FirstOrDefault(m => m.UserId == payerUserId)?.NetBalanceMinor ?? 0;
        var recipientNet = report.MemberBalances.FirstOrDefault(m => m.UserId == recipientUserId)?.NetBalanceMinor ?? 0;
        long simplifiedCap = 0;
        if (payerNet < 0 && recipientNet > 0)
        {
            simplifiedCap = Math.Min(-payerNet, recipientNet);
        }

        return Math.Max(pairwiseOwed, simplifiedCap);
    }

    private async Task EnsureCanViewAsync(string actorUserId, Settlement settlement, CancellationToken ct)
    {
        if (settlement.PayerUserId == actorUserId || settlement.RecipientUserId == actorUserId)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(settlement.GroupId))
        {
            var member = await _groups.GetMemberAsync(settlement.GroupId, actorUserId, ct);
            if (member is { Status: GroupMemberStatus.Active })
            {
                return;
            }
        }

        throw new ForbiddenDomainException("You do not have access to this settlement.", "settlement_access_denied");
    }

    public async Task<IReadOnlyList<SettlementDto>> MapSettlementsAsync(IReadOnlyList<Settlement> settlements, CancellationToken ct = default)
    {
        if (settlements.Count == 0) return [];

        var userIds = settlements
            .SelectMany(s => new[] { s.PayerUserId, s.RecipientUserId })
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var usersMap = await _users.GetByIdsAsync(userIds, ct);

        var groupIds = settlements
            .Where(s => !string.IsNullOrWhiteSpace(s.GroupId))
            .Select(s => s.GroupId!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var groupsMap = groupIds.Count > 0
            ? await _groups.GetByIdsAsync(groupIds, ct)
            : new Dictionary<string, Group>();

        string NameOf(string uid) => usersMap.TryGetValue(uid, out var u) ? u.DisplayName : "Unknown";

        return settlements.Select(s => new SettlementDto(
            s.Id,
            s.GroupId,
            !string.IsNullOrWhiteSpace(s.GroupId) && groupsMap.TryGetValue(s.GroupId, out var g) ? g.Name : null,
            s.PayerUserId,
            NameOf(s.PayerUserId),
            s.RecipientUserId,
            NameOf(s.RecipientUserId),
            s.AmountMinor,
            s.Currency,
            s.SettlementDate,
            s.PaymentMethod,
            s.Notes,
            s.Status,
            s.CreatedByUserId,
            s.ConfirmedByUserId,
            s.ConfirmedAt,
            s.DisputeReason,
            s.DisputedAt,
            s.ReversalReason,
            s.ReversedAt,
            s.CreatedAt,
            s.ETag)).ToList();
    }

    private async Task<SettlementDto> MapSettlementAsync(Settlement settlement, CancellationToken ct)
    {
        var list = await MapSettlementsAsync([settlement], ct);
        return list[0];
    }

    private static string ValidateDate(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (!DateOnly.TryParseExact(raw.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            throw new ValidationDomainException("Settlement date must be in YYYY-MM-DD format.", "invalid_date");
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
