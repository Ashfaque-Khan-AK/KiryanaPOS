using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.Purchasing;

/// <summary>
/// A posted supplier purchase (goods received). GrandTotal = GrossTotal - LineDiscountTotal
/// - InvoiceDiscount + TaxTotal, and GrandTotal = PaidTotal + AdvanceApplied + Credit.
/// Posted purchases are corrected with purchase returns and compensating records.
/// </summary>
public sealed class Purchase : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid SupplierId { get; set; }
    public string? SupplierInvoiceNumber { get; set; }
    public DateTimeOffset PurchaseDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReceivedAtUtc { get; set; }
    public PurchaseStatus Status { get; set; } = PurchaseStatus.Posted;
    public long GrossTotalPaisa { get; set; }
    public long LineDiscountTotalPaisa { get; set; }
    public long InvoiceDiscountPaisa { get; set; }
    public long TaxTotalPaisa { get; set; }
    public long GrandTotalPaisa { get; set; }

    /// <summary>External payments made through the Payments table.</summary>
    public long PaidTotalPaisa { get; set; }

    /// <summary>Supplier credit balance consumed by this purchase.</summary>
    public long AdvanceAppliedPaisa { get; set; }

    /// <summary>Amount added to the supplier payable balance.</summary>
    public long CreditPaisa { get; set; }

    public string? Notes { get; set; }
}

/// <summary>Immutable purchase line. BaseUnitCostMicroPaisa is the carrying cost per base unit including non-recoverable tax.</summary>
public sealed class PurchaseItem : Entity
{
    public Guid PurchaseId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }
    public Guid ProductUnitId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string UnitNameSnapshot { get; set; } = string.Empty;
    public long ConversionNumerator { get; set; } = 1;
    public long ConversionDenominator { get; set; } = 1;
    public long QuantityMilli { get; set; }
    public long BaseQuantityMilli { get; set; }
    public long UnitCostPaisa { get; set; }
    public long GrossCostPaisa { get; set; }
    public long LineDiscountPaisa { get; set; }
    public long NetCostPaisa { get; set; }
    public int TaxRateBasisPoints { get; set; }
    public long TaxPaisa { get; set; }
    public long LineTotalPaisa { get; set; }
    public long BaseUnitCostMicroPaisa { get; set; }
}

/// <summary>
/// Return of goods to a supplier (debit note). GrandTotal = RefundReceived + Credit.
/// InventoryValueRemovedPaisa is valued at the current weighted-average cost; the difference from
/// the supplier credit (GrandTotal) is PurchasePriceVariancePaisa.
/// </summary>
public sealed class PurchaseReturn : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid OriginalPurchaseId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid? CashSessionId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public Guid ProcessedByUserId { get; set; }
    public DateTimeOffset ReturnDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Reason { get; set; }

    /// <summary>Sum of return-line net cost after line discounts and before tax.</summary>
    public long SubtotalPaisa { get; set; }

    public long TaxTotalPaisa { get; set; }
    public long GrandTotalPaisa { get; set; }

    /// <summary>Refunds received from the supplier through external Payments rows.</summary>
    public long RefundReceivedPaisa { get; set; }

    /// <summary>Net amount debited to the supplier account/payable.</summary>
    public long CreditPaisa { get; set; }

    /// <summary>Inventory value removed at the current weighted-average cost.</summary>
    public long InventoryValueRemovedPaisa { get; set; }

    /// <summary>GrandTotal - InventoryValueRemoved; positive means a credit to the variance account.</summary>
    public long PurchasePriceVariancePaisa { get; set; }

    public ReturnStatus Status { get; set; } = ReturnStatus.Posted;
    public Guid? ReversalOfPurchaseReturnId { get; set; }
    public string? Notes { get; set; }
}

public sealed class PurchaseReturnItem : Entity
{
    public Guid PurchaseReturnId { get; set; }
    public int LineNumber { get; set; }
    public Guid PurchaseItemId { get; set; }
    public Guid ProductId { get; set; }
    public Guid ProductUnitId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string UnitNameSnapshot { get; set; } = string.Empty;
    public long QuantityMilli { get; set; }
    public long BaseQuantityMilli { get; set; }
    public long UnitCostPaisa { get; set; }
    public long GrossCostPaisa { get; set; }
    public long LineDiscountPaisa { get; set; }
    public long NetCostPaisa { get; set; }
    public int TaxRateBasisPoints { get; set; }
    public long TaxPaisa { get; set; }
    public long LineTotalPaisa { get; set; }

    /// <summary>Current weighted-average cost at return time, used to credit inventory.</summary>
    public long InventoryUnitCostMicroPaisa { get; set; }

    public long InventoryValueRemovedPaisa { get; set; }
}
