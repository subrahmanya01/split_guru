using System.Globalization;
using System.Text;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.Services;

public sealed class ReportAndDashboardService
{
    private readonly ExpenseService _expenseService;
    private readonly SettlementService _settlementService;
    private readonly GroupService _groupService;
    private readonly FriendService _friendService;
    private readonly BalanceQueryService _balanceQueryService;
    private readonly IGroupRepository _groups;
    private readonly IUserRepository _users;

    public ReportAndDashboardService(
        ExpenseService expenseService,
        SettlementService settlementService,
        GroupService groupService,
        FriendService friendService,
        BalanceQueryService balanceQueryService,
        IGroupRepository groups,
        IUserRepository users)
    {
        _expenseService = expenseService;
        _settlementService = settlementService;
        _groupService = groupService;
        _friendService = friendService;
        _balanceQueryService = balanceQueryService;
        _groups = groups;
        _users = users;
    }

    public async Task<DashboardDto> GetDashboardAsync(
        string actorUserId,
        string? fromDate = null,
        string? toDate = null,
        string? groupId = null,
        CancellationToken ct = default)
    {
        var overview = await _balanceQueryService.GetUserBalancesOverviewAsync(actorUserId, ct);
        var expenses = await _expenseService.ListExpensesAsync(actorUserId, new ExpenseFilterQuery(
            GroupId: groupId,
            FromDate: fromDate,
            ToDate: toDate,
            PageSize: 10), ct);
        var settlements = await _settlementService.ListSettlementsAsync(actorUserId, new SettlementFilterQuery(
            GroupId: groupId,
            PageSize: 10), ct);
        var activeGroups = await _groupService.ListUserGroupsAsync(actorUserId, includeArchived: false, ct);

        return new DashboardDto(
            overview.TotalsByCurrency,
            overview.FriendBalances,
            overview.GroupBalances,
            expenses.Items.ToList(),
            settlements.Items.ToList(),
            activeGroups.ToList());
    }

