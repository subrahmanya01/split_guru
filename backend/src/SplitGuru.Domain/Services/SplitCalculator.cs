using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Domain.Services;

public sealed record ExpensePayerInput(string UserId, long AmountMinor);

public sealed record SplitParticipantInput(
    string UserId,
    long? ExactAmountMinor = null,
    decimal? Percentage = null,
    decimal? Ratio = null);

public sealed record CalculatedSplitResult(
    List<ExpensePayer> Payers,
    List<ExpenseSplit> Splits);

/// <summary>
/// Pure domain service for validating payer allocations and calculating deterministic participant splits.
/// </summary>
public sealed class SplitCalculator
{
    private const decimal PercentageTolerance = 0.0001m;

    public CalculatedSplitResult Calculate(
        long totalAmountMinor,
        IReadOnlyList<ExpensePayerInput> payers,
        SplitMethod splitMethod,
        IReadOnlyList<SplitParticipantInput> participants)
    {
        if (totalAmountMinor <= 0)
        {
            throw new ValidationDomainException("Expense amount must be greater than zero.", "invalid_amount");
        }

        if (payers is null || payers.Count == 0)
        {
            throw new ValidationDomainException("At least one payer is required.", "missing_payers");
        }

        if (participants is null || participants.Count == 0)
        {
            throw new ValidationDomainException("At least one participant is required.", "missing_participants");
        }

        var normalizedPayers = ValidateAndBuildPayers(totalAmountMinor, payers);
        var normalizedSplits = CalculateSplits(totalAmountMinor, splitMethod, participants);

        return new CalculatedSplitResult(normalizedPayers, normalizedSplits);
    }

    private static List<ExpensePayer> ValidateAndBuildPayers(
        long totalAmountMinor,
        IReadOnlyList<ExpensePayerInput> payers)
    {
        var seenUsers = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<ExpensePayer>(payers.Count);
        long paidSum = 0;

        foreach (var payer in payers)
        {
            if (string.IsNullOrWhiteSpace(payer.UserId))
            {
                throw new ValidationDomainException("Payer user ID cannot be empty.", "invalid_payer");
            }

            if (!seenUsers.Add(payer.UserId))
            {
                throw new ValidationDomainException($"Duplicate payer '{payer.UserId}' is not allowed.", "duplicate_payer");
            }

            if (payer.AmountMinor <= 0)
            {
                throw new ValidationDomainException("Each payer allocation must be greater than zero.", "invalid_payer_amount");
            }

            paidSum = checked(paidSum + payer.AmountMinor);
            result.Add(new ExpensePayer
            {
                UserId = payer.UserId,
                AmountMinor = payer.AmountMinor
            });
        }

        if (paidSum != totalAmountMinor)
        {
            throw new ValidationDomainException(
                $"Sum of payer allocations ({paidSum}) must equal expense total ({totalAmountMinor}).",
                "payer_sum_mismatch");
        }

        return result;
    }

    private static List<ExpenseSplit> CalculateSplits(
        long totalAmountMinor,
        SplitMethod splitMethod,
        IReadOnlyList<SplitParticipantInput> participants)
    {
        var seenUsers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var participant in participants)
        {
            if (string.IsNullOrWhiteSpace(participant.UserId))
            {
                throw new ValidationDomainException("Participant user ID cannot be empty.", "invalid_participant");
            }

            if (!seenUsers.Add(participant.UserId))
            {
                throw new ValidationDomainException($"Duplicate participant '{participant.UserId}' is not allowed.", "duplicate_participant");
            }
        }

