using KiryanaPOS.Application.Common;
using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Application.Sales;

public sealed record SaleCalculationLine(
    long QuantityMilli,
    long UnitPricePaisa,
    long LineDiscountPaisa,
    int TaxRateBasisPoints);

public sealed record CalculatedSaleLine(
    long GrossAmountPaisa,
    long LineDiscountPaisa,
    long NetAmountPaisa,
    long TaxPaisa,
    long LineTotalPaisa,
    long InvoiceDiscountSharePaisa,
    long NetRevenuePaisa);

public sealed record SaleCalculation(
    IReadOnlyList<CalculatedSaleLine> Lines,
    long SubtotalPaisa,
    long LineDiscountTotalPaisa,
    long InvoiceDiscountPaisa,
    long TaxTotalPaisa,
    long GrandTotalPaisa,
    long NetRevenuePaisa);

/// <summary>
/// Pure sale-pricing math. Prices are tax-exclusive (documented default decision): tax is
/// calculated per line on the discounted line net, and the invoice discount reduces revenue
/// without recomputing tax, matching BUSINESS_RULES.md sections 2 and 5.
/// </summary>
public static class SaleCalculator
{
    public static SaleCalculation Calculate(IReadOnlyList<SaleCalculationLine> lines, long invoiceDiscountPaisa)
    {
        try
        {
            return CalculateCore(lines, invoiceDiscountPaisa);
        }
        catch (OverflowException)
        {
            throw AppException.Validation("amount_invalid", "The sale amount is too large to process.");
        }
    }

    private static SaleCalculation CalculateCore(IReadOnlyList<SaleCalculationLine> lines, long invoiceDiscountPaisa)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count == 0)
        {
            throw AppException.Validation("empty_cart", "A sale must contain at least one line.");
        }

        if (invoiceDiscountPaisa < 0)
        {
            throw AppException.Validation("discount_invalid", "Invoice discount cannot be negative.");
        }

        var computed = new List<CalculatedSaleLine>(lines.Count);
        long subtotal = 0;
        long lineDiscountTotal = 0;
        long taxTotal = 0;

        foreach (var line in lines)
        {
            if (line.QuantityMilli <= 0)
            {
                throw AppException.Validation("quantity_invalid", "Every sale line must have a positive quantity.");
            }

            if (line.UnitPricePaisa < 0)
            {
                throw AppException.Validation("price_invalid", "Sale price cannot be negative.");
            }

            if (line.TaxRateBasisPoints is < 0 or > 10_000)
            {
                throw AppException.Validation("tax_rate_invalid", "Tax rate must be between 0 and 10000 basis points.");
            }

            var gross = MoneyMath.LineAmount(line.QuantityMilli, line.UnitPricePaisa);
            if (line.LineDiscountPaisa < 0 || line.LineDiscountPaisa > gross)
            {
                throw AppException.Validation("discount_invalid", "Line discount cannot exceed the line gross amount.");
            }

            var net = checked(gross - line.LineDiscountPaisa);
            var tax = MoneyMath.TaxAmount(net, line.TaxRateBasisPoints);
            var lineTotal = checked(net + tax);

            subtotal = checked(subtotal + gross);
            lineDiscountTotal = checked(lineDiscountTotal + line.LineDiscountPaisa);
            taxTotal = checked(taxTotal + tax);

            computed.Add(new CalculatedSaleLine(gross, line.LineDiscountPaisa, net, tax, lineTotal, 0, 0));
        }

        var netBeforeInvoiceDiscount = checked(subtotal - lineDiscountTotal);
        if (invoiceDiscountPaisa > netBeforeInvoiceDiscount)
        {
            throw AppException.Validation("discount_invalid", "Invoice discount cannot exceed the discounted subtotal.");
        }

        var shares = DiscountAllocator.Allocate(
            invoiceDiscountPaisa,
            computed.Select(line => line.NetAmountPaisa).ToArray());

        long netRevenue = 0;
        for (var i = 0; i < computed.Count; i++)
        {
            var line = computed[i];
            var lineRevenue = checked(line.NetAmountPaisa - shares[i]);
            netRevenue = checked(netRevenue + lineRevenue);
            computed[i] = line with { InvoiceDiscountSharePaisa = shares[i], NetRevenuePaisa = lineRevenue };
        }

        var grandTotal = checked(subtotal - lineDiscountTotal - invoiceDiscountPaisa + taxTotal);
        if (grandTotal < 0)
        {
            throw AppException.Validation("discount_invalid", "Sale grand total cannot be negative.");
        }

        return new SaleCalculation(
            computed,
            subtotal,
            lineDiscountTotal,
            invoiceDiscountPaisa,
            taxTotal,
            grandTotal,
            netRevenue);
    }
}
