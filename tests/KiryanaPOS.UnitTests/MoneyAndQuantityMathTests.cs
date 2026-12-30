using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.UnitTests;

public sealed class MoneyAndQuantityMathTests
{
    [Theory]
    [InlineData(1_500, 12_000, 18_000)]     // 1.5 kg at Rs 120/kg
    [InlineData(333, 100, 33)]              // 0.333 * 100 paisa = 33.3 -> 33
    [InlineData(335, 100, 34)]              // 0.335 * 100 paisa = 33.5 -> 34 (half away from zero)
    [InlineData(2_500, 199, 498)]           // 2.5 * 199 = 497.5 -> 498
    [InlineData(0, 50_000, 0)]
    [InlineData(1_000, 0, 0)]
    public void Line_amount_uses_exact_integer_rounding(long quantityMilli, long unitPricePaisa, long expectedPaisa)
    {
        Assert.Equal(expectedPaisa, MoneyMath.LineAmount(quantityMilli, unitPricePaisa));
    }

    [Theory]
    [InlineData(9_500, 1_700, 1_615)]       // 17% of 9500
    [InlineData(333, 100, 3)]               // 1% of 333 = 3.33 -> 3
    [InlineData(350, 100, 4)]               // 1% of 350 = 3.5 -> 4
    [InlineData(1, 5_000, 1)]               // 50% of 1 paisa = 0.5 -> 1
    [InlineData(1, 4_999, 0)]               // 49.99% of 1 paisa = 0.4999 -> 0
    [InlineData(12_345, 0, 0)]
    public void Tax_amount_uses_basis_points_and_rounds_half_away_from_zero(
        long netAmountPaisa,
        int rateBasisPoints,
        long expectedPaisa)
    {
        Assert.Equal(expectedPaisa, MoneyMath.TaxAmount(netAmountPaisa, rateBasisPoints));
    }

    [Fact]
    public void Round_divide_handles_negative_values_and_rejects_zero_denominator()
    {
        Assert.Equal(3, MoneyMath.RoundDivide(5, 2));
        Assert.Equal(2, MoneyMath.RoundDivide(4, 2));
        Assert.Equal(-3, MoneyMath.RoundDivide(-5, 2));
        Assert.Equal(-2, MoneyMath.RoundDivide(-4, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMath.RoundDivide(1, 0));
    }

    [Fact]
    public void Prorate_allocates_document_amounts_by_quantity()
    {
        Assert.Equal(3_164, MoneyMath.Prorate(9_500, 333, 1_000));
        Assert.Equal(9_500, MoneyMath.Prorate(9_500, 1_000, 1_000));
        Assert.Equal(0, MoneyMath.Prorate(9_500, 0, 1_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMath.Prorate(9_500, 1_001, 1_000));
    }

    [Fact]
    public void Inputs_outside_the_documented_ranges_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMath.LineAmount(-1, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMath.LineAmount(1_000, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMath.TaxAmount(1_000, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MoneyMath.TaxAmount(1_000, 10_001));
    }

    [Theory]
    [InlineData(2_500, 12, 1, 30_000)]      // 1 dozen = 12 pieces, 2.5 dozen = 30 pieces
    [InlineData(1_000, 1, 1, 1_000)]        // base unit
    [InlineData(500_000, 1, 1_000, 500)]    // 500 g (500,000 milli-gram) = 500 milli-kg (0.5 kg)
    [InlineData(1_000, 1, 3, 333)]          // non-terminating factor rounds at 3 decimals
    [InlineData(1_500, 1, 3, 500)]
    [InlineData(0, 12, 1, 0)]
    public void Quantity_conversion_is_exact_rational_integer_math(
        long quantityMilli,
        long numerator,
        long denominator,
        long expectedBaseMilli)
    {
        Assert.Equal(expectedBaseMilli, QuantityMath.ToBaseQuantityMilli(quantityMilli, numerator, denominator));
    }

    [Fact]
    public void Quantity_conversion_rejects_negative_quantities_and_invalid_factors()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QuantityMath.ToBaseQuantityMilli(-1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuantityMath.ToBaseQuantityMilli(1_000, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuantityMath.ToBaseQuantityMilli(1_000, 1, 0));
    }

    [Theory]
    [InlineData(10_000, 20_000, 500)] // Rs 100 at Rs 200/kg = 0.5 kg
    [InlineData(5_000, 20_000, 250)]  // Rs 50 at Rs 200/kg = 0.25 kg
    [InlineData(1, 3, 333)]           // precision is rounded to a milli-unit
    public void Entered_amount_converts_to_quantity_with_integer_rounding(long amountPaisa, long unitPricePaisa, long expectedMilli) =>
        Assert.Equal(expectedMilli, QuantityMath.ToQuantityMilliFromAmount(amountPaisa, unitPricePaisa));

    [Fact]
    public void Amount_to_quantity_rejects_negative_amount_and_zero_price()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => QuantityMath.ToQuantityMilliFromAmount(-1, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuantityMath.ToQuantityMilliFromAmount(100, 0));
    }
}
