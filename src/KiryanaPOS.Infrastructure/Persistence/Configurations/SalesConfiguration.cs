using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Domain.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class SalesConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<Sale>(e =>
        {
            e.ToTable("Sales", t =>
            {
                t.HasCheckConstraint("CK_Sales_AmountsNonNegative",
                    "\"SubtotalPaisa\" >= 0 AND \"LineDiscountTotalPaisa\" >= 0 AND \"InvoiceDiscountPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"PaidTotalPaisa\" >= 0 AND \"AdvanceAppliedPaisa\" >= 0 AND \"CreditPaisa\" >= 0 AND \"ChangePaisa\" >= 0 AND \"CostOfGoodsSoldPaisa\" >= 0");
                t.HasCheckConstraint("CK_Sales_GrandTotalFormula",
                    "\"GrandTotalPaisa\" = \"SubtotalPaisa\" - \"LineDiscountTotalPaisa\" - \"InvoiceDiscountPaisa\" + \"TaxTotalPaisa\"");
                t.HasCheckConstraint("CK_Sales_SettlementFormula",
                    "\"GrandTotalPaisa\" = \"PaidTotalPaisa\" + \"AdvanceAppliedPaisa\" + \"CreditPaisa\"");
                t.HasCheckConstraint("CK_Sales_CreditRequiresCustomer",
                    "\"CreditPaisa\" = 0 OR \"CustomerId\" IS NOT NULL");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.SaleDateUtc });
            e.HasIndex(x => new { x.CustomerId, x.SaleDateUtc });
            e.HasIndex(x => new { x.SoldByUserId, x.SaleDateUtc });
            e.HasIndex(x => x.CashSessionId);
            e.HasIndex(x => x.DeviceRegistrationId);
            e.HasIndex(x => x.Status);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Customer), x => x.CustomerId);
            e.HasFk(typeof(CashSession), x => x.CashSessionId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
            e.HasFk(typeof(User), x => x.SoldByUserId);
        });

        b.Entity<SaleItem>(e =>
        {
            e.ToTable("SaleItems", t =>
            {
                t.HasCheckConstraint("CK_SaleItems_PositiveQuantities",
                    "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0 AND \"ConversionNumerator\" > 0 AND \"ConversionDenominator\" > 0");
                t.HasCheckConstraint("CK_SaleItems_AmountsNonNegative",
                    "\"UnitPricePaisa\" >= 0 AND \"GrossAmountPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetAmountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"UnitCostMicroPaisa\" >= 0 AND \"CostOfGoodsSoldPaisa\" >= 0");
                t.HasCheckConstraint("CK_SaleItems_NetFormula", "\"NetAmountPaisa\" = \"GrossAmountPaisa\" - \"LineDiscountPaisa\"");
                t.HasCheckConstraint("CK_SaleItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetAmountPaisa\" + \"TaxPaisa\"");
                t.HasCheckConstraint("CK_SaleItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.ProductNameSnapshot, 200);
            e.Text(x => x.UnitNameSnapshot, 64);
            e.OptionalText(x => x.BarcodeSnapshot, 64);
            e.Property(x => x.ConversionNumerator).HasDefaultValue(1L);
            e.Property(x => x.ConversionDenominator).HasDefaultValue(1L);
            e.Property(x => x.InvoiceDiscountSharePaisa).HasDefaultValue(0L);
            e.Property(x => x.NetRevenuePaisa).HasDefaultValue(0L);
            e.HasIndex(x => new { x.SaleId, x.LineNumber }).IsUnique();
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductUnitId);
            e.HasIndex(x => x.ProductBatchId);
            e.HasFk(typeof(Sale), x => x.SaleId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductUnit), x => x.ProductUnitId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
        });

        b.Entity<SaleReturn>(e =>
        {
            e.ToTable("SaleReturns", t =>
            {
                t.HasCheckConstraint("CK_SaleReturns_AmountsNonNegative",
                    "\"SubtotalPaisa\" >= 0 AND \"TaxTotalPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0 AND \"RefundedPaisa\" >= 0 AND \"CreditPaisa\" >= 0 AND \"InventoryCostRestoredPaisa\" >= 0");
                t.HasCheckConstraint("CK_SaleReturns_GrandTotalFormula", "\"GrandTotalPaisa\" = \"SubtotalPaisa\" + \"TaxTotalPaisa\"");
                t.HasCheckConstraint("CK_SaleReturns_SettlementFormula", "\"GrandTotalPaisa\" = \"RefundedPaisa\" + \"CreditPaisa\"");
                t.HasCheckConstraint("CK_SaleReturns_CreditRequiresCustomer", "\"CreditPaisa\" = 0 OR \"CustomerId\" IS NOT NULL");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.OptionalText(x => x.Reason, 512);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.ReturnDateUtc });
            e.HasIndex(x => new { x.OriginalSaleId, x.ReturnDateUtc });
            e.HasIndex(x => new { x.CustomerId, x.ReturnDateUtc });
            e.HasIndex(x => x.CashSessionId);
            e.HasIndex(x => x.ProcessedByUserId);
            e.HasIndex(x => x.ReversalOfSaleReturnId).IsUnique().HasFilter("\"ReversalOfSaleReturnId\" IS NOT NULL")
                .HasDatabaseName("UX_SaleReturns_ReversalOfSaleReturnId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Sale), x => x.OriginalSaleId);
            e.HasFk(typeof(Customer), x => x.CustomerId);
            e.HasFk(typeof(CashSession), x => x.CashSessionId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
            e.HasFk(typeof(User), x => x.ProcessedByUserId);
            e.HasFk(typeof(SaleReturn), x => x.ReversalOfSaleReturnId);
        });

        b.Entity<SaleReturnItem>(e =>
        {
            e.ToTable("SaleReturnItems", t =>
            {
                t.HasCheckConstraint("CK_SaleReturnItems_PositiveQuantities",
                    "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0");
                t.HasCheckConstraint("CK_SaleReturnItems_AmountsNonNegative",
                    "\"UnitPricePaisa\" >= 0 AND \"GrossAmountPaisa\" >= 0 AND \"LineDiscountPaisa\" >= 0 AND \"NetAmountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0 AND \"UnitCostMicroPaisa\" >= 0 AND \"InventoryCostRestoredPaisa\" >= 0");
                t.HasCheckConstraint("CK_SaleReturnItems_NetFormula", "\"NetAmountPaisa\" = \"GrossAmountPaisa\" - \"LineDiscountPaisa\"");
                t.HasCheckConstraint("CK_SaleReturnItems_LineTotalFormula", "\"LineTotalPaisa\" = \"NetAmountPaisa\" + \"TaxPaisa\"");
                t.HasCheckConstraint("CK_SaleReturnItems_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
                t.HasCheckConstraint("CK_SaleReturnItems_NoCostIfNotRestocked", "\"RestockInventory\" = 1 OR \"InventoryCostRestoredPaisa\" = 0");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.ProductNameSnapshot, 200);
            e.Text(x => x.UnitNameSnapshot, 64);
            e.Property(x => x.RestockInventory).HasDefaultValue(true);
            e.Property(x => x.InvoiceDiscountSharePaisa).HasDefaultValue(0L);
            e.Property(x => x.NetRevenuePaisa).HasDefaultValue(0L);
            e.HasIndex(x => new { x.SaleReturnId, x.LineNumber }).IsUnique();
            e.HasIndex(x => x.SaleItemId);
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductBatchId);
            e.HasFk(typeof(SaleReturn), x => x.SaleReturnId);
            e.HasFk(typeof(SaleItem), x => x.SaleItemId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductUnit), x => x.ProductUnitId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
        });

        b.Entity<HeldSale>(e =>
        {
            e.ToTable("HeldSales", t =>
                t.HasCheckConstraint("CK_HeldSales_AmountsNonNegative",
                    "\"SubtotalPaisa\" >= 0 AND \"DiscountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"GrandTotalPaisa\" >= 0"));
            e.HasKey(x => x.Id);
            e.Text(x => x.HoldNumber, 40);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.BranchId, x.HoldNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.Status });
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => x.HeldByUserId);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Customer), x => x.CustomerId);
            e.HasFk(typeof(CashSession), x => x.CashSessionId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
            e.HasFk(typeof(User), x => x.HeldByUserId);
        });

        b.Entity<HeldSaleItem>(e =>
        {
            e.ToTable("HeldSaleItems", t =>
            {
                t.HasCheckConstraint("CK_HeldSaleItems_PositiveQuantities", "\"QuantityMilli\" > 0 AND \"BaseQuantityMilli\" > 0");
                t.HasCheckConstraint("CK_HeldSaleItems_NonNegativeAmounts",
                    "\"UnitPricePaisa\" >= 0 AND \"DiscountPaisa\" >= 0 AND \"TaxPaisa\" >= 0 AND \"LineTotalPaisa\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.ProductNameSnapshot, 200);
            e.Text(x => x.UnitNameSnapshot, 64);
            e.OptionalText(x => x.Notes, 512);
            e.HasIndex(x => new { x.HeldSaleId, x.LineNumber }).IsUnique();
            e.HasIndex(x => x.ProductId);
            e.HasFk(typeof(HeldSale), x => x.HeldSaleId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductUnit), x => x.ProductUnitId);
            e.HasFk(typeof(ProductBatch), x => x.ProductBatchId);
        });
    }
}
