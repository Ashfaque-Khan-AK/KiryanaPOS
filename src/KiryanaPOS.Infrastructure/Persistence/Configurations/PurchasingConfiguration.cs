using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Purchasing;
using KiryanaPOS.Domain.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class PurchasingConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<Purchase>(e =>
        {
            e.ToTable("Purchases", t =>
            {
                t.HasCheckConstraint("CK_Purchases_AmountsNonNegative",
                    "\"GrossTotalPaisa\" >= 0 AND \"LineDiscountTotalPaisa\" >= 0 AND \"InvoiceDiscountPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"PaidTotalPaisa\" >= 0 AND \"AdvanceAppliedPaisa\" >= 0 AND \"CreditPaisa\" >= 0");
                t.HasCheckConstraint("CK_Purchases_GrandTotalFormula",
                    "\"GrandTotalPaisa\" = \"GrossTotalPaisa\" - \"LineDiscountTotalPaisa\" - \"InvoiceDiscountPaisa\" + \"TaxTotalPaisa\"");
                t.HasCheckConstraint("CK_Purchases_SettlementFormula",
                    "\"GrandTotalPaisa\" = \"PaidTotalPaisa\" + \"AdvanceAppliedPaisa\" + \"CreditPaisa\"");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.OptionalText(x => x.SupplierInvoiceNumber, 64);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.SupplierId, x.SupplierInvoiceNumber }).IsUnique()
                .HasFilter("\"SupplierInvoiceNumber\" IS NOT NULL")
                .HasDatabaseName("UX_Purchases_SupplierInvoiceNumber");
            e.HasIndex(x => new { x.BranchId, x.PurchaseDateUtc });
            e.HasIndex(x => new { x.SupplierId, x.PurchaseDateUtc });
            e.HasIndex(x => x.Status);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Supplier), x => x.SupplierId);
        });

        b.Entity<PurchaseItem>(e =>
        {
            e.ToTable("PurchaseItems", t =>
            {
                t.HasCheckConstraint("CK_PurchaseItems_PositiveQuantities",
                    "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0 AND \"ConversionNumerator\" > 0 AND \"ConversionDenominator\" > 0");
                t.HasCheckConstraint("CK_PurchaseItems_AmountsNonNegative",
                    "\"UnitCostPaisa\" >= 0 AND \"GrossCostPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetCostPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"BaseUnitCostMicroPaisa\" >= 0");
                t.HasCheckConstraint("CK_PurchaseItems_NetFormula", "\"NetCostPaisa\" = \"GrossCostPaisa\" - \"LineDiscountPaisa\"");
                t.HasCheckConstraint("CK_PurchaseItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetCostPaisa\" + \"TaxPaisa\"");
                t.HasCheckConstraint("CK_PurchaseItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.ProductNameSnapshot, 200);
            e.Text(x => x.UnitNameSnapshot, 64);
            e.Property(x => x.ConversionNumerator).HasDefaultValue(1L);
            e.Property(x => x.ConversionDenominator).HasDefaultValue(1L);
            e.HasIndex(x => new { x.PurchaseId, x.LineNumber }).IsUnique();
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductUnitId);
            e.HasIndex(x => x.ProductBatchId);
            e.HasFk(typeof(Purchase), x => x.PurchaseId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductUnit), x => x.ProductUnitId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
        });

        b.Entity<PurchaseReturn>(e =>
        {
            e.ToTable("PurchaseReturns", t =>
            {
                t.HasCheckConstraint("CK_PurchaseReturns_NonNegativeAmounts",
                    "\"SubtotalPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"RefundReceivedPaisa\" >= 0 AND \"CreditPaisa\" >= 0 AND \"InventoryValueRemovedPaisa\" >= 0");
                t.HasCheckConstraint("CK_PurchaseReturns_GrandTotalFormula", "\"GrandTotalPaisa\" = \"SubtotalPaisa\" + \"TaxTotalPaisa\"");
                t.HasCheckConstraint("CK_PurchaseReturns_SettlementFormula", "\"GrandTotalPaisa\" = \"RefundReceivedPaisa\" + \"CreditPaisa\"");
                t.HasCheckConstraint("CK_PurchaseReturns_PriceVarianceFormula",
                    "\"PurchasePriceVariancePaisa\" = \"GrandTotalPaisa\" - \"InventoryValueRemovedPaisa\"");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.OptionalText(x => x.Reason, 512);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.ReturnDateUtc });
            e.HasIndex(x => new { x.OriginalPurchaseId, x.ReturnDateUtc });
            e.HasIndex(x => new { x.SupplierId, x.ReturnDateUtc });
            e.HasIndex(x => x.CashSessionId);
            e.HasIndex(x => x.ProcessedByUserId);
            e.HasIndex(x => x.ReversalOfPurchaseReturnId).IsUnique().HasFilter("\"ReversalOfPurchaseReturnId\" IS NOT NULL")
                .HasDatabaseName("UX_PurchaseReturns_ReversalOfPurchaseReturnId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Purchase), x => x.OriginalPurchaseId);
            e.HasFk(typeof(Supplier), x => x.SupplierId);
            e.HasFk(typeof(CashSession), x => x.CashSessionId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
            e.HasFk(typeof(User), x => x.ProcessedByUserId);
            e.HasFk(typeof(PurchaseReturn), x => x.ReversalOfPurchaseReturnId);
        });

        b.Entity<PurchaseReturnItem>(e =>
        {
            e.ToTable("PurchaseReturnItems", t =>
            {
                t.HasCheckConstraint("CK_PurchaseReturnItems_PositiveQuantities",
                    "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0");
                t.HasCheckConstraint("CK_PurchaseReturnItems_AmountsNonNegative",
                    "\"UnitCostPaisa\" >= 0 AND \"GrossCostPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetCostPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"InventoryUnitCostMicroPaisa\" >= 0 AND \"InventoryValueRemovedPaisa\" >= 0");
                t.HasCheckConstraint("CK_PurchaseReturnItems_NetFormula", "\"NetCostPaisa\" = \"GrossCostPaisa\" - \"LineDiscountPaisa\"");
                t.HasCheckConstraint("CK_PurchaseReturnItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetCostPaisa\" + \"TaxPaisa\"");
                t.HasCheckConstraint("CK_PurchaseReturnItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.ProductNameSnapshot, 200);
            e.Text(x => x.UnitNameSnapshot, 64);
            e.HasIndex(x => new { x.PurchaseReturnId, x.LineNumber }).IsUnique();
            e.HasIndex(x => x.PurchaseItemId);
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductBatchId);
            e.HasFk(typeof(PurchaseReturn), x => x.PurchaseReturnId);
            e.HasFk(typeof(PurchaseItem), x => x.PurchaseItemId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductUnit), x => x.ProductUnitId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
        });
    }
}
