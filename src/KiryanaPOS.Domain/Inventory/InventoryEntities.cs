using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.Inventory;

/// <summary>
/// Fast current-stock projection per branch and product. It is never edited directly by clients:
/// every change is made in the same transaction as an immutable StockMovement.
/// QuantityMilli = units × 1000. AverageCostMicroPaisa = micro-paisa per one base unit.
/// </summary>
public sealed class StockBalance : Entity
{
    public Guid BranchId { get; set; }
    public Guid ProductId { get; set; }
    public long QuantityMilli { get; set; }
    public long AverageCostMicroPaisa { get; set; }
    public long ReorderLevelMilli { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public long RowVersion { get; set; } = 1;
}

/// <summary>
/// Immutable perpetual-inventory ledger. Each row records either a receipt or an issue, never both.
/// Corrections are made with an opposite movement that references ReversalOfMovementId.
/// </summary>
public sealed class StockMovement : Entity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public StockMovementType MovementType { get; set; }
    public long QuantityInMilli { get; set; }
    public long QuantityOutMilli { get; set; }
    public long UnitCostMicroPaisa { get; set; }
    public long TotalCostPaisa { get; set; }
    public long BalanceAfterMilli { get; set; }
    public DocumentType SourceDocumentType { get; set; }
    public Guid? SourceDocumentId { get; set; }
    public string? SourceDocumentNumber { get; set; }
    public Guid? SourceLineId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? CreatedByUserId { get; set; }
    public Guid? ReversalOfMovementId { get; set; }
}

/// <summary>Header for opening stock, manual adjustments, damage and expiry write-offs.</summary>
public sealed class StockAdjustment : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public AdjustmentType AdjustmentType { get; set; }
    public DateTimeOffset AdjustmentDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Reason { get; set; } = string.Empty;
    public AdjustmentStatus Status { get; set; } = AdjustmentStatus.Draft;
    public DateTimeOffset? PostedAtUtc { get; set; }
    public Guid? PostedByUserId { get; set; }
    public Guid? ReversalOfAdjustmentId { get; set; }
    public string? Notes { get; set; }
}

public sealed class StockAdjustmentItem : AuditableEntity
{
    public Guid StockAdjustmentId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public long QuantityMilli { get; set; }
    public long UnitCostMicroPaisa { get; set; }
    public long TotalCostPaisa { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Physical stock count. Posting creates a linked StockAdjustment for variances.</summary>
public sealed class StockCount : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public DateTimeOffset CountDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Description { get; set; }
    public StockCountStatus Status { get; set; } = StockCountStatus.Draft;
    public DateTimeOffset? PostedAtUtc { get; set; }
    public Guid? PostedByUserId { get; set; }
    public Guid? StockAdjustmentId { get; set; }
}

public sealed class StockCountItem : AuditableEntity
{
    public Guid StockCountId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public long SystemQuantityMilli { get; set; }
    public long? CountedQuantityMilli { get; set; }
    public long? VarianceQuantityMilli { get; set; }
    public long UnitCostMicroPaisa { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? CountedAtUtc { get; set; }
    public Guid? CountedByUserId { get; set; }
}

/// <summary>Stock transfer between two branches. Dispatch removes stock at source; receipt adds it at destination.</summary>
public sealed class StockTransfer : AuditableEntity
{
    public Guid StoreId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid FromBranchId { get; set; }
    public Guid ToBranchId { get; set; }
    public DateTimeOffset TransferDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public TransferStatus Status { get; set; } = TransferStatus.Draft;
    public DateTimeOffset? DispatchedAtUtc { get; set; }
    public Guid? DispatchedByUserId { get; set; }
    public DateTimeOffset? ReceivedAtUtc { get; set; }
    public Guid? ReceivedByUserId { get; set; }
    public string? Notes { get; set; }
}

public sealed class StockTransferItem : AuditableEntity
{
    public Guid StockTransferId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? ProductBatchId { get; set; }
    public long QuantityMilli { get; set; }
    public long UnitCostMicroPaisa { get; set; }
    public long TotalCostPaisa { get; set; }
    public string? Notes { get; set; }
}
