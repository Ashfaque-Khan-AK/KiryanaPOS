using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.Sales;

/// <summary>
/// A posted sales invoice. Completed invoices are corrected with SaleReturns and compensating
/// records, never updated in place or deleted.
/// GrandTotal = PaidTotal + AdvanceApplied + Credit.
/// </summary>
public sealed class Sale : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public Guid? CashSessionId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public Guid SoldByUserId { get; set; }
    public DateTimeOffset SaleDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public SaleStatus Status { get; set; } = SaleStatus.Posted;

    /// <summary>Sum of line gross amounts (quantity × unit price).</summary>
    public long SubtotalPaisa { get; set; }

    public long LineDiscountTotalPaisa { get; set; }
    public long InvoiceDiscountPaisa { get; set; }
    public long TaxTotalPaisa { get; set; }
    public long GrandTotalPaisa { get; set; }

    /// <summary>External tender applied through the Payments table (cash, card, wallet, bank).</summary>
    public long PaidTotalPaisa { get; set; }

    /// <summary>Customer credit balance consumed by this invoice; not an external payment.</summary>
    public long AdvanceAppliedPaisa { get; set; }

    /// <summary>Amount added to the customer's receivable balance (Udhar).</summary>
    public long CreditPaisa { get; set; }

    /// <summary>Cash returned to the customer when the tendered amount exceeded the amount due.</summary>
    public long ChangePaisa { get; set; }

    public long CostOfGoodsSoldPaisa { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Immutable invoice line with product, unit, price and cost snapshots for reprint accuracy.</summary>
public sealed class SaleItem : Entity
{
    public Guid SaleId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }
    public Guid ProductUnitId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string UnitNameSnapshot { get; set; } = string.Empty;
    public string? BarcodeSnapshot { get; set; }
    public long ConversionNumerator { get; set; } = 1;
    public long ConversionDenominator { get; set; } = 1;
    public long QuantityMilli { get; set; }
    public long BaseQuantityMilli { get; set; }
    public long UnitPricePaisa { get; set; }
    public long GrossAmountPaisa { get; set; }
    public long LineDiscountPaisa { get; set; }
    public long NetAmountPaisa { get; set; }
    public long InvoiceDiscountSharePaisa { get; set; }
    public long NetRevenuePaisa { get; set; }
    public int TaxRateBasisPoints { get; set; }
    public long TaxPaisa { get; set; }
    public long LineTotalPaisa { get; set; }
    public long UnitCostMicroPaisa { get; set; }
    public long CostOfGoodsSoldPaisa { get; set; }
}

/// <summary>
/// Header for a sales return / credit note. GrandTotal = Refunded + Credit.
/// Inventory and accounting effects are posted only for a Posted return.
/// </summary>
public sealed class SaleReturn : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid OriginalSaleId { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? CashSessionId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public Guid ProcessedByUserId { get; set; }
    public DateTimeOffset ReturnDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Reason { get; set; }
    public long SubtotalPaisa { get; set; }
    public long TaxTotalPaisa { get; set; }
    public long GrandTotalPaisa { get; set; }

    /// <summary>Refunded through external Payments rows (cash, card, wallet, bank).</summary>
    public long RefundedPaisa { get; set; }

    /// <summary>Net amount credited to the customer's account/advance.</summary>
    public long CreditPaisa { get; set; }

    /// <summary>Original cost of returned units that were put back into sellable stock.</summary>
    public long InventoryCostRestoredPaisa { get; set; }

    public ReturnStatus Status { get; set; } = ReturnStatus.Posted;
    public Guid? ReversalOfSaleReturnId { get; set; }
    public string? Notes { get; set; }
}

/// <summary>
/// Returned line linked to the original invoice line. Quantities across all returns for a
/// SaleItem may never exceed the originally sold quantity.
/// </summary>
public sealed class SaleReturnItem : Entity
{
    public Guid SaleReturnId { get; set; }
    public int LineNumber { get; set; }
    public Guid SaleItemId { get; set; }
    public Guid ProductId { get; set; }
    public Guid ProductUnitId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string UnitNameSnapshot { get; set; } = string.Empty;
    public long QuantityMilli { get; set; }
    public long BaseQuantityMilli { get; set; }
    public long UnitPricePaisa { get; set; }
    public long GrossAmountPaisa { get; set; }
    public long LineDiscountPaisa { get; set; }
    public long NetAmountPaisa { get; set; }
    public long InvoiceDiscountSharePaisa { get; set; }
    public long NetRevenuePaisa { get; set; }
    public int TaxRateBasisPoints { get; set; }
    public long TaxPaisa { get; set; }
    public long LineTotalPaisa { get; set; }
    public bool RestockInventory { get; set; } = true;
    public long UnitCostMicroPaisa { get; set; }
    public long InventoryCostRestoredPaisa { get; set; }
}

/// <summary>A parked cart. It has no inventory or accounting effect until it becomes a Sale.</summary>
public sealed class HeldSale : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string HoldNumber { get; set; } = string.Empty;
    public Guid? CustomerId { get; set; }
    public Guid? CashSessionId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public Guid HeldByUserId { get; set; }
    public DateTimeOffset HeldAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public HeldSaleStatus Status { get; set; } = HeldSaleStatus.Held;
    public long SubtotalPaisa { get; set; }
    public long DiscountPaisa { get; set; }
    public long TaxPaisa { get; set; }
    public long GrandTotalPaisa { get; set; }
    public string? Notes { get; set; }
}

public sealed class HeldSaleItem : AuditableEntity
{
    public Guid HeldSaleId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }
    public Guid ProductUnitId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string UnitNameSnapshot { get; set; } = string.Empty;
    public long QuantityMilli { get; set; }
    public long BaseQuantityMilli { get; set; }
    public long UnitPricePaisa { get; set; }
    public long DiscountPaisa { get; set; }
    public int TaxRateBasisPoints { get; set; }
    public long TaxPaisa { get; set; }
    public long LineTotalPaisa { get; set; }
    public string? Notes { get; set; }
}