        return splitMethod switch
        {
            SplitMethod.Equal => CalculateEqualSplits(totalAmountMinor, participants),
            SplitMethod.Exact => CalculateExactSplits(totalAmountMinor, participants),
            SplitMethod.Percentage => CalculatePercentageSplits(totalAmountMinor, participants),
            SplitMethod.Ratio => CalculateRatioSplits(totalAmountMinor, participants),
            _ => throw new ValidationDomainException($"Unsupported split method '{splitMethod}'.", "invalid_split_method")
        };
    }

    private static List<ExpenseSplit> CalculateEqualSplits(
        long totalAmountMinor,
        IReadOnlyList<SplitParticipantInput> participants)
    {
        var count = participants.Count;
        var baseShare = totalAmountMinor / count;
        var remainder = totalAmountMinor % count;

        var splits = new List<ExpenseSplit>(count);
        for (var i = 0; i < count; i++)
        {
            var share = baseShare + (i < remainder ? 1 : 0);
            splits.Add(new ExpenseSplit
            {
                UserId = participants[i].UserId,
                ShareMinor = share
            });
        }

        return splits;
    }

    private static List<ExpenseSplit> CalculateExactSplits(
        long totalAmountMinor,
        IReadOnlyList<SplitParticipantInput> participants)
    {
        var splits = new List<ExpenseSplit>(participants.Count);
        long shareSum = 0;

        foreach (var participant in participants)
        {
            if (!participant.ExactAmountMinor.HasValue || participant.ExactAmountMinor.Value < 0)
            {
                throw new ValidationDomainException(
                    $"Exact split amount for '{participant.UserId}' must be zero or greater.",
                    "invalid_exact_amount");
            }

            var share = participant.ExactAmountMinor.Value;
            shareSum = checked(shareSum + share);
            splits.Add(new ExpenseSplit
            {
                UserId = participant.UserId,
                ShareMinor = share
            });
        }

        if (shareSum != totalAmountMinor)
        {
            throw new ValidationDomainException(
                $"Sum of participant shares ({shareSum}) must equal expense total ({totalAmountMinor}).",
                "split_sum_mismatch");
        }

        return splits;
    }

    private static List<ExpenseSplit> CalculatePercentageSplits(
        long totalAmountMinor,
        IReadOnlyList<SplitParticipantInput> participants)
    {
        decimal totalPct = 0m;
        foreach (var p in participants)
        {
            if (!p.Percentage.HasValue || p.Percentage.Value < 0m || p.Percentage.Value > 100m)
            {
                throw new ValidationDomainException(
                    $"Percentage for '{p.UserId}' must be between 0 and 100.",
                    "invalid_percentage");
            }
            totalPct += p.Percentage.Value;
        }

        if (Math.Abs(totalPct - 100m) > PercentageTolerance)
        {
            throw new ValidationDomainException(
                $"Sum of participant percentages ({totalPct}%) must equal 100%.",
                "percentage_sum_mismatch");
        }

        var weights = participants.Select(p => p.Percentage!.Value).ToList();
        var distributed = DistributeByLargestRemainder(totalAmountMinor, weights, totalPct);

        var splits = new List<ExpenseSplit>(participants.Count);
        for (var i = 0; i < participants.Count; i++)
        {
            splits.Add(new ExpenseSplit
            {
                UserId = participants[i].UserId,
                ShareMinor = distributed[i],
                Percentage = participants[i].Percentage
            });
        }

        return splits;
    }

    private static List<ExpenseSplit> CalculateRatioSplits(
        long totalAmountMinor,
        IReadOnlyList<SplitParticipantInput> participants)
    {
        decimal totalRatio = 0m;
        foreach (var p in participants)
        {
            if (!p.Ratio.HasValue || p.Ratio.Value <= 0m)
            {
                throw new ValidationDomainException(
                    $"Ratio share for '{p.UserId}' must be greater than zero.",
                    "invalid_ratio");
            }
            totalRatio += p.Ratio.Value;
        }

        if (totalRatio <= 0m)
        {
            throw new ValidationDomainException("Total ratio weight must be greater than zero.", "invalid_ratio_total");
        }

        var weights = participants.Select(p => p.Ratio!.Value).ToList();
        var distributed = DistributeByLargestRemainder(totalAmountMinor, weights, totalRatio);

        var splits = new List<ExpenseSplit>(participants.Count);
        for (var i = 0; i < participants.Count; i++)
        {
            splits.Add(new ExpenseSplit
            {
                UserId = participants[i].UserId,
                ShareMinor = distributed[i],
                Ratio = participants[i].Ratio
            });
        }

        return splits;
    }

    /// <summary>
    /// Deterministic largest-remainder (Hamilton) allocation for proportional minor-unit distribution.
    /// Guarantees sum(allocated) == totalAmountMinor with deterministic index tie-breaking.
    /// </summary>
    public static long[] DistributeByLargestRemainder(
        long totalAmountMinor,
        IReadOnlyList<decimal> weights,
        decimal totalWeight)
    {
        var count = weights.Count;
        var allocated = new long[count];
        var remainders = new (int Index, decimal Fraction)[count];
        long floorSum = 0;

        for (var i = 0; i < count; i++)
        {
            var exact = (decimal)totalAmountMinor * weights[i] / totalWeight;
            var floor = (long)Math.Floor(exact);
            allocated[i] = floor;
            floorSum += floor;
            remainders[i] = (i, exact - floor);
        }

        var leftover = totalAmountMinor - floorSum;
        if (leftover > 0)
        {
            foreach (var item in remainders
                .OrderByDescending(r => r.Fraction)
                .ThenBy(r => r.Index)
                .Take((int)leftover))
            {
                allocated[item.Index]++;
            }
        }

        return allocated;
    }
}
