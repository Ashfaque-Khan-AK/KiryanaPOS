namespace KiryanaPOS.Domain.Common;

/// <summary>
/// Quantities are stored as scaled integers with three decimal places (1 unit = 1000 milli-units).
/// Inventory is always valued in the product's canonical base unit.
/// </summary>
public static class QuantityMath
{
    public const long MilliUnitsPerUnit = 1_000;

    /// <summary>
    /// Converts a quantity expressed in a product unit to the canonical base unit using the
    /// product unit's exact rational conversion factor. Rounds half away from zero if the
    /// conversion does not terminate within three decimal places.
    /// </summary>
    public static long ToBaseQuantityMilli(long quantityMilli, long conversionNumerator, long conversionDenominator)
    {
        if (quantityMilli < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantityMilli), "Quantity cannot be negative.");
        }

        if (conversionNumerator <= 0 || conversionDenominator <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(conversionNumerator), "Conversion factors must be positive.");
        }

        return MoneyMath.RoundDivide((Int128)quantityMilli * conversionNumerator, conversionDenominator);
    }

    /// <summary>Calculates a three-decimal quantity from an entered amount and price per unit.</summary>
    public static long ToQuantityMilliFromAmount(long amountPaisa, long unitPricePaisa)
    {
        if (amountPaisa < 0)
            throw new ArgumentOutOfRangeException(nameof(amountPaisa), "Amount cannot be negative.");
        if (unitPricePaisa <= 0)
            throw new ArgumentOutOfRangeException(nameof(unitPricePaisa), "Unit price must be positive.");
        return MoneyMath.RoundDivide((Int128)amountPaisa * MilliUnitsPerUnit, unitPricePaisa);
    }
}
