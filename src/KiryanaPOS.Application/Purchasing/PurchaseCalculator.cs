using KiryanaPOS.Application.Common;
using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Application.Purchasing;

public sealed record PurchaseCalculationLine(
    long QuantityMilli,
    long UnitCostPaisa,
    long LineDiscountPaisa,
    int TaxRateBasisPoints);

public sealed record CalculatedPurchaseLine(
    long GrossCostPaisa,
    long LineDiscountPaisa,
    long NetCostPaisa,
    long TaxPaisa,
    long LineTotalPaisa,
    long InvoiceDiscountSharePaisa,
    long CarryingCostPaisa);

public sealed record PurchaseCalculation(
    IReadOnlyList<CalculatedPurchaseLine> Lines,
    long GrossTotalPaisa,
    long LineDiscountTotalPaisa,
    long InvoiceDiscountPaisa,
    long TaxTotalPaisa,
    long GrandTotalPaisa);

/// <summary>
/// Pure purchase-costing math. Purchase tax is capitalized into inventory (documented default
/// decision for the initial release); invoice discounts are allocated across lines by net cost.
/// The sum of line carrying costs equals the purchase grand total exactly.
/// </summary>
public static class PurchaseCalculator
{
    public static PurchaseCalculation Calculate(IReadOnlyList<PurchaseCalculationLine> lines, long invoiceDiscountPaisa)
    {
        try
        {
            return CalculateCore(lines, invoiceDiscountPaisa);
        }
        catch (OverflowException)
        {
            throw AppException.Validation("amount_invalid", "The purchase amount is too large to process.");
        }
    }

    private static PurchaseCalculation CalculateCore(IReadOnlyList<PurchaseCalculationLine> lines, long invoiceDiscountPaisa)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count == 0)
        {
            throw AppException.Validation("empty_purchase", "A purchase must contain at least one line.");
        }

        if (invoiceDiscountPaisa < 0)
        {
            throw AppException.Validation("discount_invalid", "Invoice discount cannot be negative.");
        }

        var computed = new List<CalculatedPurchaseLine>(lines.Count);
        long grossTotal = 0;
        long lineDiscountTotal = 0;
        long taxTotal = 0;

        foreach (var line in lines)
        {
            if (line.QuantityMilli <= 0)
            {
                throw AppException.Validation("quantity_invalid", "Every purchase line must have a positive quantity.");
            }

            if (line.UnitCostPaisa < 0)
            {
                throw AppException.Validation("price_invalid", "Purchase cost cannot be negative.");
            }

            if (line.TaxRateBasisPoints is < 0 or > 10_000)
            {
                throw AppException.Validation("tax_rate_invalid", "Tax rate must be between 0 and 10000 basis points.");
            }

            var gross = MoneyMath.LineAmount(line.QuantityMilli, line.UnitCostPaisa);
            if (line.LineDiscountPaisa < 0 || line.LineDiscountPaisa > gross)
            {
                throw AppException.Validation("discount_invalid", "Line discount cannot exceed the line gross cost.");
            }

            var net = checked(gross - line.LineDiscountPaisa);
            var tax = MoneyMath.TaxAmount(net, line.TaxRateBasisPoints);
            var lineTotal = checked(net + tax);

            grossTotal = checked(grossTotal + gross);
            lineDiscountTotal = checked(lineDiscountTotal + line.LineDiscountPaisa);
            taxTotal = checked(taxTotal + tax);

            computed.Add(new CalculatedPurchaseLine(gross, line.LineDiscountPaisa, net, tax, lineTotal, 0, 0));
        }

        var netBeforeInvoiceDiscount = checked(grossTotal - lineDiscountTotal);
        if (invoiceDiscountPaisa > netBeforeInvoiceDiscount)
        {
            throw AppException.Validation("discount_invalid", "Invoice discount cannot exceed the discounted goods cost.");
        }

        var shares = DiscountAllocator.Allocate(
            invoiceDiscountPaisa,
            computed.Select(line => line.NetCostPaisa).ToArray());

        long carryingTotal = 0;
        for (var i = 0; i < computed.Count; i++)
        {
            var line = computed[i];
            var carrying = checked(line.LineTotalPaisa - shares[i]);
            if (carrying < 0)
            {
                throw AppException.Validation("discount_invalid", "Invoice discount allocation produced a negative carrying cost.");
            }

            carryingTotal = checked(carryingTotal + carrying);
            computed[i] = line with { InvoiceDiscountSharePaisa = shares[i], CarryingCostPaisa = carrying };
        }

        var grandTotal = checked(grossTotal - lineDiscountTotal - invoiceDiscountPaisa + taxTotal);
        if (grandTotal != carryingTotal || grandTotal < 0)
        {
            throw AppException.Validation("discount_invalid", "Purchase totals could not be balanced.");
        }

        return new PurchaseCalculation(
            computed,
            grossTotal,
            lineDiscountTotal,
            invoiceDiscountPaisa,
            taxTotal,
            grandTotal);
    }
}
