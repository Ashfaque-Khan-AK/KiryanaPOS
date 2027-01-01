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
    string? Notes,
    Guid? HeldSaleId = null,
    Guid? DeviceRegistrationId = null,
    DateTimeOffset? SaleDateUtc = null);

public sealed record CreateHeldSaleRequest(Guid? CustomerId, IReadOnlyList<SaleLineRequest> Items,
    long InvoiceDiscountPaisa, string? Notes, Guid? DeviceRegistrationId = null);

public sealed record HeldSaleListItemDto(Guid Id, string HoldNumber, DateTimeOffset HeldAtUtc, Guid? CustomerId,
    string? CustomerName, long GrandTotalPaisa, string Status, int ItemCount, Guid? DeviceRegistrationId = null);

public sealed record HeldSaleLineDto(Guid ProductId, Guid ProductUnitId, string ProductName, string UnitName,
    long QuantityMilli, long UnitPricePaisa, long LineDiscountPaisa, long TaxPaisa, long LineTotalPaisa);

public sealed record HeldSaleDetailDto(Guid Id, string HoldNumber, Guid? CustomerId, string? Notes, long InvoiceDiscountPaisa,
    long GrandTotalPaisa, string Status, DateTimeOffset HeldAtUtc, IReadOnlyList<HeldSaleLineDto> Items,
    Guid? DeviceRegistrationId = null);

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
    long CostOfGoodsSoldPaisa,
    Guid? ProductBatchId = null,
    string? BatchNumber = null);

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
    IReadOnlyList<PaymentDetailDto> Payments,
    Guid? DeviceRegistrationId = null);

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

public sealed record ReverseSaleRequest(string? Reason, Guid? RefundMethodId, string? RefundReferenceNumber, string? Notes);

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
