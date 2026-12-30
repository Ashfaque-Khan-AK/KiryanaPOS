namespace KiryanaPOS.Contracts.Sales;

public sealed record SaleLineRequest(
    Guid ProductId,
    Guid? ProductUnitId,
    long QuantityMilli,
    long? UnitPricePaisa,
    long LineDiscountPaisa);

public sealed record TenderRequest(
    Guid PaymentMethodId,
    long AmountPaisa,
    long? TenderedAmountPaisa,
    string? ReferenceNumber);

public sealed record CreateSaleRequest(
    Guid? CustomerId,
    IReadOnlyList<SaleLineRequest> Items,
    long InvoiceDiscountPaisa,
    IReadOnlyList<TenderRequest> Payments,
    string? Notes);

public sealed record SaleListItemDto(
    Guid Id,
    string DocumentNumber,
    DateTimeOffset SaleDateUtc,
    string? CustomerName,
    long GrandTotalPaisa,
    long PaidTotalPaisa,
    long CreditPaisa,
    string Status,
    int ItemCount);

public sealed record PaymentDetailDto(
    Guid Id,
    string DocumentNumber,
    string Purpose,
    string MethodName,
    bool IsCashDrawer,
    long AmountPaisa,
    long? TenderedAmountPaisa,
    string? ReferenceNumber,
    DateTimeOffset PaidAtUtc);

public sealed record SaleDetailItemDto(
    Guid Id,
    int LineNumber,
    Guid ProductId,
    string ProductName,
    string UnitName,
    long QuantityMilli,
    long UnitPricePaisa,
    long LineDiscountPaisa,
    long NetAmountPaisa,
    long TaxPaisa,
    long LineTotalPaisa,
    long ReturnedQuantityMilli,
    long ReturnableQuantityMilli,
    long UnitCostMicroPaisa,
    long CostOfGoodsSoldPaisa);

public sealed record SaleDetailDto(
    Guid Id,
    string DocumentNumber,
    DateTimeOffset SaleDateUtc,
    Guid? CustomerId,
    string? CustomerName,
    string? CustomerPhone,
    string Status,
    long SubtotalPaisa,
    long LineDiscountTotalPaisa,
    long InvoiceDiscountPaisa,
    long TaxTotalPaisa,
    long GrandTotalPaisa,
    long PaidTotalPaisa,
    long AdvanceAppliedPaisa,
    long CreditPaisa,
    long ChangePaisa,
    long CostOfGoodsSoldPaisa,
    string? Notes,
    string SoldByName,
    IReadOnlyList<SaleDetailItemDto> Items,
    IReadOnlyList<PaymentDetailDto> Payments);

public sealed record SaleReturnLineRequest(
    Guid SaleItemId,
    long QuantityMilli,
    bool RestockInventory = true);

public sealed record CreateSaleReturnRequest(
    Guid SaleId,
    IReadOnlyList<SaleReturnLineRequest> Items,
    string? Reason,
    Guid? RefundMethodId,
    string? RefundReferenceNumber,
    string? Notes);

public sealed record SaleReturnResultDto(
    Guid Id,
    string DocumentNumber,
    string OriginalSaleNumber,
    long GrandTotalPaisa,
    long RefundedPaisa,
    long CreditPaisa,
    long InventoryCostRestoredPaisa,
    string? CustomerName,
    DateTimeOffset ReturnDateUtc);
