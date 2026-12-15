using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;
using SplitGuru.Domain.Services;

namespace SplitGuru.Application.Services;

public sealed class BalanceQueryService
{
    private readonly IExpenseRepository _expenses;
    private readonly ISettlementRepository _settlements;
    private readonly IGroupRepository _groups;
    private readonly IFriendshipRepository _friendships;
    private readonly IUserRepository _users;
    private readonly IUserBalanceViewRepository _balanceViews;
    private readonly BalanceEngine _balanceEngine;
    private readonly BalanceProjectionService _projections;

    public BalanceQueryService(
        IExpenseRepository expenses,
        ISettlementRepository settlements,
        IGroupRepository groups,
        IFriendshipRepository friendships,
        IUserRepository users,
        IUserBalanceViewRepository balanceViews,
        BalanceEngine balanceEngine,
        BalanceProjectionService projections)
    {
        _expenses = expenses;
        _settlements = settlements;
        _groups = groups;
        _friendships = friendships;
        _users = users;
        _balanceViews = balanceViews;
        _balanceEngine = balanceEngine;
        _projections = projections;
    }

    public async Task<UserBalancesOverviewDto> GetUserBalancesOverviewAsync(string actorUserId, CancellationToken ct = default)
    {
        var userExpenses = await _expenses.GetForUserAsync(actorUserId, ct);
        var userSettlements = await _settlements.GetForUserAsync(actorUserId, ct);
        var memberships = await _groups.GetMembershipsForUserAsync(actorUserId, ct);
        var activeGroupIds = memberships
            .Where(m => m.Status == GroupMemberStatus.Active)
            .Select(m => m.GroupId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var groupsMap = activeGroupIds.Count > 0
            ? await _groups.GetByIdsAsync(activeGroupIds, ct)
            : new Dictionary<string, Group>();

        var otherUserIds = userExpenses
            .SelectMany(e => e.ParticipantUserIds)
            .Concat(userSettlements.SelectMany(s => new[] { s.PayerUserId, s.RecipientUserId }))
            .Where(id => id != actorUserId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var usersMap = await _users.GetByIdsAsync(otherUserIds, ct);

        var friendSummaries = new List<FriendBalanceSummaryDto>();
        var totalsMap = new Dictionary<string, (long OwedToUser, long UserOwes)>(StringComparer.OrdinalIgnoreCase);

        foreach (var otherId in otherUserIds)
        {
            var reports = _balanceEngine.CalculateFriendBalances(actorUserId, otherId, userExpenses, userSettlements);
            foreach (var report in reports)
            {
                if (report.NetBalanceMinor == 0) continue;

                if (!totalsMap.ContainsKey(report.Currency))
                {
                    totalsMap[report.Currency] = (0, 0);
                }

                var cur = totalsMap[report.Currency];
                if (report.NetBalanceMinor > 0)
                {
                    totalsMap[report.Currency] = (cur.OwedToUser + report.NetBalanceMinor, cur.UserOwes);
                }
                else
                {
                    totalsMap[report.Currency] = (cur.OwedToUser, cur.UserOwes + (-report.NetBalanceMinor));
                }

                if (usersMap.TryGetValue(otherId, out var u))
                {
                    friendSummaries.Add(new FriendBalanceSummaryDto(
                        u.Id,
                        u.DisplayName,
                        u.Email,
                        u.ProfileImageUrl,
                        report.Currency,
                        report.NetBalanceMinor));
                }
            }
        }

        var groupSummaries = new List<GroupBalanceSummaryDto>();
        foreach (var gid in activeGroupIds)
        {
            if (!groupsMap.TryGetValue(gid, out var grp)) continue;
            var gExpenses = await _expenses.GetByGroupIdAsync(gid, ct);
            var gSettlements = await _settlements.GetByGroupIdAsync(gid, ct);
            var gReports = _balanceEngine.CalculateGroupBalances(gid, gExpenses, gSettlements);
            foreach (var gr in gReports)
            {
                var myBal = gr.MemberBalances.FirstOrDefault(m => m.UserId == actorUserId);
                if (myBal is not null && myBal.NetBalanceMinor != 0)
                {
                    groupSummaries.Add(new GroupBalanceSummaryDto(gid, grp.Name, gr.Currency, myBal.NetBalanceMinor));
                }
            }
        }

        var totalsList = totalsMap
            .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kvp => new CurrencyTotalsDto(
                kvp.Key,
                kvp.Value.OwedToUser,
                kvp.Value.UserOwes,
                kvp.Value.OwedToUser - kvp.Value.UserOwes))
            .ToList();

        var view = await _balanceViews.GetByUserIdAsync(actorUserId, ct);

        return new UserBalancesOverviewDto(
            totalsList,
            friendSummaries.OrderByDescending(f => Math.Abs(f.NetBalanceMinor)).ToList(),
            groupSummaries.OrderByDescending(g => Math.Abs(g.NetBalanceMinor)).ToList(),
            view?.RebuiltAt);
    }

    public async Task<FriendDetailBalanceDto> GetFriendBalanceAsync(
        string actorUserId,
        string friendUserId,
        CancellationToken ct = default)
    {
        var friendUser = await _users.GetByIdAsync(friendUserId, ct)
            ?? throw new NotFoundDomainException("User was not found.", "user_not_found");

        var friendship = await _friendships.GetByUserAndFriendAsync(actorUserId, friendUserId, ct);
        var areFriends = friendship?.Status == FriendshipStatus.Accepted;

        var actorExpenses = await _expenses.GetForUserAsync(actorUserId, ct);
        var actorSettlements = await _settlements.GetForUserAsync(actorUserId, ct);

        var sharedExpenses = actorExpenses.Where(e => e.ParticipantUserIds.Contains(friendUserId)).ToList();
        var sharedSettlements = actorSettlements.Where(s =>
            (s.PayerUserId == actorUserId && s.RecipientUserId == friendUserId) ||
            (s.RecipientUserId == actorUserId && s.PayerUserId == friendUserId)).ToList();

        var groupIds = sharedExpenses
            .Concat<object>(sharedSettlements)
            .Select(o => o is Expense e ? e.GroupId : ((Settlement)o).GroupId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Cast<string>()
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var groupsMap = groupIds.Count > 0
            ? await _groups.GetByIdsAsync(groupIds, ct)
            : new Dictionary<string, Group>();

        var reports = _balanceEngine.CalculateFriendBalances(actorUserId, friendUserId, sharedExpenses, sharedSettlements);

        var balancesByCurrency = reports.Select(r => new FriendCurrencyBalanceDto(
            r.Currency,
            r.NetBalanceMinor,
            r.Explanations.Select(ex => new FriendBalanceExplanationDto(
                ex.SourceType,
                ex.SourceId,
                ex.GroupId,
                ex.GroupId is not null && groupsMap.TryGetValue(ex.GroupId, out var g) ? g.Name : null,
                ex.Date,
                ex.Description,
                ex.Currency,
                ex.ImpactMinor)).ToList())).ToList();

        return new FriendDetailBalanceDto(
            new UserSummaryDto(friendUser.Id, friendUser.DisplayName, friendUser.Email, friendUser.ProfileImageUrl),
            areFriends,
            balancesByCurrency);
    }

    public async Task<GroupBalancesDto> GetGroupBalancesAsync(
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

        var expenses = await _expenses.GetByGroupIdAsync(groupId, ct);
        var settlements = await _settlements.GetByGroupIdAsync(groupId, ct);
        var members = await _groups.GetGroupMembersAsync(groupId, ct);

        var allUserIds = members.Select(m => m.UserId)
            .Concat(expenses.SelectMany(e => e.ParticipantUserIds))
            .Concat(settlements.SelectMany(s => new[] { s.PayerUserId, s.RecipientUserId }))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var usersMap = await _users.GetByIdsAsync(allUserIds, ct);

        string NameOf(string uid) => usersMap.TryGetValue(uid, out var u) ? u.DisplayName : "Unknown";
        string EmailOf(string uid) => usersMap.TryGetValue(uid, out var u) ? u.Email : "";

        var reports = _balanceEngine.CalculateGroupBalances(groupId, expenses, settlements);
        var currencyDtos = reports.Select(r => new GroupCurrencyBalancesDto(
            r.Currency,
            r.MemberBalances.Select(mb => new GroupMemberBalanceDto(
                mb.UserId,
                NameOf(mb.UserId),
                EmailOf(mb.UserId),
                mb.PaidMinor,
                mb.ShareMinor,
                mb.SettlementPaidMinor,
                mb.SettlementReceivedMinor,
                mb.NetBalanceMinor)).ToList(),
            r.PairwiseBalances.Select(pb => new PairwiseBalanceDto(
                pb.UserAId,
                NameOf(pb.UserAId),
                pb.UserBId,
                NameOf(pb.UserBId),
                pb.Currency,
                pb.NetAmountMinor)).ToList(),
            r.SimplifiedDebts.Select(sd => new SimplifiedDebtDto(
                sd.FromUserId,
                NameOf(sd.FromUserId),
                sd.ToUserId,
                NameOf(sd.ToUserId),
                sd.Currency,
                sd.AmountMinor)).ToList())).ToList();

        return new GroupBalancesDto(group.Id, group.Name, currencyDtos);
    }

    public async Task<UserBalanceView> ReconcileMyBalancesAsync(string actorUserId, CancellationToken ct = default)
    {
        return await _projections.ReconcileUserAsync(actorUserId, ct);
    }
}
