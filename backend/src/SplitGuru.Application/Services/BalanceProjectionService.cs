using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Services;

namespace SplitGuru.Application.Services;

/// <summary>
/// Maintains read-optimized UserBalanceViews projections from authoritative Expense and Settlement records,
/// and supports full reconciliation (Section 4.2 & 5.2).
/// </summary>
public sealed class BalanceProjectionService
{
    private readonly IExpenseRepository _expenses;
    private readonly ISettlementRepository _settlements;
    private readonly IUserBalanceViewRepository _balanceViews;
    private readonly BalanceEngine _balanceEngine;

    public BalanceProjectionService(
        IExpenseRepository expenses,
        ISettlementRepository settlements,
        IUserBalanceViewRepository balanceViews,
        BalanceEngine balanceEngine)
    {
        _expenses = expenses;
        _settlements = settlements;
        _balanceViews = balanceViews;
        _balanceEngine = balanceEngine;
    }

    public async Task RebuildForUsersAsync(IEnumerable<string> userIds, CancellationToken ct = default)
    {
        foreach (var userId in userIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal))
        {
            await ReconcileUserAsync(userId, ct);
        }
    }

    public async Task<UserBalanceView> ReconcileUserAsync(string userId, CancellationToken ct = default)
    {
        var expenses = await _expenses.GetForUserAsync(userId, ct);
        var settlements = await _settlements.GetForUserAsync(userId, ct);

        var otherUserIds = expenses
            .SelectMany(e => e.ParticipantUserIds)
            .Concat(settlements.SelectMany(s => new[] { s.PayerUserId, s.RecipientUserId }))
            .Where(id => id != userId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var totalsByCurrency = new Dictionary<string, (long OwedToUser, long UserOwes)>(StringComparer.OrdinalIgnoreCase);

        foreach (var otherId in otherUserIds)
        {
            var friendReports = _balanceEngine.CalculateFriendBalances(userId, otherId, expenses, settlements);
            foreach (var report in friendReports)
            {
                if (!totalsByCurrency.ContainsKey(report.Currency))
                {
                    totalsByCurrency[report.Currency] = (0, 0);
                }

                var cur = totalsByCurrency[report.Currency];
                if (report.NetBalanceMinor > 0)
                {
                    totalsByCurrency[report.Currency] = (cur.OwedToUser + report.NetBalanceMinor, cur.UserOwes);
                }
                else if (report.NetBalanceMinor < 0)
                {
                    totalsByCurrency[report.Currency] = (cur.OwedToUser, cur.UserOwes + (-report.NetBalanceMinor));
                }
            }
        }

        var view = new UserBalanceView
        {
            Id = userId,
            UserId = userId,
            SummariesByCurrency = totalsByCurrency
                .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kvp => new CurrencyBalanceSummary
                {
                    Currency = kvp.Key,
                    TotalOwedToUserMinor = kvp.Value.OwedToUser,
                    TotalUserOwesMinor = kvp.Value.UserOwes,
                    NetBalanceMinor = kvp.Value.OwedToUser - kvp.Value.UserOwes
                })
                .ToList(),
            RebuiltAt = DateTimeOffset.UtcNow
        };

        await _balanceViews.UpsertAsync(view, ct);
        return view;
    }
}
