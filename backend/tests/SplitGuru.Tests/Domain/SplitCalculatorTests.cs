using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;
using SplitGuru.Domain.Services;

namespace SplitGuru.Tests.Domain;

public sealed class SplitCalculatorTests
{
    private readonly SplitCalculator _calc = new();

    [Fact]
    public void EqualSplit_DivisibleAmount_SplitsEvenly()
    {
        var result = _calc.Calculate(
            100000,
            [new ExpensePayerInput("u1", 100000)],
            SplitMethod.Equal,
            [new("u1"), new("u2"), new("u3"), new("u4")]);

        Assert.Equal([25000L, 25000L, 25000L, 25000L], result.Splits.Select(s => s.ShareMinor));
    }

    [Fact]
    public void EqualSplit_NonDivisibleAmount_DistributesRemainderDeterministically()
    {
        var result = _calc.Calculate(
            10000,
            [new ExpensePayerInput("u1", 10000)],
            SplitMethod.Equal,
            [new("u1"), new("u2"), new("u3")]);

        Assert.Equal([3334L, 3333L, 3333L], result.Splits.Select(s => s.ShareMinor));
        Assert.Equal(10000L, result.Splits.Sum(s => s.ShareMinor));
    }

    [Fact]
    public void ExactSplit_ValidShares_Succeeds()
    {
        var result = _calc.Calculate(
            50000,
            [new ExpensePayerInput("u1", 50000)],
            SplitMethod.Exact,
            [
                new("u1", ExactAmountMinor: 30000),
                new("u2", ExactAmountMinor: 20000)
            ]);

        Assert.Equal(30000L, result.Splits[0].ShareMinor);
        Assert.Equal(20000L, result.Splits[1].ShareMinor);
    }

    [Fact]
    public void ExactSplit_SumMismatch_ThrowsValidationException()
    {
        Assert.Throws<ValidationDomainException>(() => _calc.Calculate(
            50000,
            [new ExpensePayerInput("u1", 50000)],
            SplitMethod.Exact,
            [
                new("u1", ExactAmountMinor: 20000),
                new("u2", ExactAmountMinor: 20000)
            ]));
    }

    [Fact]
    public void PercentageSplit_ValidAndNonDivisible_RoundsDeterministically()
    {
        var result = _calc.Calculate(
            10000,
            [new ExpensePayerInput("u1", 10000)],
            SplitMethod.Percentage,
            [
                new("u1", Percentage: 33.33m),
                new("u2", Percentage: 33.33m),
                new("u3", Percentage: 33.34m)
            ]);

        Assert.Equal(10000L, result.Splits.Sum(s => s.ShareMinor));
        Assert.Equal(3333L, result.Splits[0].ShareMinor);
        Assert.Equal(3333L, result.Splits[1].ShareMinor);
        Assert.Equal(3334L, result.Splits[2].ShareMinor);
    }

    [Fact]
    public void PercentageSplit_Not100_ThrowsValidationException()
    {
        Assert.Throws<ValidationDomainException>(() => _calc.Calculate(
            10000,
            [new ExpensePayerInput("u1", 10000)],
            SplitMethod.Percentage,
            [
                new("u1", Percentage: 50m),
                new("u2", Percentage: 40m)
            ]));
    }

    [Fact]
    public void RatioSplit_TwoOneOne_SplitsProportionally()
    {
        var result = _calc.Calculate(
            100000,
            [new ExpensePayerInput("u1", 100000)],
            SplitMethod.Ratio,
            [
                new("u1", Ratio: 2m),
                new("u2", Ratio: 1m),
                new("u3", Ratio: 1m)
            ]);

        Assert.Equal([50000L, 25000L, 25000L], result.Splits.Select(s => s.ShareMinor));
    }

    [Fact]
    public void MultiplePayers_AndNonParticipatingPayer_Supported()
    {
        // Payer u1 pays 700, u2 pays 300. Participants are u2 and u3 (u1 did not participate).
        var result = _calc.Calculate(
            100000,
            [new ExpensePayerInput("u1", 70000), new ExpensePayerInput("u2", 30000)],
            SplitMethod.Equal,
            [new("u2"), new("u3")]);

        Assert.Equal(100000L, result.Payers.Sum(p => p.AmountMinor));
        Assert.Equal([50000L, 50000L], result.Splits.Select(s => s.ShareMinor));
    }

    [Fact]
    public void PayerSumMismatch_ThrowsValidationException()
    {
        Assert.Throws<ValidationDomainException>(() => _calc.Calculate(
            100000,
            [new ExpensePayerInput("u1", 60000), new ExpensePayerInput("u2", 30000)],
            SplitMethod.Equal,
            [new("u1"), new("u2")]));
    }
}
