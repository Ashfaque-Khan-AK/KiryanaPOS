using KiryanaPOS.Contracts.Sales;

namespace KiryanaPOS.Contracts.Purchasing;

public sealed record PurchaseLineRequest(
    Guid ProductId,
    Guid? ProductUnitId,
    long QuantityMilli,
    long UnitCostPaisa,
    long LineDiscountPaisa,
    string? BatchNumber = null,
    DateOnly? ExpiryDate = null);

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
    long BaseUnitCostMicroPaisa);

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
