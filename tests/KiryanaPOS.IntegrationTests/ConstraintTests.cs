using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class ConstraintTests
{
    [Fact]
    public async Task Stock_balance_rejects_negative_quantity()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);
        var fixture = await TestData.AddProductAsync(setup, basics);

        await using var db = database.CreateContext();
        db.StockBalances.Add(new StockBalance
        {
            BranchId = basics.Branch.Id,
            ProductId = fixture.Product.Id,
            QuantityMilli = -1,
            AverageCostMicroPaisa = 3_000_000_000
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_StockBalances_NonNegative", exception.InnerException?.Message ?? string.Empty);
    }

    [Fact]
    public async Task Stock_movement_rejects_two_sided_or_zero_quantities()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);
        var fixture = await TestData.AddProductAsync(setup, basics);

        await using (var db = database.CreateContext())
        {
            db.StockMovements.Add(NewMovement(basics, fixture.Product.Id, quantityIn: 100, quantityOut: 100));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_StockMovements_SingleDirection", exception.InnerException?.Message ?? string.Empty);
        }

        await using (var db = database.CreateContext())
        {
            db.StockMovements.Add(NewMovement(basics, fixture.Product.Id, quantityIn: 0, quantityOut: 0));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_StockMovements_SingleDirection", exception.InnerException?.Message ?? string.Empty);
        }

        await using (var db = database.CreateContext())
        {
            var negativeBalance = NewMovement(basics, fixture.Product.Id, quantityIn: 0, quantityOut: 100);
            negativeBalance.BalanceAfterMilli = -1;
            db.StockMovements.Add(negativeBalance);
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_StockMovements_NonNegative", exception.InnerException?.Message ?? string.Empty);
        }
    }

    [Fact]
    public async Task Sale_header_checks_reject_misstated_totals_settlement_and_unidentified_credit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);

        await AssertSaleRejectedAsync(database, basics, sale => sale.LineDiscountTotalPaisa = 100, "CK_Sales_GrandTotalFormula");
        await AssertSaleRejectedAsync(database, basics, sale => sale.PaidTotalPaisa = 100, "CK_Sales_SettlementFormula");

        await AssertSaleRejectedAsync(
            database,
            basics,
            sale =>
            {
                sale.PaidTotalPaisa = 5_000;
                sale.AdvanceAppliedPaisa = 0;
                sale.CreditPaisa = 4_500;
                sale.CustomerId = null;
            },
            "CK_Sales_CreditRequiresCustomer");

        await AssertSaleRejectedAsync(
            database,
            basics,
            sale =>
            {
                sale.PaidTotalPaisa = -1;
                sale.AdvanceAppliedPaisa = 9_501;
            },
            "CK_Sales_AmountsNonNegative");
    }

    [Fact]
    public async Task Journal_checks_reject_unbalanced_headers_and_invalid_lines()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);

        await using (var db = database.CreateContext())
        {
            var header = TestData.CreateBalancedJournal(basics, "JV-BAD-1");
            header.TotalCreditPaisa = 900;
            db.JournalEntries.Add(header);
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_JournalEntries_Balanced", exception.InnerException?.Message ?? string.Empty);
        }

        await using (var db = database.CreateContext())
        {
            var header = TestData.CreateBalancedJournal(basics, "JV-BAD-2");
            db.JournalEntries.Add(header);
            db.JournalLines.Add(new JournalLine
            {
                JournalEntryId = header.Id,
                LineNumber = 1,
                AccountId = basics.CashAccount.Id,
                DebitPaisa = 1_000,
                CreditPaisa = 1_000
            });
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_JournalLines_SingleDirection", exception.InnerException?.Message ?? string.Empty);
        }

        await using (var db = database.CreateContext())
        {
            var header = TestData.CreateBalancedJournal(basics, "JV-BAD-3");
            db.JournalEntries.Add(header);
            db.JournalLines.Add(new JournalLine
            {
                JournalEntryId = header.Id,
                LineNumber = 1,
                AccountId = basics.CashAccount.Id,
                DebitPaisa = 0,
                CreditPaisa = 0
            });
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("CK_JournalLines_SingleDirection", exception.InnerException?.Message ?? string.Empty);
        }
    }

    [Fact]
    public async Task Customer_ledger_entry_must_be_debit_or_credit_but_not_both()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);
        var customer = TestData.CreateCustomer(basics);
        setup.Customers.Add(customer);
        await setup.SaveChangesAsync();

        await using var db = database.CreateContext();
        db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            CustomerId = customer.Id,
            EntryType = CustomerLedgerEntryType.Adjustment,
            DebitPaisa = 100,
            CreditPaisa = 100,
            BalanceAfterPaisa = 0
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_CustomerLedgerEntries_SingleDirection", exception.InnerException?.Message ?? string.Empty);
    }

    [Fact]
    public async Task Payment_purpose_must_match_direction()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);

        await using var db = database.CreateContext();
        db.Payments.Add(new Payment
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            DocumentNumber = "PAY-BAD-1",
            Purpose = PaymentPurpose.SaleReceipt,
            Direction = PaymentDirection.MoneyOut,
            PaymentMethodId = basics.CashMethod.Id,
            AmountPaisa = 500
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_Payments_PurposeDirection", exception.InnerException?.Message ?? string.Empty);
    }

    [Fact]
    public async Task Unique_indexes_protect_barcodes_and_the_single_base_unit()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);
        var first = await TestData.AddProductAsync(setup, basics, "SUGAR", "KG");
        var second = await TestData.AddProductAsync(setup, basics, "RICE", "BAG");

        setup.ProductBarcodes.Add(new ProductBarcode
        {
            ProductId = first.Product.Id,
            ProductUnitId = first.ProductUnit.Id,
            Barcode = "8964000000012",
            BarcodeType = BarcodeType.Ean13
        });
        await setup.SaveChangesAsync();

        await using (var db = database.CreateContext())
        {
            db.ProductBarcodes.Add(new ProductBarcode
            {
                ProductId = second.Product.Id,
                ProductUnitId = second.ProductUnit.Id,
                Barcode = "8964000000012",
                BarcodeType = BarcodeType.Ean13
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using (var db = database.CreateContext())
        {
            var pieces = new Unit { Code = "PCS", Name = "Piece", Symbol = "pc", Dimension = UnitDimension.Count };
            db.Units.Add(pieces);
            db.ProductUnits.Add(new ProductUnit
            {
                ProductId = first.Product.Id,
                UnitId = pieces.Id,
                ConversionNumerator = 1,
                ConversionDenominator = 1,
                IsBaseUnit = true
            });
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("ProductUnits", exception.InnerException?.Message ?? string.Empty);
        }
    }

    [Fact]
    public async Task Same_invoice_number_is_allowed_in_another_branch_but_not_in_the_same_branch()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await using var setup = database.CreateContext();
        var basics = await TestData.SeedBasicsAsync(setup);
        var secondBranch = new Branch
        {
            StoreId = basics.Store.Id,
            Code = "SECOND",
            Name = "Second Branch"
        };
        setup.Branches.Add(secondBranch);
        await setup.SaveChangesAsync();

        var mainSale = TestData.CreateValidSale(basics, customerId: null, "INV-000042");
        var secondSale = TestData.CreateValidSale(basics, customerId: null, "INV-000042", secondBranch.Id);

        setup.Sales.AddRange(mainSale, secondSale);
        await setup.SaveChangesAsync();

        await using (var verify = database.CreateContext())
        {
            Assert.Equal(2, await verify.Sales.CountAsync(x => x.DocumentNumber == "INV-000042"));
        }

        await using (var db = database.CreateContext())
        {
            db.Sales.Add(TestData.CreateValidSale(basics, customerId: null, "INV-000042"));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Contains("Sales", exception.InnerException?.Message ?? string.Empty);
        }
    }

    private static StockMovement NewMovement(Basics basics, Guid productId, long quantityIn, long quantityOut)
    {
        return new StockMovement
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            ProductId = productId,
            MovementType = StockMovementType.AdjustmentIncrease,
            QuantityInMilli = quantityIn,
            QuantityOutMilli = quantityOut,
            UnitCostMicroPaisa = 3_000_000_000,
            TotalCostPaisa = 300,
            BalanceAfterMilli = 1_000,
            SourceDocumentType = DocumentType.StockAdjustment
        };
    }

    private static async Task AssertSaleRejectedAsync(
        SqliteTestDatabase database,
        Basics basics,
        Action<Sale> mutate,
        string expectedCheckName)
    {
        await using var db = database.CreateContext();
        var sale = TestData.CreateValidSale(basics, customerId: null);
        mutate(sale);
        db.Sales.Add(sale);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains(expectedCheckName, exception.InnerException?.Message ?? string.Empty);
    }
}
