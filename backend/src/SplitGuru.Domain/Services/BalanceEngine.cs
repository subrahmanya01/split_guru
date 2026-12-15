using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Domain.Services;

public sealed record UserNetBalance(
    string UserId,
    string Currency,
    long PaidMinor,
    long ShareMinor,
    long SettlementPaidMinor,
    long SettlementReceivedMinor,
    long NetBalanceMinor);

public sealed record PairwiseBalance(
    string UserAId,
    string UserBId,
    string Currency,
    /// <summary>Positive means UserA is owed by UserB; negative means UserA owes UserB.</summary>
    long NetAmountMinor);

public sealed record SimplifiedDebt(
    string FromUserId,
    string ToUserId,
    string Currency,
    long AmountMinor);

public sealed record BalanceExplanationEntry(
    string SourceType,
    string SourceId,
    string? GroupId,
    string Date,
    string Description,
    string Currency,
    /// <summary>Impact on target user's balance relative to counterparty (+ = increases owed to target, - = decreases).</summary>
    long ImpactMinor);

public sealed record GroupBalanceReport(
    string GroupId,
    string Currency,
    List<UserNetBalance> MemberBalances,
    List<PairwiseBalance> PairwiseBalances,
    List<SimplifiedDebt> SimplifiedDebts);

public sealed record FriendBalanceReport(
    string CurrentUserId,
    string FriendUserId,
    string Currency,
    long NetBalanceMinor,
    List<BalanceExplanationEntry> Explanations);

