using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Services;

namespace SplitGuru.Tests.Domain;

public sealed class BalanceEngineTests
{
    private readonly BalanceEngine _engine = new();

    [Fact]
    public void GroupBalances_MatchesSpecificationExample_AndSimplifiesDebts()
    {
        // A paid 1000, B paid 500, split 500 each among A, B, C -> A: +500, B: 0, C: -500
        var expense = new Expense
        {
            Id = "e1",
            GroupId = "g1",
            Currency = "INR",
            TotalAmountMinor = 150000,
            Status = ExpenseStatus.Active,
            Payers =
            [
                new ExpensePayer { UserId = "A", AmountMinor = 100000 },
                new ExpensePayer { UserId = "B", AmountMinor = 50000 }
            ],
            Splits =
            [
                new ExpenseSplit { UserId = "A", ShareMinor = 50000 },
                new ExpenseSplit { UserId = "B", ShareMinor = 50000 },
                new ExpenseSplit { UserId = "C", ShareMinor = 50000 }
            ],
            ParticipantUserIds = ["A", "B", "C"]
        };

        var reports = _engine.CalculateGroupBalances("g1", [expense], []);
        var inr = Assert.Single(reports);

        Assert.Equal(+50000L, inr.MemberBalances.Single(m => m.UserId == "A").NetBalanceMinor);
        Assert.Equal(0L, inr.MemberBalances.Single(m => m.UserId == "B").NetBalanceMinor);
        Assert.Equal(-50000L, inr.MemberBalances.Single(m => m.UserId == "C").NetBalanceMinor);

        var simplified = Assert.Single(inr.SimplifiedDebts);
        Assert.Equal("C", simplified.FromUserId);
        Assert.Equal("A", simplified.ToUserId);
        Assert.Equal(50000L, simplified.AmountMinor);
    }

    [Fact]
    public void DebtSimplification_ChainAtoBtoC_SimplifiesToAtoC()
    {
        // A owes B 500; B owes C 500 -> A net -500, B net 0, C net +500
        var e1 = new Expense
        {
            Id = "e1",
            GroupId = "g1",
            Currency = "INR",
            TotalAmountMinor = 50000,
            Status = ExpenseStatus.Active,
            Payers = [new ExpensePayer { UserId = "B", AmountMinor = 50000 }],
            Splits = [new ExpenseSplit { UserId = "A", ShareMinor = 50000 }],
            ParticipantUserIds = ["A", "B"]
        };
        var e2 = new Expense
        {
            Id = "e2",
            GroupId = "g1",
            Currency = "INR",
            TotalAmountMinor = 50000,
            Status = ExpenseStatus.Active,
            Payers = [new ExpensePayer { UserId = "C", AmountMinor = 50000 }],
            Splits = [new ExpenseSplit { UserId = "B", ShareMinor = 50000 }],
            ParticipantUserIds = ["B", "C"]
        };

        var inr = Assert.Single(_engine.CalculateGroupBalances("g1", [e1, e2], []));
        var debt = Assert.Single(inr.SimplifiedDebts);
        Assert.Equal("A", debt.FromUserId);
        Assert.Equal("C", debt.ToUserId);
        Assert.Equal(50000L, debt.AmountMinor);
    }

    [Fact]
    public void PartialAndFullSettlements_AndCurrencySeparation_WorkCorrectly()
    {
        var expInr = new Expense
        {
            Id = "e-inr",
            GroupId = "g1",
            Currency = "INR",
            TotalAmountMinor = 100000,
            Status = ExpenseStatus.Active,
            Payers = [new ExpensePayer { UserId = "A", AmountMinor = 100000 }],
            Splits = [new ExpenseSplit { UserId = "A", ShareMinor = 50000 }, new ExpenseSplit { UserId = "B", ShareMinor = 50000 }],
            ParticipantUserIds = ["A", "B"]
        };
        var expUsd = new Expense
        {
            Id = "e-usd",
            GroupId = "g1",
            Currency = "USD",
            TotalAmountMinor = 2000,
            Status = ExpenseStatus.Active,
            Payers = [new ExpensePayer { UserId = "A", AmountMinor = 2000 }],
            Splits = [new ExpenseSplit { UserId = "A", ShareMinor = 1000 }, new ExpenseSplit { UserId = "B", ShareMinor = 1000 }],
            ParticipantUserIds = ["A", "B"]
        };
        var partialSettlement = new Settlement
        {
            Id = "s1",
            GroupId = "g1",
            PayerUserId = "B",
            RecipientUserId = "A",
            AmountMinor = 20000,
            Currency = "INR",
            Status = SettlementStatus.Confirmed
        };
        var disputedSettlement = new Settlement
        {
            Id = "s2",
            GroupId = "g1",
            PayerUserId = "B",
            RecipientUserId = "A",
            AmountMinor = 30000,
            Currency = "INR",
            Status = SettlementStatus.Disputed
        };

        var reports = _engine.CalculateGroupBalances("g1", [expInr, expUsd], [partialSettlement, disputedSettlement]);
        Assert.Equal(2, reports.Count);

        var inr = reports.Single(r => r.Currency == "INR");
        Assert.Equal(+30000L, inr.MemberBalances.Single(m => m.UserId == "A").NetBalanceMinor);
        Assert.Equal(-30000L, inr.MemberBalances.Single(m => m.UserId == "B").NetBalanceMinor);

        var usd = reports.Single(r => r.Currency == "USD");
        Assert.Equal(+1000L, usd.MemberBalances.Single(m => m.UserId == "A").NetBalanceMinor);
        Assert.Equal(-1000L, usd.MemberBalances.Single(m => m.UserId == "B").NetBalanceMinor);
    }

    [Fact]
    public void ReversedExpenses_AreExcluded_AndExplanationsPreserveTraceability()
    {
        var active = new Expense
        {
            Id = "e1",
            Description = "Dinner",
            ExpenseDate = "2026-12-15",
            Currency = "INR",
            TotalAmountMinor = 40000,
            Status = ExpenseStatus.Active,
            Payers = [new ExpensePayer { UserId = "A", AmountMinor = 40000 }],
            Splits = [new ExpenseSplit { UserId = "A", ShareMinor = 20000 }, new ExpenseSplit { UserId = "B", ShareMinor = 20000 }],
            ParticipantUserIds = ["A", "B"]
        };
        var reversed = new Expense
        {
            Id = "e2",
            Description = "Duplicate Taxi",
            ExpenseDate = "2026-12-15",
            Currency = "INR",
            TotalAmountMinor = 20000,
            Status = ExpenseStatus.Reversed,
            Payers = [new ExpensePayer { UserId = "A", AmountMinor = 20000 }],
            Splits = [new ExpenseSplit { UserId = "A", ShareMinor = 10000 }, new ExpenseSplit { UserId = "B", ShareMinor = 10000 }],
            ParticipantUserIds = ["A", "B"]
        };

        var reports = _engine.CalculateFriendBalances("A", "B", [active, reversed], []);
        var inr = Assert.Single(reports);
        Assert.Equal(20000L, inr.NetBalanceMinor);
        var explanation = Assert.Single(inr.Explanations);
        Assert.Equal("e1", explanation.SourceId);
    }
}
