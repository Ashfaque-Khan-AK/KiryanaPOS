using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KiryanaPOS.Infrastructure.Persistence.Migrations;

[DbContext(typeof(KiryanaDbContext))]
[Migration("20270101090000_AddConsistencyTriggers")]
public partial class AddConsistencyTriggers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TRIGGER IF NOT EXISTS "TR_Sales_FinancialFieldsImmutable" BEFORE UPDATE ON "Sales"
            WHEN NEW."DocumentNumber" IS NOT OLD."DocumentNumber"
              OR NEW."CustomerId" IS NOT OLD."CustomerId"
              OR NEW."SaleDateUtc" IS NOT OLD."SaleDateUtc"
              OR NEW."SubtotalPaisa" IS NOT OLD."SubtotalPaisa"
              OR NEW."LineDiscountTotalPaisa" IS NOT OLD."LineDiscountTotalPaisa"
              OR NEW."InvoiceDiscountPaisa" IS NOT OLD."InvoiceDiscountPaisa"
              OR NEW."TaxTotalPaisa" IS NOT OLD."TaxTotalPaisa"
              OR NEW."GrandTotalPaisa" IS NOT OLD."GrandTotalPaisa"
              OR NEW."PaidTotalPaisa" IS NOT OLD."PaidTotalPaisa"
              OR NEW."AdvanceAppliedPaisa" IS NOT OLD."AdvanceAppliedPaisa"
              OR NEW."CreditPaisa" IS NOT OLD."CreditPaisa"
              OR NEW."CostOfGoodsSoldPaisa" IS NOT OLD."CostOfGoodsSoldPaisa"
              OR NEW."CashSessionId" IS NOT OLD."CashSessionId"
              OR NEW."DeviceRegistrationId" IS NOT OLD."DeviceRegistrationId"
              OR NEW."SoldByUserId" IS NOT OLD."SoldByUserId"
            BEGIN SELECT RAISE(ABORT, 'Posted sales financial fields are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS "TR_Sales_ReversedFinal" BEFORE UPDATE ON "Sales"
            WHEN OLD."Status" = 'Reversed' AND NEW."Status" <> 'Reversed'
            BEGIN SELECT RAISE(ABORT, 'Reversed sales cannot be reposted'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_Purchases_FinancialFieldsImmutable" BEFORE UPDATE ON "Purchases"
            WHEN NEW."DocumentNumber" IS NOT OLD."DocumentNumber"
              OR NEW."SupplierId" IS NOT OLD."SupplierId"
              OR NEW."SupplierInvoiceNumber" IS NOT OLD."SupplierInvoiceNumber"
              OR NEW."PurchaseDateUtc" IS NOT OLD."PurchaseDateUtc"
              OR NEW."GrossTotalPaisa" IS NOT OLD."GrossTotalPaisa"
              OR NEW."LineDiscountTotalPaisa" IS NOT OLD."LineDiscountTotalPaisa"
              OR NEW."InvoiceDiscountPaisa" IS NOT OLD."InvoiceDiscountPaisa"
              OR NEW."TaxTotalPaisa" IS NOT OLD."TaxTotalPaisa"
              OR NEW."GrandTotalPaisa" IS NOT OLD."GrandTotalPaisa"
              OR NEW."PaidTotalPaisa" IS NOT OLD."PaidTotalPaisa"
              OR NEW."AdvanceAppliedPaisa" IS NOT OLD."AdvanceAppliedPaisa"
              OR NEW."CreditPaisa" IS NOT OLD."CreditPaisa"
            BEGIN SELECT RAISE(ABORT, 'Posted purchases financial fields are immutable'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_SaleReturns_FinancialFieldsImmutable" BEFORE UPDATE ON "SaleReturns"
            WHEN NEW."DocumentNumber" IS NOT OLD."DocumentNumber"
              OR NEW."OriginalSaleId" IS NOT OLD."OriginalSaleId"
              OR NEW."CustomerId" IS NOT OLD."CustomerId"
              OR NEW."ReturnDateUtc" IS NOT OLD."ReturnDateUtc"
              OR NEW."SubtotalPaisa" IS NOT OLD."SubtotalPaisa"
              OR NEW."TaxTotalPaisa" IS NOT OLD."TaxTotalPaisa"
              OR NEW."GrandTotalPaisa" IS NOT OLD."GrandTotalPaisa"
              OR NEW."RefundedPaisa" IS NOT OLD."RefundedPaisa"
              OR NEW."CreditPaisa" IS NOT OLD."CreditPaisa"
              OR NEW."InventoryCostRestoredPaisa" IS NOT OLD."InventoryCostRestoredPaisa"
            BEGIN SELECT RAISE(ABORT, 'Posted sale returns financial fields are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS "TR_SaleReturns_ReversedFinal" BEFORE UPDATE ON "SaleReturns"
            WHEN OLD."Status" = 'Reversed' AND NEW."Status" <> 'Reversed'
            BEGIN SELECT RAISE(ABORT, 'Reversed sale returns cannot be reposted'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_PurchaseReturns_FinancialFieldsImmutable" BEFORE UPDATE ON "PurchaseReturns"
            WHEN NEW."DocumentNumber" IS NOT OLD."DocumentNumber"
              OR NEW."OriginalPurchaseId" IS NOT OLD."OriginalPurchaseId"
              OR NEW."SupplierId" IS NOT OLD."SupplierId"
              OR NEW."ReturnDateUtc" IS NOT OLD."ReturnDateUtc"
              OR NEW."SubtotalPaisa" IS NOT OLD."SubtotalPaisa"
              OR NEW."TaxTotalPaisa" IS NOT OLD."TaxTotalPaisa"
              OR NEW."GrandTotalPaisa" IS NOT OLD."GrandTotalPaisa"
              OR NEW."RefundReceivedPaisa" IS NOT OLD."RefundReceivedPaisa"
              OR NEW."CreditPaisa" IS NOT OLD."CreditPaisa"
              OR NEW."InventoryValueRemovedPaisa" IS NOT OLD."InventoryValueRemovedPaisa"
              OR NEW."PurchasePriceVariancePaisa" IS NOT OLD."PurchasePriceVariancePaisa"
            BEGIN SELECT RAISE(ABORT, 'Posted purchase returns financial fields are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS "TR_PurchaseReturns_ReversedFinal" BEFORE UPDATE ON "PurchaseReturns"
            WHEN OLD."Status" = 'Reversed' AND NEW."Status" <> 'Reversed'
            BEGIN SELECT RAISE(ABORT, 'Reversed purchase returns cannot be reposted'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_Payments_FinancialFieldsImmutable" BEFORE UPDATE ON "Payments"
            WHEN NEW."DocumentNumber" IS NOT OLD."DocumentNumber"
              OR NEW."Purpose" IS NOT OLD."Purpose"
              OR NEW."Direction" IS NOT OLD."Direction"
              OR NEW."PaymentMethodId" IS NOT OLD."PaymentMethodId"
              OR NEW."AmountPaisa" IS NOT OLD."AmountPaisa"
              OR NEW."TenderedAmountPaisa" IS NOT OLD."TenderedAmountPaisa"
              OR NEW."PaidAtUtc" IS NOT OLD."PaidAtUtc"
              OR NEW."CustomerId" IS NOT OLD."CustomerId"
              OR NEW."SupplierId" IS NOT OLD."SupplierId"
              OR NEW."SaleId" IS NOT OLD."SaleId"
              OR NEW."SaleReturnId" IS NOT OLD."SaleReturnId"
              OR NEW."PurchaseId" IS NOT OLD."PurchaseId"
              OR NEW."PurchaseReturnId" IS NOT OLD."PurchaseReturnId"
            BEGIN SELECT RAISE(ABORT, 'Posted payment financial fields are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS "TR_Payments_ReversedFinal" BEFORE UPDATE ON "Payments"
            WHEN OLD."Status" = 'Reversed' AND NEW."Status" <> 'Reversed'
            BEGIN SELECT RAISE(ABORT, 'Reversed payments cannot be reposted'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_Expenses_FinancialFieldsImmutable" BEFORE UPDATE ON "Expenses"
            WHEN NEW."DocumentNumber" IS NOT OLD."DocumentNumber"
              OR NEW."ExpenseCategoryId" IS NOT OLD."ExpenseCategoryId"
              OR NEW."PaymentMethodId" IS NOT OLD."PaymentMethodId"
              OR NEW."ExpenseDateUtc" IS NOT OLD."ExpenseDateUtc"
              OR NEW."Description" IS NOT OLD."Description"
              OR NEW."AmountPaisa" IS NOT OLD."AmountPaisa"
              OR NEW."ReversalOfExpenseId" IS NOT OLD."ReversalOfExpenseId"
            BEGIN SELECT RAISE(ABORT, 'Posted expense financial fields are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS "TR_Expenses_ReversedFinal" BEFORE UPDATE ON "Expenses"
            WHEN OLD."Status" = 'Reversed' AND NEW."Status" <> 'Reversed'
            BEGIN SELECT RAISE(ABORT, 'Reversed expenses cannot be reposted'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_JournalEntries_FinancialFieldsImmutable" BEFORE UPDATE ON "JournalEntries"
            WHEN NEW."FiscalPeriodId" IS NOT OLD."FiscalPeriodId"
              OR NEW."DocumentNumber" IS NOT OLD."DocumentNumber"
              OR NEW."EntryDateUtc" IS NOT OLD."EntryDateUtc"
              OR NEW."PostingDate" IS NOT OLD."PostingDate"
              OR NEW."Description" IS NOT OLD."Description"
              OR NEW."SourceDocumentType" IS NOT OLD."SourceDocumentType"
              OR NEW."SourceDocumentId" IS NOT OLD."SourceDocumentId"
              OR NEW."TotalDebitPaisa" IS NOT OLD."TotalDebitPaisa"
              OR NEW."TotalCreditPaisa" IS NOT OLD."TotalCreditPaisa"
            BEGIN SELECT RAISE(ABORT, 'Posted journal entries are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS "TR_JournalEntries_ReversedFinal" BEFORE UPDATE ON "JournalEntries"
            WHEN OLD."Status" = 'Reversed' AND NEW."Status" <> 'Reversed'
            BEGIN SELECT RAISE(ABORT, 'Reversed journal entries cannot be reposted'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_StockBalances_NonNegative" BEFORE UPDATE ON "StockBalances"
            WHEN NEW."QuantityMilli" < 0
            BEGIN SELECT RAISE(ABORT, 'Stock balance cannot be negative'); END;

            CREATE TRIGGER IF NOT EXISTS "TR_ProductBatches_NonNegative" BEFORE UPDATE ON "ProductBatches"
            WHEN NEW."RemainingQuantityMilli" < 0 OR NEW."ReceivedQuantityMilli" < 0
            BEGIN SELECT RAISE(ABORT, 'Batch quantities cannot be negative'); END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var trigger in new[]
                 {
                     "TR_Sales_FinancialFieldsImmutable", "TR_Sales_ReversedFinal",
                     "TR_Purchases_FinancialFieldsImmutable",
                     "TR_SaleReturns_FinancialFieldsImmutable", "TR_SaleReturns_ReversedFinal",
                     "TR_PurchaseReturns_FinancialFieldsImmutable", "TR_PurchaseReturns_ReversedFinal",
                     "TR_Payments_FinancialFieldsImmutable", "TR_Payments_ReversedFinal",
                     "TR_Expenses_FinancialFieldsImmutable", "TR_Expenses_ReversedFinal",
                     "TR_JournalEntries_FinancialFieldsImmutable", "TR_JournalEntries_ReversedFinal",
                     "TR_StockBalances_NonNegative", "TR_ProductBatches_NonNegative"
                 })
        {
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS \"{trigger}\";");
        }
    }
}
