namespace KiryanaPOS.Domain.Common;

/// <summary>
/// Perpetual weighted-average costing with integer fixed-point arithmetic.
///
/// Quantity is milli-base-units (1 base unit = 1000).
/// Average cost is expressed in micro-paisa per ONE base unit (1 paisa = 1,000,000 micro-paisa).
/// A cost RATE is not a ledger amount; all posted monetary values remain whole paisa.
/// </summary>
public static class WeightedAverageCost
{
    public const long MicroPaisaPerPaisa = 1_000_000;
    public const long ValueDivisor = 1_000_000_000; // qtyMilli * microPaisaPerBaseUnit -> paisa

    /// <summary>
    /// Computes the new weighted-average cost after an inventory receipt.
    /// The receipt is valued at its actual total cost (for example purchase line total including
    /// non-recoverable tax), so the result does not depend on separately rounding a unit cost.
    /// </summary>
    public static long ApplyReceipt(
        long existingQuantityMilli,
        long existingAverageMicroPaisa,
        long receivedQuantityMilli,
        long receivedTotalCostPaisa)
    {
        if (existingQuantityMilli < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(existingQuantityMilli), "Existing quantity cannot be negative.");
        }

        if (existingAverageMicroPaisa < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(existingAverageMicroPaisa), "Average cost cannot be negative.");
        }

        if (receivedQuantityMilli <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(receivedQuantityMilli), "Received quantity must be positive.");
        }

        if (receivedTotalCostPaisa < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(receivedTotalCostPaisa), "Received cost cannot be negative.");
        }

        var numerator = (Int128)existingQuantityMilli * existingAverageMicroPaisa
                        + (Int128)receivedTotalCostPaisa * ValueDivisor;
        var denominator = (Int128)existingQuantityMilli + receivedQuantityMilli;

        return MoneyMath.RoundDivide(numerator, denominator);
    }

    /// <summary>
    /// Monetary value in paisa of an inventory quantity at the given average cost rate.
    /// </summary>
    public static long ValuePaisa(long quantityMilli, long averageMicroPaisa)
    {
        if (quantityMilli < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantityMilli), "Quantity cannot be negative.");
        }

        if (averageMicroPaisa < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(averageMicroPaisa), "Average cost cannot be negative.");
        }

        return MoneyMath.RoundDivide((Int128)quantityMilli * averageMicroPaisa, ValueDivisor);
    }

    /// <summary>
    /// The average cost after an issue at the current average. It is unchanged until stock reaches
    /// zero, at which point it resets to zero so the next receipt establishes a fresh average.
    /// </summary>
    public static long AverageAfterIssue(long existingQuantityMilli, long existingAverageMicroPaisa, long issuedQuantityMilli)
    {
        if (existingQuantityMilli < 0 || existingAverageMicroPaisa < 0 || issuedQuantityMilli <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(issuedQuantityMilli), "Issue quantity must be positive and balances non-negative.");
        }

        if (issuedQuantityMilli > existingQuantityMilli)
        {
            throw new InvalidOperationException("Cannot issue more stock than the quantity on hand.");
        }

        return issuedQuantityMilli == existingQuantityMilli ? 0 : existingAverageMicroPaisa;
    }
}
