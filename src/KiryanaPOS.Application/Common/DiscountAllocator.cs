using System.Numerics;

namespace KiryanaPOS.Application.Common;

/// <summary>
/// Deterministically allocates a whole-document amount across weighted lines so the allocations
/// always sum exactly to the total. Fractional remainders go to the largest fractional parts;
/// ties are broken by larger weight and then line order.
/// </summary>
public static class DiscountAllocator
{
    public static long[] Allocate(long total, IReadOnlyList<long> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);

        if (total < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(total), "Total to allocate cannot be negative.");
        }

        if (weights.Count == 0)
        {
            if (total == 0)
            {
                return [];
            }

            throw new InvalidOperationException("Cannot allocate a positive amount across no lines.");
        }

        if (weights.Any(weight => weight < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(weights), "Allocation weights cannot be negative.");
        }

        var result = new long[weights.Count];
        if (total == 0)
        {
            return result;
        }

        var totalWeight = weights.Aggregate(0L, (sum, weight) => checked(sum + weight));
        if (totalWeight <= 0)
        {
            throw new InvalidOperationException("Cannot allocate a positive amount when all weights are zero.");
        }

        if (total > totalWeight)
        {
            throw new InvalidOperationException("Total to allocate cannot exceed the sum of the weights.");
        }

        long allocated = 0;
        var remainders = new AllocationRemainder[weights.Count];
        for (var i = 0; i < weights.Count; i++)
        {
            var product = (Int128)total * weights[i];
            var share = (long)(product / totalWeight);
            var remainder = (long)(product % totalWeight);
            result[i] = share;
            allocated += share;
            remainders[i] = new AllocationRemainder(remainder, weights[i], i);
        }

        var leftover = checked(total - allocated);
        Array.Sort(remainders, static (left, right) =>
        {
            var byRemainder = right.Fractional.CompareTo(left.Fractional);
            if (byRemainder != 0)
            {
                return byRemainder;
            }

            var byWeight = right.Weight.CompareTo(left.Weight);
            return byWeight != 0 ? byWeight : left.Index.CompareTo(right.Index);
        });

        for (var i = 0; i < leftover; i++)
        {
            result[remainders[i].Index]++;
        }

        return result;
    }

    private readonly record struct AllocationRemainder(long Fractional, long Weight, int Index);
}
