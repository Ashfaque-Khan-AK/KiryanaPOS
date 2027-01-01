namespace KiryanaPOS.Contracts.Catalog;

public sealed record StockAdjustmentLineRequest(
    Guid ProductId,
    long QuantityMilli,
    long? UnitCostPaisa = null,
    string? Notes = null,
    Guid? ProductBatchId = null,
    string? BatchNumber = null,
    DateOnly? ManufacturingDate = null,
    DateOnly? ExpiryDate = null);
public sealed record CreateStockAdjustmentRequest(string AdjustmentType, string Reason, IReadOnlyList<StockAdjustmentLineRequest> Items, string? Notes = null);
public sealed record StockAdjustmentResultDto(Guid Id, string DocumentNumber, string AdjustmentType, DateTimeOffset PostedAtUtc, int ItemCount, long TotalCostPaisa);
public sealed record StockMovementDto(Guid Id, Guid ProductId, string ProductName, string MovementType, long QuantityInMilli, long QuantityOutMilli, long BalanceAfterMilli, long TotalCostPaisa, DateTimeOffset OccurredAtUtc, string? SourceDocumentNumber, Guid? ProductBatchId = null, string? BatchNumber = null);
public sealed record StockCountLineRequest(Guid ProductId, long CountedQuantityMilli, string? Notes = null, Guid? ProductBatchId = null);
public sealed record CreateStockCountRequest(string Description, IReadOnlyList<StockCountLineRequest> Items);
public sealed record StockCountResultDto(Guid Id, string DocumentNumber, string Status, int ItemCount, int VarianceCount, long GainValuePaisa, long LossValuePaisa);

public sealed record ProductBatchDto(
    Guid Id,
    Guid BranchId,
    Guid ProductId,
    string ProductName,
    string BatchNumber,
    DateOnly? ManufacturingDate,
    DateOnly? ExpiryDate,
    long ReceivedQuantityMilli,
    long RemainingQuantityMilli,
    bool IsActive,
    bool IsExpired);
public sealed record StockTransferLineRequest(Guid ProductId, long QuantityMilli, string? Notes = null, Guid? ProductBatchId = null);
public sealed record CreateStockTransferRequest(Guid ToBranchId, IReadOnlyList<StockTransferLineRequest> Items, string? Notes = null, Guid? FromBranchId = null);
public sealed record StockTransferItemDto(Guid Id, Guid ProductId, string ProductName, string UnitName, long QuantityMilli, long UnitCostMicroPaisa, long TotalCostPaisa, string? Notes, Guid? ProductBatchId = null, string? BatchNumber = null, DateOnly? ExpiryDate = null, long ReceivedQuantityMilli = 0, long RemainingQuantityMilli = 0);
public sealed record StockTransferDto(Guid Id, string DocumentNumber, Guid FromBranchId, string FromBranchName, Guid ToBranchId, string ToBranchName, DateTimeOffset TransferDateUtc, string Status, DateTimeOffset? DispatchedAtUtc, DateTimeOffset? ReceivedAtUtc, string? Notes, IReadOnlyList<StockTransferItemDto> Items);
public sealed record ReceiveStockTransferLineRequest(Guid StockTransferItemId, long QuantityMilli);
public sealed record ReceiveStockTransferRequest(IReadOnlyList<ReceiveStockTransferLineRequest> Items);
public sealed record StockTransferResultDto(Guid Id, string DocumentNumber, string Status, Guid FromBranchId, Guid ToBranchId, long TotalCostPaisa, DateTimeOffset? DispatchedAtUtc, DateTimeOffset? ReceivedAtUtc);
public sealed record BranchOptionDto(Guid Id, string Code, string Name, bool IsHeadOffice);
public sealed record InventoryBatchReportDto(IReadOnlyList<ProductBatchDto> ExpiringBatches, IReadOnlyList<ProductBatchDto> ExpiredBatches, IReadOnlyList<ProductBatchDto> AllBatches);
