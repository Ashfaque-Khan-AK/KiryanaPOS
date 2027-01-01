using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Purchasing;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class FeatureWorkflowTests
{
    [Fact]
    public async Task Purchase_return_removes_current_average_cost_and_posts_price_variance()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Average Cost Supplier", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "RETURN-AVG", "PC", 30_000);

        var first = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "AVG-INVOICE-1",
            [new PurchaseLineRequest(product.Id, null, 5_000, 10_000, 0)],
            0,
            [],
            null)));
        var second = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "AVG-INVOICE-2",
            [new PurchaseLineRequest(product.Id, null, 5_000, 20_000, 0)],
            0,
            [],
            null)));

        var partial = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(first.Id,
                [new PurchaseReturnLineRequest(first.Items.Single().Id, 2_000)],
                "Supplier damaged return",
                null)));
        Assert.Equal(20_000, partial.GrandTotalPaisa);
        Assert.Equal(20_000, partial.CreditPaisa);
        Assert.Equal(30_000, partial.InventoryValueRemovedPaisa);
        Assert.Equal(-10_000, partial.PurchasePriceVariancePaisa);
        Assert.Equal("Posted", (await host.PurchasingAsync(service => service.GetPurchaseAsync(first.Id))).Status);

        await using (var db = host.CreateContext())
        {
            var balance = await db.StockBalances.SingleAsync(item => item.ProductId == product.Id);
            Assert.Equal(8_000, balance.QuantityMilli);
            Assert.Equal(15_000 * WeightedAverageCost.MicroPaisaPerPaisa, balance.AverageCostMicroPaisa);
            Assert.Equal(130_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            Assert.Equal(120_000, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(-130_000, await AccountBalanceAsync(db, "2000"));
            Assert.Equal(10_000, await AccountBalanceAsync(db, "4300"));
            await AssertJournalIntegrityAsync(db);
        }

        var firstRemainder = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(first.Id,
                [new PurchaseReturnLineRequest(first.Items.Single().Id, 3_000)],
                "Return remaining purchase quantity",
                null)));
        Assert.Equal(30_000, firstRemainder.GrandTotalPaisa);
        Assert.Equal(45_000, firstRemainder.InventoryValueRemovedPaisa);
        Assert.Equal(-15_000, firstRemainder.PurchasePriceVariancePaisa);
        Assert.Equal("Reversed", (await host.PurchasingAsync(service => service.GetPurchaseAsync(first.Id))).Status);

        var secondReturn = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(second.Id,
                [new PurchaseReturnLineRequest(second.Items.Single().Id, 5_000)],
                "Return all remaining goods",
                null)));
        Assert.Equal(100_000, secondReturn.GrandTotalPaisa);
        Assert.Equal(75_000, secondReturn.InventoryValueRemovedPaisa);
        Assert.Equal(25_000, secondReturn.PurchasePriceVariancePaisa);
        Assert.Equal("Reversed", (await host.PurchasingAsync(service => service.GetPurchaseAsync(second.Id))).Status);

        await using (var db = host.CreateContext())
        {
            var balance = await db.StockBalances.SingleAsync(item => item.ProductId == product.Id);
            Assert.Equal(0, balance.QuantityMilli);
            Assert.Equal(0, balance.AverageCostMicroPaisa);
            Assert.Equal(0, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            Assert.Equal(0, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(0, await AccountBalanceAsync(db, "2000"));
            Assert.Equal(0, await AccountBalanceAsync(db, "4300"));
            Assert.Equal(3, await db.PurchaseReturns.CountAsync());
            await AssertJournalIntegrityAsync(db);
        }
    }

    [Fact]
    public async Task Negotiated_purchase_return_credit_adjusts_variance_refund_cap_and_reverses_cleanly()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Negotiated Credit Supplier", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "NEG-CREDIT", "PC", 30_000);
        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "NEG-INVOICE-1",
            [new PurchaseLineRequest(product.Id, null, 10_000, 10_000, 0)],
            0,
            [],
            null)));
        var itemId = purchase.Items.Single().Id;

        var tooHigh = await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service =>
            service.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(
                purchase.Id,
                [new PurchaseReturnLineRequest(itemId, 4_000)],
                "Negotiated above calculated value",
                null,
                NegotiatedCreditPaisa: 40_001))));
        Assert.Equal("negotiated_credit_invalid", tooHigh.Code);
        await using (var db = host.CreateContext())
        {
            Assert.Equal(0, await db.PurchaseReturns.CountAsync());
            Assert.Equal(100_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            await AssertJournalIntegrityAsync(db);
        }

        var negotiated = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(
                purchase.Id,
                [new PurchaseReturnLineRequest(itemId, 4_000)],
                "Restocking fee negotiated",
                null,
                NegotiatedCreditPaisa: 35_000)));
        Assert.Equal(35_000, negotiated.GrandTotalPaisa);
        Assert.Equal(35_000, negotiated.CreditPaisa);
        Assert.Equal(0, negotiated.RefundReceivedPaisa);
        Assert.Equal(40_000, negotiated.InventoryValueRemovedPaisa);
        Assert.Equal(-5_000, negotiated.PurchasePriceVariancePaisa);
        await using (var db = host.CreateContext())
        {
            Assert.Equal(65_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            Assert.Equal(60_000, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(-65_000, await AccountBalanceAsync(db, "2000"));
            Assert.Equal(5_000, await AccountBalanceAsync(db, "4300"));
            var ledger = await db.SupplierLedgerEntries.SingleAsync(item =>
                item.DocumentType == DocumentType.PurchaseReturn && item.DocumentId == negotiated.Id);
            Assert.Equal(35_000, ledger.DebitPaisa);
            await AssertJournalIntegrityAsync(db);
        }

        var reversal = await host.PurchasingAsync(service => service.ReversePurchaseReturnAsync(
            negotiated.Id,
            new ReversePurchaseReturnRequest("Supplier corrected negotiation")));
        Assert.Equal(35_000, reversal.GrandTotalPaisa);
        await using (var db = host.CreateContext())
        {
            Assert.Equal(100_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            Assert.Equal(100_000, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(-100_000, await AccountBalanceAsync(db, "2000"));
            Assert.Equal(0, await AccountBalanceAsync(db, "4300"));
            await AssertJournalIntegrityAsync(db);
        }

        await host.PartyAsync(service => service.PaySupplierAsync(
            new PartyPaymentRequest(supplier.Id, bank.Id, 100_000, "NEG-SUP-PAY", null)));
        var negotiatedWithRefund = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(
                purchase.Id,
                [new PurchaseReturnLineRequest(itemId, 4_000)],
                "Negotiated with partial refund",
                null,
                bank.Id,
                20_000,
                "NEG-BANK-REF-1",
                35_000)));
        Assert.Equal(35_000, negotiatedWithRefund.GrandTotalPaisa);
        Assert.Equal(20_000, negotiatedWithRefund.RefundReceivedPaisa);
        Assert.Equal(15_000, negotiatedWithRefund.CreditPaisa);
        await using (var db = host.CreateContext())
        {
            Assert.Equal(-15_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            Assert.Equal(60_000, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(15_000, await AccountBalanceAsync(db, "2000"));
            Assert.Equal(5_000, await AccountBalanceAsync(db, "4300"));
            await AssertJournalIntegrityAsync(db);
        }
    }

    [Fact]
    public async Task Purchase_return_checks_cumulative_stock_for_duplicate_product_lines_and_rolls_back()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Duplicate Line Supplier", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "RETURN-DUP-LINES", "PC", 30_000);

        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "DUP-LINE-INVOICE",
            [
                new PurchaseLineRequest(product.Id, null, 5_000, 10_000, 0),
                new PurchaseLineRequest(product.Id, null, 5_000, 10_000, 0)
            ],
            0,
            [],
            null)));
        Assert.Equal(2, purchase.Items.Count);

        await host.InventoryAsync(service => service.CreateAdjustmentAsync(new CreateStockAdjustmentRequest(
            "Damage",
            "Four units damaged before supplier return",
            [new StockAdjustmentLineRequest(product.Id, 4_000)])));

        var failure = await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service =>
            service.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(purchase.Id,
                purchase.Items.Select(item => new PurchaseReturnLineRequest(item.Id, 5_000)).ToArray(),
                "Attempt to return more than stock on hand",
                null))));
        Assert.Equal("insufficient_stock", failure.Code);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(0, await db.PurchaseReturns.CountAsync());
            Assert.Equal(0, await db.StockMovements.CountAsync(item => item.MovementType == StockMovementType.PurchaseReturn));
            var balance = await db.StockBalances.SingleAsync(item => item.ProductId == product.Id);
            Assert.Equal(6_000, balance.QuantityMilli);
            Assert.Equal(PurchaseStatus.Posted, (await db.Purchases.SingleAsync(item => item.Id == purchase.Id)).Status);
            await AssertJournalIntegrityAsync(db);
        }
    }

    [Fact]
    public async Task Held_bill_lifecycle_has_no_posting_effect_and_resumes_to_a_completed_sale()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Held Bill Customer", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "HELD-1", "PC", 30_000, 10_000, 10_000);

        int journalCount;
        int movementCount;
        await using (var db = host.CreateContext())
        {
            journalCount = await db.JournalEntries.CountAsync();
            movementCount = await db.StockMovements.CountAsync();
        }

        var held = await host.SalesAsync(service => service.HoldSaleAsync(new CreateHeldSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, null, 2_000, null, 10_000)],
            5_000,
            "Customer stepped away")));
        Assert.Equal("Held", held.Status);
        Assert.Equal(10_000, held.Items.Single().LineDiscountPaisa);
        Assert.Equal(5_000, held.InvoiceDiscountPaisa);
        Assert.Equal(45_000, held.GrandTotalPaisa);
        Assert.Contains(await host.SalesAsync(service => service.GetHeldSalesAsync()), item => item.Id == held.Id);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(journalCount, await db.JournalEntries.CountAsync());
            Assert.Equal(movementCount, await db.StockMovements.CountAsync());
            Assert.Equal(0, await db.Sales.CountAsync());
            Assert.Equal(10_000, (await db.StockBalances.SingleAsync(item => item.ProductId == product.Id)).QuantityMilli);
            Assert.Equal(0, (await db.Customers.SingleAsync(item => item.Id == customer.Id)).BalancePaisa);
        }

        var prematureCheckout = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                customer.Id,
                [new SaleLineRequest(product.Id, null, 2_000, null, 10_000)],
                5_000,
                [],
                null,
                held.Id))));
        Assert.Equal("held_sale_invalid", prematureCheckout.Code);

        var resumed = await host.SalesAsync(service => service.ResumeHeldSaleAsync(held.Id));
        Assert.Equal("Resumed", resumed.Status);

        await using (var db = host.CreateContext())
        {
            var baseUnitId = await db.ProductUnits.Where(item => item.ProductId == product.Id && item.IsBaseUnit)
                .Select(item => item.Id).SingleAsync();
            var price = await db.ProductPrices.SingleAsync(item => item.ProductUnitId == baseUnitId && item.IsActive);
            price.AmountPaisa = 50_000;
            await db.SaveChangesAsync();
        }

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, null, 2_000, null, 10_000)],
            5_000,
            [],
            null,
            held.Id)));
        Assert.Equal(45_000, sale.GrandTotalPaisa);
        Assert.Equal(30_000, sale.Items.Single().UnitPricePaisa);
        Assert.Equal(45_000, sale.CreditPaisa);
        Assert.Equal(0, sale.PaidTotalPaisa);
        Assert.DoesNotContain(await host.SalesAsync(service => service.GetHeldSalesAsync()), item => item.Id == held.Id);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(HeldSaleStatus.Completed, (await db.HeldSales.SingleAsync(item => item.Id == held.Id)).Status);
            Assert.Equal(8_000, (await db.StockBalances.SingleAsync(item => item.ProductId == product.Id)).QuantityMilli);
            Assert.Equal(45_000, (await db.Customers.SingleAsync(item => item.Id == customer.Id)).BalancePaisa);
            Assert.Equal(45_000, await AccountBalanceAsync(db, "1100"));
            Assert.Equal(80_000, await AccountBalanceAsync(db, "1200"));
            await AssertJournalIntegrityAsync(db);
        }

        var replay = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                customer.Id,
                [new SaleLineRequest(product.Id, null, 2_000, null, 10_000)],
                5_000,
                [],
                null,
                held.Id))));
        Assert.Equal("held_sale_invalid", replay.Code);

        var heldToVoid = await host.SalesAsync(service => service.HoldSaleAsync(new CreateHeldSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            null)));
        await host.SalesAsync(async service =>
        {
            await service.VoidHeldSaleAsync(heldToVoid.Id);
            return true;
        });
        await using (var db = host.CreateContext())
        {
            Assert.Equal(HeldSaleStatus.Voided, (await db.HeldSales.SingleAsync(item => item.Id == heldToVoid.Id)).Status);
        }
        Assert.DoesNotContain(await host.SalesAsync(service => service.GetHeldSalesAsync()), item => item.Id == heldToVoid.Id);
        var resumeVoided = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.ResumeHeldSaleAsync(heldToVoid.Id)));
        Assert.Equal("held_sale_expired", resumeVoided.Code);
    }

    [Fact]
    public async Task Credit_sale_return_caps_external_refund_and_posts_remainder_to_customer_credit()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var bank = bootstrap.PaymentMethods.Single(method => method.Code == "BANK");
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Refund Cap Customer", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "REFUND-CAP", "PC", 10_000, 1_000, 5_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 4_000, null, "sale-payment")],
            null)));
        Assert.Equal(6_000, sale.CreditPaisa);

        var returned = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(sale.Items.Single().Id, 1_000)],
            "Full return after partial payment",
            bank.Id,
            "refund-payment",
            null)));

        Assert.Equal(10_000, returned.GrandTotalPaisa);
        Assert.Equal(4_000, returned.RefundedPaisa);
        Assert.Equal(6_000, returned.CreditPaisa);
        await using var db = host.CreateContext();
        Assert.Equal(0, (await db.Customers.SingleAsync(item => item.Id == customer.Id)).BalancePaisa);
        Assert.Equal(0, await AccountBalanceAsync(db, "1020"));
        Assert.Equal(0, await AccountBalanceAsync(db, "1100"));
        await AssertJournalIntegrityAsync(db);
    }

    [Fact]
    public async Task Barcode_lookup_rejects_an_inactive_product()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var categoryId = bootstrap.Categories.FirstOrDefault()?.Id;
        var created = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null, "BARCODE-INACTIVE", "Barcode Inactive Product", categoryId, unit.Id, 10_000, 0, 0, true,
            0, 0, null, "890000000099")));

        var match = await host.CatalogAsync(service => service.FindProductByBarcodeAsync("890000000099"));
        Assert.Equal(created.Id, match.Product.Id);
        Assert.Equal(unit.Id, match.Unit.UnitId);

        await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            created.Id, "BARCODE-INACTIVE", "Barcode Inactive Product", categoryId, unit.Id, 10_000, 0, 0, false,
            0, 0, null, null)));

        var failure = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.FindProductByBarcodeAsync("890000000099")));
        Assert.Equal("not_found", failure.Code);
    }

    private static async Task<SaveProductResultDto> CreateProductAsync(
        PosTestHost host,
        BootstrapDto bootstrap,
        string sku,
        string unitCode,
        long salePricePaisa,
        long openingQuantityMilli = 0,
        long openingUnitCostPaisa = 0)
    {
        var unit = bootstrap.Units.Single(item => item.Code == unitCode);
        return await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            sku,
            "Product " + sku,
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            salePricePaisa,
            0,
            0,
            true,
            openingQuantityMilli,
            openingUnitCostPaisa)));
    }

    private static async Task<long> AccountBalanceAsync(KiryanaDbContext db, string accountCode)
    {
        var accountId = await db.Accounts
            .Where(account => account.Code == accountCode)
            .Select(account => account.Id)
            .SingleAsync();
        return await db.JournalLines
            .Where(line => line.AccountId == accountId)
            .SumAsync(line => (long?)(line.DebitPaisa - line.CreditPaisa)) ?? 0;
    }

    private static async Task AssertJournalIntegrityAsync(KiryanaDbContext db)
    {
        var entries = await db.JournalEntries
            .Select(entry => new
            {
                entry.TotalDebitPaisa,
                entry.TotalCreditPaisa,
                LinesDebit = db.JournalLines.Where(line => line.JournalEntryId == entry.Id).Sum(line => (long?)line.DebitPaisa) ?? 0,
                LinesCredit = db.JournalLines.Where(line => line.JournalEntryId == entry.Id).Sum(line => (long?)line.CreditPaisa) ?? 0
            })
            .ToListAsync();
        Assert.All(entries, entry =>
        {
            Assert.Equal(entry.TotalDebitPaisa, entry.TotalCreditPaisa);
            Assert.Equal(entry.TotalDebitPaisa, entry.LinesDebit);
            Assert.Equal(entry.TotalCreditPaisa, entry.LinesCredit);
        });
    }
}