/// <summary>
/// Pure domain engine for calculating balances, pairwise debts, transaction-level explanations,
/// and simplified debts across currencies without any dependency on HTTP or Cosmos DB.
/// </summary>
public sealed class BalanceEngine
{
    public List<GroupBalanceReport> CalculateGroupBalances(
        string groupId,
        IEnumerable<Expense> expenses,
        IEnumerable<Settlement> settlements)
    {
        var activeExpenses = expenses
            .Where(e => e.GroupId == groupId && e.Status == ExpenseStatus.Active)
            .ToList();

        var effectiveSettlements = settlements
            .Where(s => s.GroupId == groupId && s.IsEffective)
            .ToList();

        var currencies = activeExpenses.Select(e => e.Currency)
            .Concat(effectiveSettlements.Select(s => s.Currency))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var reports = new List<GroupBalanceReport>(currencies.Count);
        foreach (var currency in currencies)
        {
            var curExpenses = activeExpenses
                .Where(e => string.Equals(e.Currency, currency, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var curSettlements = effectiveSettlements
                .Where(s => string.Equals(s.Currency, currency, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var memberBalances = CalculateNetBalancesForCurrency(currency, curExpenses, curSettlements);
            var pairwise = CalculatePairwiseBalancesForCurrency(currency, curExpenses, curSettlements);
            var simplified = SimplifyDebts(currency, memberBalances);

            reports.Add(new GroupBalanceReport(groupId, currency, memberBalances, pairwise, simplified));
        }

        return reports;
    }

    public List<FriendBalanceReport> CalculateFriendBalances(
        string currentUserId,
        string friendUserId,
        IEnumerable<Expense> accessibleExpenses,
        IEnumerable<Settlement> accessibleSettlements)
    {
        var activeExpenses = accessibleExpenses
            .Where(e => e.Status == ExpenseStatus.Active)
            .ToList();
        var effectiveSettlements = accessibleSettlements
            .Where(s => s.IsEffective)
            .ToList();

        var currencies = activeExpenses.Select(e => e.Currency)
            .Concat(effectiveSettlements.Select(s => s.Currency))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var results = new List<FriendBalanceReport>();
        foreach (var currency in currencies)
        {
            long netMinor = 0;
            var explanations = new List<BalanceExplanationEntry>();

            foreach (var expense in activeExpenses
                .Where(e => string.Equals(e.Currency, currency, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.ExpenseDate)
                .ThenByDescending(e => e.CreatedAt))
            {
                var edges = DecomposeExpensePairwise(expense);
                foreach (var (fromUser, toUser, amount) in edges)
                {
                    if (fromUser == friendUserId && toUser == currentUserId)
                    {
                        netMinor += amount;
                        explanations.Add(new BalanceExplanationEntry(
                            "Expense",
                            expense.Id,
                            expense.GroupId,
                            expense.ExpenseDate,
                            expense.Description,
                            currency,
                            amount));
                    }
                    else if (fromUser == currentUserId && toUser == friendUserId)
                    {
                        netMinor -= amount;
                        explanations.Add(new BalanceExplanationEntry(
                            "Expense",
                            expense.Id,
                            expense.GroupId,
                            expense.ExpenseDate,
                            expense.Description,
                            currency,
                            -amount));
                    }
                }
            }

            foreach (var settlement in effectiveSettlements
                .Where(s => string.Equals(s.Currency, currency, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.SettlementDate)
                .ThenByDescending(s => s.CreatedAt))
            {
                if (settlement.PayerUserId == friendUserId && settlement.RecipientUserId == currentUserId)
                {
                    // Friend paid currentUser -> reduces what friend owes currentUser
                    netMinor -= settlement.AmountMinor;
                    explanations.Add(new BalanceExplanationEntry(
                        "Settlement",
                        settlement.Id,
                        settlement.GroupId,
                        settlement.SettlementDate,
                        $"Payment from friend ({settlement.PaymentMethod})",
                        currency,
                        -settlement.AmountMinor));
                }
                else if (settlement.PayerUserId == currentUserId && settlement.RecipientUserId == friendUserId)
                {
                    // CurrentUser paid friend -> reduces what currentUser owes friend
                    netMinor += settlement.AmountMinor;
                    explanations.Add(new BalanceExplanationEntry(
                        "Settlement",
                        settlement.Id,
                        settlement.GroupId,
                        settlement.SettlementDate,
                        $"Payment to friend ({settlement.PaymentMethod})",
                        currency,
                        settlement.AmountMinor));
                }
            }

            if (netMinor != 0 || explanations.Count > 0)
            {
                results.Add(new FriendBalanceReport(currentUserId, friendUserId, currency, netMinor, explanations));
            }
        }

        return results;
    }

    public List<UserNetBalance> CalculateNetBalancesForCurrency(
        string currency,
        IEnumerable<Expense> expenses,
        IEnumerable<Settlement> settlements)
    {
        var acc = new Dictionary<string, (long Paid, long Share, long SettledPaid, long SettledReceived)>(StringComparer.Ordinal);

        void Ensure(string userId)
        {
            if (!acc.ContainsKey(userId))
            {
                acc[userId] = (0, 0, 0, 0);
            }
        }

        foreach (var expense in expenses.Where(e =>
            e.Status == ExpenseStatus.Active &&
            string.Equals(e.Currency, currency, StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var payer in expense.Payers)
            {
                Ensure(payer.UserId);
                var cur = acc[payer.UserId];
                acc[payer.UserId] = (cur.Paid + payer.AmountMinor, cur.Share, cur.SettledPaid, cur.SettledReceived);
            }

            foreach (var split in expense.Splits)
            {
                Ensure(split.UserId);
                var cur = acc[split.UserId];
                acc[split.UserId] = (cur.Paid, cur.Share + split.ShareMinor, cur.SettledPaid, cur.SettledReceived);
            }
        }

        foreach (var settlement in settlements.Where(s =>
            s.IsEffective &&
            string.Equals(s.Currency, currency, StringComparison.OrdinalIgnoreCase)))
        {
            Ensure(settlement.PayerUserId);
            var payerCur = acc[settlement.PayerUserId];
            acc[settlement.PayerUserId] = (
                payerCur.Paid,
                payerCur.Share,
                payerCur.SettledPaid + settlement.AmountMinor,
                payerCur.SettledReceived);

            Ensure(settlement.RecipientUserId);
            var recCur = acc[settlement.RecipientUserId];
            acc[settlement.RecipientUserId] = (
                recCur.Paid,
                recCur.Share,
                recCur.SettledPaid,
                recCur.SettledReceived + settlement.AmountMinor);
        }

        return acc
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp =>
            {
                var (paid, share, sPaid, sRec) = kvp.Value;
                var net = (paid - share) + sPaid - sRec;
                return new UserNetBalance(kvp.Key, currency, paid, share, sPaid, sRec, net);
            })
            .ToList();
    }

    public List<PairwiseBalance> CalculatePairwiseBalancesForCurrency(
        string currency,
        IEnumerable<Expense> expenses,
        IEnumerable<Settlement> settlements)
    {
        // Canonical pair key: userA < userB, value > 0 means userA is owed by userB
        var pairs = new Dictionary<(string UserA, string UserB), long>();

        void AddEdge(string debtor, string creditor, long amount)
        {
            if (amount == 0 || debtor == creditor)
            {
                return;
            }

            if (string.CompareOrdinal(creditor, debtor) < 0)
            {
                var key = (creditor, debtor);
                pairs[key] = pairs.GetValueOrDefault(key) + amount;
            }
            else
            {
                var key = (debtor, creditor);
                pairs[key] = pairs.GetValueOrDefault(key) - amount;
            }
        }

        foreach (var expense in expenses.Where(e =>
            e.Status == ExpenseStatus.Active &&
            string.Equals(e.Currency, currency, StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var (fromUser, toUser, amount) in DecomposeExpensePairwise(expense))
            {
                AddEdge(fromUser, toUser, amount);
            }
        }

        foreach (var settlement in settlements.Where(s =>
            s.IsEffective &&
            string.Equals(s.Currency, currency, StringComparison.OrdinalIgnoreCase)))
        {
            // Settlement payer pays recipient, which acts like a reverse debt edge from recipient to payer
            AddEdge(settlement.RecipientUserId, settlement.PayerUserId, settlement.AmountMinor);
        }

        return pairs
            .Where(kvp => kvp.Value != 0)
            .OrderBy(kvp => kvp.Key.UserA, StringComparer.Ordinal)
            .ThenBy(kvp => kvp.Key.UserB, StringComparer.Ordinal)
            .Select(kvp => new PairwiseBalance(kvp.Key.UserA, kvp.Key.UserB, currency, kvp.Value))
            .ToList();
    }

    /// <summary>
    /// Decomposes an expense into directed (Debtor -> Creditor, AmountMinor) edges
    /// preserving each participant's exact net delta (Paid - Share).
    /// </summary>
    public static List<(string FromUserId, string ToUserId, long AmountMinor)> DecomposeExpensePairwise(Expense expense)
    {
        var nets = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var payer in expense.Payers)
        {
            nets[payer.UserId] = nets.GetValueOrDefault(payer.UserId) + payer.AmountMinor;
        }
        foreach (var split in expense.Splits)
        {
            nets[split.UserId] = nets.GetValueOrDefault(split.UserId) - split.ShareMinor;
        }

        var creditors = nets
            .Where(kvp => kvp.Value > 0)
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .ToList();
        var debtors = nets
            .Where(kvp => kvp.Value < 0)
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .ToList();

        if (creditors.Count == 0 || debtors.Count == 0)
        {
            return [];
        }

        var totalCredit = creditors.Sum(c => c.Value);
        var creditorWeights = creditors.Select(c => (decimal)c.Value).ToList();
        var result = new List<(string FromUserId, string ToUserId, long AmountMinor)>();

        if (creditors.Count == 1)
        {
            var creditorId = creditors[0].Key;
            foreach (var debtor in debtors)
            {
                result.Add((debtor.Key, creditorId, -debtor.Value));
            }
            return result;
        }

        // Track remaining credit per creditor so every creditor receives their exact total
        var remainingCredits = creditors.Select(c => c.Value).ToArray();

        for (var d = 0; d < debtors.Count; d++)
        {
            var debtorId = debtors[d].Key;
            var debtAmount = -debtors[d].Value;

            if (d == debtors.Count - 1)
            {
                // Last debtor settles all remaining creditor balances to guarantee exact conservation
                for (var c = 0; c < creditors.Count; c++)
                {
                    if (remainingCredits[c] > 0)
                    {
                        result.Add((debtorId, creditors[c].Key, remainingCredits[c]));
                        remainingCredits[c] = 0;
                    }
                }
            }
            else
            {
                var allocations = SplitCalculator.DistributeByLargestRemainder(debtAmount, creditorWeights, totalCredit);
                for (var c = 0; c < creditors.Count; c++)
                {
                    var alloc = Math.Min(allocations[c], remainingCredits[c]);
                    if (alloc > 0)
                    {
                        result.Add((debtorId, creditors[c].Key, alloc));
                        remainingCredits[c] -= alloc;
                    }
                }

                // If capping by remainingCredits left a remainder for this debtor, absorb from any remaining credit
                var assigned = result.Where(r => r.FromUserId == debtorId).Sum(r => r.AmountMinor);
                var diff = debtAmount - assigned;
                for (var c = 0; c < creditors.Count && diff > 0; c++)
                {
                    if (remainingCredits[c] > 0)
                    {
                        var extra = Math.Min(diff, remainingCredits[c]);
                        result.Add((debtorId, creditors[c].Key, extra));
                        remainingCredits[c] -= extra;
                        diff -= extra;
                    }
                }
            }
        }

        return result;
    }

    public List<SimplifiedDebt> SimplifyDebts(string currency, IEnumerable<UserNetBalance> balances)
    {
        var creditors = balances
            .Where(b => b.NetBalanceMinor > 0)
            .Select(b => (b.UserId, Amount: b.NetBalanceMinor))
            .OrderByDescending(x => x.Amount)
            .ThenBy(x => x.UserId, StringComparer.Ordinal)
            .ToList();

        var debtors = balances
            .Where(b => b.NetBalanceMinor < 0)
            .Select(b => (b.UserId, Amount: -b.NetBalanceMinor))
            .OrderByDescending(x => x.Amount)
            .ThenBy(x => x.UserId, StringComparer.Ordinal)
            .ToList();

        var result = new List<SimplifiedDebt>();
        var ci = 0;
        var di = 0;

        while (ci < creditors.Count && di < debtors.Count)
        {
            var creditor = creditors[ci];
            var debtor = debtors[di];
            var settleAmount = Math.Min(creditor.Amount, debtor.Amount);

            if (settleAmount > 0)
            {
                result.Add(new SimplifiedDebt(debtor.UserId, creditor.UserId, currency, settleAmount));
            }

            creditor.Amount -= settleAmount;
            debtor.Amount -= settleAmount;

            creditors[ci] = creditor;
            debtors[di] = debtor;

            if (creditor.Amount == 0) ci++;
            if (debtor.Amount == 0) di++;
        }

        return result;
    }
}
