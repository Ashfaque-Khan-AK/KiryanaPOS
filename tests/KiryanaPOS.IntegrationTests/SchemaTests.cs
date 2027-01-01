using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class SchemaTests
{
    public static readonly string[] ExpectedTables =
    [
        "Accounts", "AppSettings", "AuditLogs", "BackupHistories", "Brands", "Branches", "CashRegisters",
        "CashSessions", "CashTransactions", "Categories", "CustomerLedgerEntries", "Customers",
        "DeviceRegistrations", "ExpenseCategories", "Expenses", "FiscalPeriods", "HeldSaleItems", "HeldSales",
        "IdempotencyKeys", "JournalEntries", "JournalLines", "Languages", "LocalizedResources", "NotificationLogs",
        "NumberSequences", "PaymentMethods", "Payments", "Permissions", "PrintJobs", "ProductBarcodes",
        "ProductBatches", "ProductImages", "ProductPrices", "ProductTranslations", "ProductUnits", "Products",
        "PurchaseItems", "PurchaseReturnItems", "PurchaseReturns", "Purchases", "ReceiptTemplates", "RolePermissions",
        "Roles", "SaleItems", "SaleReturnItems", "SaleReturns", "Sales", "StockAdjustments", "StockAdjustmentItems",
        "StockBalances", "StockCountItems", "StockCounts", "StockMovements", "StockTransferItems", "StockTransfers",
        "Stores", "SupplierLedgerEntries", "Suppliers", "SyncConflicts", "SyncHistories", "SyncQueue", "Units",
        "UserPermissionOverrides", "UserRoles", "UserSessions", "Users"
    ];

    [Fact]
    public async Task Migration_creates_the_complete_expected_schema_and_seeds_languages()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var db = database.CreateContext();

        var tables = new List<string>();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '__EFMigrations%' ORDER BY name;";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        Assert.Equal(66, ExpectedTables.Length);
        Assert.Equal(ExpectedTables.OrderBy(x => x, StringComparer.Ordinal), tables.OrderBy(x => x, StringComparer.Ordinal));

        var languages = await db.Languages.OrderBy(x => x.SortOrder).ToListAsync();
        Assert.Equal(["en", "ur", "sd"], languages.Select(x => x.Code));
        Assert.Equal(TextDirection.Ltr, languages[0].Direction);
        Assert.Equal(TextDirection.Rtl, languages[1].Direction);
        Assert.Equal(TextDirection.Rtl, languages[2].Direction);
        Assert.Equal("اردو", languages[1].NativeName);
        Assert.Equal("سنڌي", languages[2].NativeName);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'trigger' AND name LIKE 'TR_%';";
            var triggerCount = Convert.ToInt32(await command.ExecuteScalarAsync());
            Assert.Equal(46, triggerCount);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA journal_mode;";
            var journalMode = Convert.ToString(await command.ExecuteScalarAsync());
            Assert.Equal("wal", journalMode, ignoreCase: true);
        }

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task Ef_model_and_sqlite_schema_have_no_pending_model_changes()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var db = database.CreateContext();

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Core_sale_stock_and_ledger_graph_round_trips()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(db);

        var unitKg = new Unit { Code = "KG", Name = "Kilogram", Symbol = "kg", Dimension = UnitDimension.Mass };
        var unitGram = new Unit { Code = "G", Name = "Gram", Symbol = "g", Dimension = UnitDimension.Mass };
        var product = new Product
        {
            StoreId = basics.Store.Id,
            BaseUnitId = unitKg.Id,
            Sku = "SUGAR-1KG",
            Name = "Sugar",
            IsStockTracked = true
        };
        var baseUnit = new ProductUnit
        {
            ProductId = product.Id,
            UnitId = unitKg.Id,
            ConversionNumerator = 1,
            ConversionDenominator = 1,
            IsBaseUnit = true,
            IsDefaultSaleUnit = true,
            IsDefaultPurchaseUnit = true
        };
        var gramUnit = new ProductUnit
        {
            ProductId = product.Id,
            UnitId = unitGram.Id,
            ConversionNumerator = 1,
            ConversionDenominator = 1000
        };
        var customer = TestData.CreateCustomer(basics);
        db.AddRange(unitKg, unitGram, product, baseUnit, gramUnit, customer);
        await db.SaveChangesAsync();

        var barcode = new ProductBarcode
        {
            ProductId = product.Id,
            ProductUnitId = baseUnit.Id,
            Barcode = "8964000000012",
            BarcodeType = BarcodeType.Ean13,
            IsPrimary = true
        };
        var price = new ProductPrice
        {
            ProductId = product.Id,
            ProductUnitId = baseUnit.Id,
            PriceType = PriceType.Retail,
            AmountPaisa = 5_000
        };
        var translation = new ProductTranslation
        {
            ProductId = product.Id,
            LanguageCode = "ur",
            Name = "چینی"
        };
        var balance = new StockBalance
        {
            BranchId = basics.Branch.Id,
            ProductId = product.Id,
            QuantityMilli = 8_000,
            AverageCostMicroPaisa = 3_000_000_000
        };
        var sale = TestData.CreateValidSale(basics, customer.Id);
        var saleItem = new SaleItem
        {
            SaleId = sale.Id,
            LineNumber = 1,
            ProductId = product.Id,
            ProductUnitId = baseUnit.Id,
            ProductNameSnapshot = "Sugar",
            UnitNameSnapshot = "Kilogram",
            QuantityMilli = 2_000,
            BaseQuantityMilli = 2_000,
            UnitPricePaisa = 5_000,
            GrossAmountPaisa = 10_000,
            LineDiscountPaisa = 500,
            NetAmountPaisa = 9_500,
            TaxRateBasisPoints = 0,
            TaxPaisa = 0,
            LineTotalPaisa = 9_500,
            UnitCostMicroPaisa = 3_000_000_000,
            CostOfGoodsSoldPaisa = 6_000
        };
        var payment = new Payment
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            DocumentNumber = "PAY-000001",
            Purpose = PaymentPurpose.SaleReceipt,
            Direction = PaymentDirection.MoneyIn,
            PaymentMethodId = basics.CashMethod.Id,
            AmountPaisa = 4_000,
            TenderedAmountPaisa = 5_000,
            CustomerId = customer.Id,
            SaleId = sale.Id
        };
        var movement = new StockMovement
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            ProductId = product.Id,
            MovementType = StockMovementType.Sale,
            QuantityOutMilli = 2_000,
            UnitCostMicroPaisa = 3_000_000_000,
            TotalCostPaisa = 6_000,
            BalanceAfterMilli = 8_000,
            SourceDocumentType = DocumentType.Sale,
            SourceDocumentId = sale.Id,
            SourceDocumentNumber = sale.DocumentNumber,
            SourceLineId = saleItem.Id
        };
        var openingLedgerEntry = new CustomerLedgerEntry
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            CustomerId = customer.Id,
            EntryDateUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
            EntryType = CustomerLedgerEntryType.OpeningBalance,
            CreditPaisa = 1_000,
            BalanceAfterPaisa = -1_000,
            Notes = "Advance received before the sale"
        };
        var ledgerEntry = new CustomerLedgerEntry
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            CustomerId = customer.Id,
            EntryType = CustomerLedgerEntryType.CreditSale,
            DebitPaisa = 9_500,
            BalanceAfterPaisa = 8_500,
            DocumentType = DocumentType.Sale,
            DocumentId = sale.Id,
            DocumentNumber = sale.DocumentNumber
        };
        var paymentLedgerEntry = new CustomerLedgerEntry
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            CustomerId = customer.Id,
            EntryDateUtc = DateTimeOffset.UtcNow.AddSeconds(1),
            EntryType = CustomerLedgerEntryType.PaymentReceived,
            CreditPaisa = 4_000,
            BalanceAfterPaisa = 4_500,
            DocumentType = DocumentType.Payment,
            DocumentId = payment.Id,
            DocumentNumber = payment.DocumentNumber,
            PaymentId = payment.Id
        };
        var journalEntry = new JournalEntry
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            FiscalPeriodId = basics.FiscalPeriod.Id,
            DocumentNumber = "JV-000001",
            PostingDate = new DateOnly(2026, 12, 29),
            Description = "Cash sale",
            SourceDocumentType = DocumentType.Sale,
            SourceDocumentId = sale.Id,
            TotalDebitPaisa = 9_500,
            TotalCreditPaisa = 9_500,
            PostedByUserId = basics.User.Id
        };
        var journalLines = new[]
        {
            new JournalLine { JournalEntryId = journalEntry.Id, LineNumber = 1, AccountId = basics.CashAccount.Id, DebitPaisa = 4_000 },
            new JournalLine { JournalEntryId = journalEntry.Id, LineNumber = 2, AccountId = basics.ReceivableAccount.Id, DebitPaisa = 5_500, CustomerId = customer.Id },
            new JournalLine { JournalEntryId = journalEntry.Id, LineNumber = 3, AccountId = basics.SalesAccount.Id, CreditPaisa = 9_500 }
        };

        db.AddRange(
            barcode,
            price,
            translation,
            balance,
            sale,
            saleItem,
            payment,
            movement,
            openingLedgerEntry,
            ledgerEntry,
            paymentLedgerEntry,
            journalEntry);
        db.AddRange(journalLines);
        customer.BalancePaisa = 4_500;
        await db.SaveChangesAsync();

        await using var verify = database.CreateContext();
        var storedSale = await verify.Sales.AsNoTracking().SingleAsync(x => x.Id == sale.Id);
        Assert.Equal(9_500, storedSale.GrandTotalPaisa);
        Assert.Equal(4_000, storedSale.PaidTotalPaisa);
        Assert.Equal(5_500, storedSale.AdvanceAppliedPaisa + storedSale.CreditPaisa);
        Assert.Equal(
            "چینی",
            await verify.ProductTranslations
                .Where(x => x.ProductId == product.Id && x.LanguageCode == "ur")
                .Select(x => x.Name)
                .SingleAsync());
        Assert.Equal(3, await verify.JournalLines.CountAsync(x => x.JournalEntryId == journalEntry.Id));
        Assert.Equal(
            await verify.JournalLines.Where(x => x.JournalEntryId == journalEntry.Id).SumAsync(x => x.DebitPaisa),
            await verify.JournalLines.Where(x => x.JournalEntryId == journalEntry.Id).SumAsync(x => x.CreditPaisa));
        Assert.Equal(8_000, (await verify.StockBalances.SingleAsync(x => x.ProductId == product.Id)).QuantityMilli);
        var storedCustomer = await verify.Customers.AsNoTracking().SingleAsync(x => x.Id == customer.Id);
        Assert.Equal(4_500, storedCustomer.BalancePaisa);
        var ledgerEntries = await verify.CustomerLedgerEntries
            .Where(x => x.CustomerId == customer.Id)
            .OrderBy(x => x.EntryDateUtc)
            .ThenBy(x => x.CreatedAtUtc)
            .ToListAsync();
        Assert.Equal(3, ledgerEntries.Count);
        Assert.Equal(-1_000, ledgerEntries[0].BalanceAfterPaisa);
        Assert.Equal(8_500, ledgerEntries[1].BalanceAfterPaisa);
        Assert.Equal(4_500, ledgerEntries[2].BalanceAfterPaisa);
    }
}