    public async Task<ReportSummaryDto> GetReportSummaryAsync(
        string actorUserId,
        string? fromDate = null,
        string? toDate = null,
        string? groupId = null,
        CancellationToken ct = default)
    {
        var expenses = await GetFilteredActiveExpensesAsync(actorUserId, fromDate, toDate, groupId, ct);
        var groupsMap = await _groups.GetByIdsAsync(
            expenses.Where(e => !string.IsNullOrWhiteSpace(e.GroupId)).Select(e => e.GroupId!).Distinct(), ct);

        var monthly = expenses
            .GroupBy(e => (Month: e.ExpenseDate.Length >= 7 ? e.ExpenseDate[..7] : e.ExpenseDate, e.Currency))
            .Select(g => new MonthlyReportRowDto(
                g.Key.Month,
                g.Key.Currency,
                g.Count(),
                g.Sum(e => e.TotalAmountMinor),
                g.Sum(e => e.Splits.Where(s => s.UserId == actorUserId).Sum(s => s.ShareMinor)),
                g.Sum(e => e.Payers.Where(p => p.UserId == actorUserId).Sum(p => p.AmountMinor))))
            .OrderByDescending(r => r.Month)
            .ThenBy(r => r.Currency, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var categories = expenses
            .GroupBy(e => (e.Category, e.Currency))
            .Select(g => new CategoryReportRowDto(
                g.Key.Category,
                g.Key.Currency,
                g.Count(),
                g.Sum(e => e.TotalAmountMinor),
                g.Sum(e => e.Splits.Where(s => s.UserId == actorUserId).Sum(s => s.ShareMinor))))
            .OrderByDescending(r => r.UserShareMinor)
            .ToList();

        var groupRows = expenses
            .Where(e => !string.IsNullOrWhiteSpace(e.GroupId))
            .GroupBy(e => (GroupId: e.GroupId!, e.Currency))
            .Select(g => new GroupReportRowDto(
                g.Key.GroupId,
                groupsMap.TryGetValue(g.Key.GroupId, out var grp) ? grp.Name : "Unknown Group",
                g.Key.Currency,
                g.Count(),
                g.Sum(e => e.TotalAmountMinor),
                g.Sum(e => e.Splits.Where(s => s.UserId == actorUserId).Sum(s => s.ShareMinor))))
            .OrderByDescending(r => r.TotalSpentMinor)
            .ToList();

        var paidByMe = expenses
            .GroupBy(e => e.Currency)
            .Select(g =>
            {
                var paid = g.Sum(e => e.Payers.Where(p => p.UserId == actorUserId).Sum(p => p.AmountMinor));
                var share = g.Sum(e => e.Splits.Where(s => s.UserId == actorUserId).Sum(s => s.ShareMinor));
                return new CurrencyTotalsDto(g.Key, paid, share, paid - share);
            })
            .ToList();

        return new ReportSummaryDto(monthly, categories, groupRows, paidByMe);
    }

    public async Task<string> ExportExpensesCsvAsync(
        string actorUserId,
        string? fromDate = null,
        string? toDate = null,
        string? groupId = null,
        CancellationToken ct = default)
    {
        var expenses = await GetFilteredActiveExpensesAsync(actorUserId, fromDate, toDate, groupId, ct);
        var mapped = await _expenseService.MapExpensesAsync(actorUserId, expenses, ct);

        var sb = new StringBuilder();
        sb.AppendLine("Date,Description,Group,Category,Currency,TotalAmount,YouPaid,YourShare,YourNetImpact,SplitMethod,Payers,ParticipantShares,Notes,CreatedBy,ExpenseId");

        foreach (var exp in mapped.OrderByDescending(e => e.ExpenseDate).ThenByDescending(e => e.CreatedAt))
        {
            var scale = exp.Currency.Equals("JPY", StringComparison.OrdinalIgnoreCase) ? 1m : 100m;
            var format = exp.Currency.Equals("JPY", StringComparison.OrdinalIgnoreCase) ? "0" : "0.00";

            var youPaidMinor = exp.Payers.Where(p => p.UserId == actorUserId).Sum(p => p.AmountMinor);
            var yourShareMinor = exp.Splits.Where(s => s.UserId == actorUserId).Sum(s => s.ShareMinor);

            var total = (exp.TotalAmountMinor / scale).ToString(format, CultureInfo.InvariantCulture);
            var youPaid = (youPaidMinor / scale).ToString(format, CultureInfo.InvariantCulture);
            var yourShare = (yourShareMinor / scale).ToString(format, CultureInfo.InvariantCulture);
            var impact = (exp.CurrentUserNetImpactMinor / scale).ToString(format, CultureInfo.InvariantCulture);

            var payersSummary = string.Join("; ", exp.Payers.Select(p =>
                $"{p.DisplayName}: {(p.AmountMinor / scale).ToString(format, CultureInfo.InvariantCulture)}"));
            var splitsSummary = string.Join("; ", exp.Splits.Select(s =>
                $"{s.DisplayName}: {(s.ShareMinor / scale).ToString(format, CultureInfo.InvariantCulture)}"));

            sb.AppendLine(string.Join(",",
                CsvEscape(exp.ExpenseDate),
                CsvEscapeText(exp.Description),
                CsvEscapeText(exp.GroupName ?? "Direct"),
                CsvEscape(exp.Category.ToString()),
                CsvEscape(exp.Currency),
                total,
                youPaid,
                yourShare,
                impact,
                CsvEscape(exp.SplitMethod.ToString()),
                CsvEscapeText(payersSummary),
                CsvEscapeText(splitsSummary),
                CsvEscapeText(exp.Notes ?? string.Empty),
                CsvEscapeText(exp.CreatedByName),
                CsvEscape(exp.Id)));
        }

        return sb.ToString();
    }

    public async Task<GlobalSearchResultDto> SearchAsync(string actorUserId, string query, CancellationToken ct = default)
    {
        var term = query?.Trim() ?? string.Empty;
        if (term.Length == 0)
        {
            return new GlobalSearchResultDto([], [], []);
        }

        var expenses = await _expenseService.ListExpensesAsync(actorUserId, new ExpenseFilterQuery(Search: term, PageSize: 20), ct);
        var groups = (await _groupService.ListUserGroupsAsync(actorUserId, includeArchived: true, ct))
            .Where(g => g.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        (g.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();
        var friends = (await _friendService.ListFriendsAsync(actorUserId, ct))
            .Where(f => f.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        f.Email.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return new GlobalSearchResultDto(expenses.Items.ToList(), groups, friends);
    }

    private async Task<List<Expense>> GetFilteredActiveExpensesAsync(
        string actorUserId,
        string? fromDate,
        string? toDate,
        string? groupId,
        CancellationToken ct)
    {
        var all = await _expenseService.GetAllAccessibleExpensesAsync(actorUserId, ct);
        var query = all.Where(e => e.Status == ExpenseStatus.Active);

        if (!string.IsNullOrWhiteSpace(groupId))
        {
            query = query.Where(e => e.GroupId == groupId);
        }
        if (!string.IsNullOrWhiteSpace(fromDate))
        {
            query = query.Where(e => string.CompareOrdinal(e.ExpenseDate, fromDate) >= 0);
        }
        if (!string.IsNullOrWhiteSpace(toDate))
        {
            query = query.Where(e => string.CompareOrdinal(e.ExpenseDate, toDate) <= 0);
        }

        return query.ToList();
    }

    private static string CsvEscapeText(string value)
    {
        if (!string.IsNullOrEmpty(value) && (value[0] == '=' || value[0] == '+' || value[0] == '-' || value[0] == '@'))
        {
            value = "'" + value;
        }
        return CsvEscape(value);
    }

    private static string CsvEscape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}
