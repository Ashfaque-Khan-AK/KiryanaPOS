namespace KiryanaPOS.Contracts.Catalog;

public sealed record StockAdjustmentLineRequest(Guid ProductId, long QuantityMilli, long? UnitCostPaisa = null, string? Notes = null);
public sealed record CreateStockAdjustmentRequest(string AdjustmentType, string Reason, IReadOnlyList<StockAdjustmentLineRequest> Items, string? Notes = null);
public sealed record StockAdjustmentResultDto(Guid Id, string DocumentNumber, string AdjustmentType, DateTimeOffset PostedAtUtc, int ItemCount, long TotalCostPaisa);
public sealed record StockMovementDto(Guid Id, Guid ProductId, string ProductName, string MovementType, long QuantityInMilli, long QuantityOutMilli, long BalanceAfterMilli, long TotalCostPaisa, DateTimeOffset OccurredAtUtc, string? SourceDocumentNumber);
public sealed record StockCountLineRequest(Guid ProductId, long CountedQuantityMilli, string? Notes = null);
public sealed record CreateStockCountRequest(string Description, IReadOnlyList<StockCountLineRequest> Items);
public sealed record StockCountResultDto(Guid Id, string DocumentNumber, string Status, int ItemCount, int VarianceCount, long GainValuePaisa, long LossValuePaisa);

public sealed record StockTransferLineRequest(Guid ProductId, long QuantityMilli, string? Notes = null);
public sealed record CreateStockTransferRequest(Guid ToBranchId, IReadOnlyList<StockTransferLineRequest> Items, string? Notes = null, Guid? FromBranchId = null);
public sealed record StockTransferItemDto(Guid Id, Guid ProductId, string ProductName, string UnitName, long QuantityMilli, long UnitCostMicroPaisa, long TotalCostPaisa, string? Notes);
public sealed record StockTransferDto(Guid Id, string DocumentNumber, Guid FromBranchId, string FromBranchName, Guid ToBranchId, string ToBranchName, DateTimeOffset TransferDateUtc, string Status, DateTimeOffset? DispatchedAtUtc, DateTimeOffset? ReceivedAtUtc, string? Notes, IReadOnlyList<StockTransferItemDto> Items);
public sealed record StockTransferResultDto(Guid Id, string DocumentNumber, string Status, Guid FromBranchId, Guid ToBranchId, long TotalCostPaisa, DateTimeOffset? DispatchedAtUtc, DateTimeOffset? ReceivedAtUtc);
public sealed record BranchOptionDto(Guid Id, string Code, string Name, bool IsHeadOffice);
