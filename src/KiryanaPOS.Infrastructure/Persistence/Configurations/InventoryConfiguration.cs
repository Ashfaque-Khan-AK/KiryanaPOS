using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class InventoryConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<StockBalance>(e =>
        {
            e.ToTable("StockBalances", t =>
            {
                t.HasCheckConstraint("CK_StockBalances_NonNegative", "\"QuantityMilli\" >= 0 AND \"ReorderLevelMilli\" >= 0 AND \"AverageCostMicroPaisa\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.QuantityMilli).HasDefaultValue(0L);
            e.Property(x => x.AverageCostMicroPaisa).HasDefaultValue(0L);
            e.Property(x => x.ReorderLevelMilli).HasDefaultValue(0L);
            e.Property(x => x.RowVersion).HasDefaultValue(1L);
            e.HasIndex(x => new { x.BranchId, x.ProductId }).IsUnique();
            e.HasIndex(x => x.ProductId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Product), x => x.ProductId);
        });

        b.Entity<StockMovement>(e =>
        {
            e.ToTable("StockMovements", t =>
            {
                t.HasCheckConstraint("CK_StockMovements_SingleDirection",
                    "((\"QuantityInMilli\" > 0 AND \"QuantityOutMilli\" = 0) OR (\"QuantityInMilli\" = 0 AND \"QuantityOutMilli\" > 0))");
                t.HasCheckConstraint("CK_StockMovements_NonNegative",
                    "\"UnitCostMicroPaisa\" >= 0 AND \"TotalCostPaisa\" >= 0 AND \"BalanceAfterMilli\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Enum(x => x.MovementType);
            e.Enum(x => x.SourceDocumentType);
            e.OptionalText(x => x.SourceDocumentNumber, 40);
            e.HasIndex(x => new { x.BranchId, x.ProductId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.ProductId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.SourceDocumentType, x.SourceDocumentId });
            e.HasIndex(x => new { x.ProductBatchId, x.OccurredAtUtc });
            e.HasIndex(x => x.OccurredAtUtc);
            e.HasIndex(x => x.ReversalOfMovementId).IsUnique().HasFilter("\"ReversalOfMovementId\" IS NOT NULL")
                .HasDatabaseName("UX_StockMovements_ReversalOfMovementId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
            e.HasFk(typeof(StockMovement), x => x.ReversalOfMovementId);
            e.HasFk(typeof(User), x => x.CreatedByUserId);
        });

        b.Entity<StockAdjustment>(e =>
        {
            e.ToTable("StockAdjustments");
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.Enum(x => x.AdjustmentType);
            e.Text(x => x.Reason, 512);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.AdjustmentDateUtc });
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.ReversalOfAdjustmentId).IsUnique().HasFilter("\"ReversalOfAdjustmentId\" IS NOT NULL")
                .HasDatabaseName("UX_StockAdjustments_ReversalOfAdjustmentId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(User), x => x.PostedByUserId);
            e.HasFk(typeof(StockAdjustment), x => x.ReversalOfAdjustmentId);
        });

        b.Entity<StockAdjustmentItem>(e =>
        {
            e.ToTable("StockAdjustmentItems", t =>
            {
                t.HasCheckConstraint("CK_StockAdjustmentItems_QuantityPositive", "\"QuantityMilli\" > 0");
                t.HasCheckConstraint("CK_StockAdjustmentItems_CostNonNegative", "\"UnitCostMicroPaisa\" >= 0 AND \"TotalCostPaisa\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.OptionalText(x => x.Notes, 512);
            e.HasIndex(x => x.StockAdjustmentId);
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductBatchId);
            e.HasFk(typeof(StockAdjustment), x => x.StockAdjustmentId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
        });

        b.Entity<StockCount>(e =>
        {
            e.ToTable("StockCounts");
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.OptionalText(x => x.Description, 512);
            e.Enum(x => x.Status, 16);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.CountDateUtc });
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.StockAdjustmentId).IsUnique().HasFilter("\"StockAdjustmentId\" IS NOT NULL")
                .HasDatabaseName("UX_StockCounts_StockAdjustmentId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(User), x => x.PostedByUserId);
            e.HasFk(typeof(StockAdjustment), x => x.StockAdjustmentId);
        });

        b.Entity<StockCountItem>(e =>
        {
            e.ToTable("StockCountItems", t =>
            {
                t.HasCheckConstraint("CK_StockCountItems_NonNegative",
                    "\"SystemQuantityMilli\" >= 0 AND (\"CountedQuantityMilli\" IS NULL OR \"CountedQuantityMilli\" >= 0) AND \"UnitCostMicroPaisa\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.OptionalText(x => x.Notes, 512);
            e.HasIndex(x => new { x.StockCountId, x.ProductId }).IsUnique()
                .HasFilter("\"ProductBatchId\" IS NULL")
                .HasDatabaseName("UX_StockCountItems_NonBatchProduct");
            e.HasIndex(x => new { x.StockCountId, x.ProductId, x.ProductBatchId }).IsUnique()
                .HasFilter("\"ProductBatchId\" IS NOT NULL")
                .HasDatabaseName("UX_StockCountItems_BatchProduct");
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductBatchId);
            e.HasFk(typeof(StockCount), x => x.StockCountId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
            e.HasFk(typeof(User), x => x.CountedByUserId);
        });

        b.Entity<StockTransfer>(e =>
        {
            e.ToTable("StockTransfers", t =>
                t.HasCheckConstraint("CK_StockTransfers_DifferentBranches", "\"FromBranchId\" <> \"ToBranchId\""));
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.StoreId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.FromBranchId, x.TransferDateUtc });
            e.HasIndex(x => new { x.ToBranchId, x.TransferDateUtc });
            e.HasIndex(x => x.Status);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.FromBranchId);
            e.HasFk(typeof(Branch), x => x.ToBranchId);
            e.HasFk(typeof(User), x => x.DispatchedByUserId);
            e.HasFk(typeof(User), x => x.ReceivedByUserId);
        });

        b.Entity<StockTransferItem>(e =>
        {
            e.ToTable("StockTransferItems", t =>
            {
                t.HasCheckConstraint("CK_StockTransferItems_QuantityPositive", "\"QuantityMilli\" > 0");
                t.HasCheckConstraint("CK_StockTransferItems_CostNonNegative", "\"UnitCostMicroPaisa\" >= 0 AND \"TotalCostPaisa\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.OptionalText(x => x.Notes, 512);
            e.HasIndex(x => new { x.StockTransferId, x.ProductId }).IsUnique()
                .HasFilter("\"ProductBatchId\" IS NULL")
                .HasDatabaseName("UX_StockTransferItems_NonBatchProduct");
            e.HasIndex(x => new { x.StockTransferId, x.ProductId, x.ProductBatchId }).IsUnique()
                .HasFilter("\"ProductBatchId\" IS NOT NULL")
                .HasDatabaseName("UX_StockTransferItems_BatchProduct");
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductBatchId);
            e.HasFk(typeof(StockTransfer), x => x.StockTransferId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
        });
    }
}
