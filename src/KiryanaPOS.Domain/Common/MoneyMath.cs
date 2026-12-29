using System.Numerics;

namespace KiryanaPOS.Domain.Common;

/// <summary>
/// Integer-only monetary arithmetic. Amounts are always stored in paisa (1 PKR = 100 paisa).
/// No floating-point or decimal type is used for money anywhere in the system.
/// </summary>
public static class MoneyMath
{
    public const long PaisaPerRupee = 100;
    public const long QuantityScale = 1_000;
    public const long TaxRateScale = 10_000;

    /// <summary>
    /// Divides two integers and rounds half away from zero without using floating point.
    /// </summary>
    public static long RoundDivide(Int128 numerator, Int128 denominator)
    {
        if (denominator <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(denominator), "Denominator must be positive.");
        }

        var negative = numerator < 0;
        var absoluteNumerator = negative ? -numerator : numerator;
        var quotient = absoluteNumerator / denominator;
        var remainder = absoluteNumerator % denominator;

        if (remainder * 2 >= denominator)
        {
            quotient++;
        }

        if (negative)
        {
            quotient = -quotient;
        }

        return checked((long)quotient);
    }

    /// <summary>
    /// Line amount for a quantity expressed in thousandths of a unit and a unit price in paisa.
    /// Example: 1.5 kg at 12,000 paisa/kg = 18,000 paisa.
    /// </summary>
    public static long LineAmount(long quantityMilli, long unitPricePaisa)
    {
        if (quantityMilli < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantityMilli), "Quantity cannot be negative.");
        }

        if (unitPricePaisa < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPricePaisa), "Unit price cannot be negative.");
        }

        return RoundDivide((Int128)quantityMilli * unitPricePaisa, QuantityScale);
    }

    /// <summary>
    /// Tax on a net amount using basis points (1% = 100 bp). Rounded half away from zero.
    /// </summary>
    public static long TaxAmount(long netAmountPaisa, int rateBasisPoints)
    {
        if (netAmountPaisa < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(netAmountPaisa), "Net amount cannot be negative.");
        }

        if (rateBasisPoints is < 0 or > 10_000)
        {
            throw new ArgumentOutOfRangeException(nameof(rateBasisPoints), "Tax rate must be between 0 and 10,000 basis points.");
        }

        return RoundDivide((Int128)netAmountPaisa * rateBasisPoints, TaxRateScale);
    }

    /// <summary>
    /// Allocates a whole-document discount proportionally to a partial quantity.
    /// The caller must assign any rounding remainder to the final line so allocations sum exactly.
    /// </summary>
    public static long Prorate(long totalAmountPaisa, long partQuantityMilli, long wholeQuantityMilli)
    {
        if (totalAmountPaisa < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalAmountPaisa), "Amount cannot be negative.");
        }

        if (partQuantityMilli < 0 || wholeQuantityMilli <= 0 || partQuantityMilli > wholeQuantityMilli)
        {
            throw new ArgumentOutOfRangeException(nameof(partQuantityMilli), "Part quantity must be between zero and the whole quantity.");
        }

        return RoundDivide((Int128)totalAmountPaisa * partQuantityMilli, wholeQuantityMilli);
    }
}
