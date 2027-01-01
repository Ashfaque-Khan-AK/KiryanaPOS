using KiryanaPOS.Contracts.Sales;

namespace KiryanaPOS.Contracts.Purchasing;

public sealed record PurchaseLineRequest(
    Guid ProductId,
    Guid? ProductUnitId,
    long QuantityMilli,
    long UnitCostPaisa,
    long LineDiscountPaisa,
    string? BatchNumber = null,
    DateOnly? ExpiryDate = null,
    DateOnly? ManufacturingDate = null);

public sealed record CreatePurchaseRequest(
    Guid SupplierId,
    string? SupplierInvoiceNumber,
    IReadOnlyList<PurchaseLineRequest> Items,
    long InvoiceDiscountPaisa,
    IReadOnlyList<TenderRequest> Payments,
    string? Notes);

public sealed record PurchaseListItemDto(
    Guid Id,
    string DocumentNumber,
    string? SupplierInvoiceNumber,
    DateTimeOffset PurchaseDateUtc,
    string SupplierName,
    long GrandTotalPaisa,
    long PaidTotalPaisa,
    long CreditPaisa,
    string Status,
    int ItemCount);

public sealed record PurchaseDetailItemDto(
    Guid Id,
    int LineNumber,
    Guid ProductId,
    string ProductName,
    string UnitName,
    long QuantityMilli,
    long UnitCostPaisa,
    long LineDiscountPaisa,
    long NetCostPaisa,
    long TaxPaisa,
    long LineTotalPaisa,
    long BaseUnitCostMicroPaisa,
    long ReturnedQuantityMilli = 0,
    long ReturnableQuantityMilli = 0);

public sealed record PurchaseDetailDto(
    Guid Id,
    string DocumentNumber,
    string? SupplierInvoiceNumber,
    DateTimeOffset PurchaseDateUtc,
    Guid SupplierId,
    string SupplierName,
    string Status,
    long GrossTotalPaisa,
    long LineDiscountTotalPaisa,
    long InvoiceDiscountPaisa,
    long TaxTotalPaisa,
    long GrandTotalPaisa,
    long PaidTotalPaisa,
    long AdvanceAppliedPaisa,
    long CreditPaisa,
    string? Notes,
    IReadOnlyList<PurchaseDetailItemDto> Items,
    IReadOnlyList<PaymentDetailDto> Payments);

public sealed record PurchaseReturnLineRequest(Guid PurchaseItemId, long QuantityMilli);
public sealed record CreatePurchaseReturnRequest(Guid PurchaseId, IReadOnlyList<PurchaseReturnLineRequest> Items,
    string? Reason, string? Notes, Guid? RefundMethodId = null, long? RefundAmountPaisa = null,
    string? RefundReferenceNumber = null, long? NegotiatedCreditPaisa = null);
public sealed record PurchaseReturnResultDto(Guid Id, string DocumentNumber, string OriginalPurchaseNumber,
    long GrandTotalPaisa, long CreditPaisa, long InventoryValueRemovedPaisa, long PurchasePriceVariancePaisa,
    string SupplierName, DateTimeOffset ReturnDateUtc, long RefundReceivedPaisa = 0);

public sealed record ReversePurchaseReturnRequest(string? Reason = null, string? Notes = null);

public sealed record PurchaseReturnListItemDto(
    Guid Id,
    string DocumentNumber,
    Guid OriginalPurchaseId,
    string OriginalPurchaseNumber,
    string SupplierName,
    DateTimeOffset ReturnDateUtc,
    long GrandTotalPaisa,
    long RefundReceivedPaisa,
    long CreditPaisa,
    string Status,
    bool IsReversal);
