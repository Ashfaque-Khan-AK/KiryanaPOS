using System.Globalization;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.IntegrationTests.Infrastructure;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class WorkflowTests
{
    [Fact]
    public async Task Seeding_is_idempotent_and_creates_local_operating_baseline()
    {
        await using var host = await PosTestHost.CreateAsync();
        await host.SeedAsync();

        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        await using var db = host.CreateContext();

        Assert.Equal(1, await db.Stores.CountAsync());
        Assert.Equal(1, await db.Branches.CountAsync());
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(2, await db.Roles.CountAsync());
        Assert.Equal(50, await db.Permissions.CountAsync());
        Assert.Equal(24, await db.Accounts.CountAsync());
        Assert.Equal(6, await db.Units.CountAsync());
        Assert.Equal(6, await db.Categories.CountAsync());
        Assert.Equal(4, await db.PaymentMethods.CountAsync());
        Assert.Equal(5, await db.ExpenseCategories.CountAsync());
        Assert.Equal(1, await db.CashSessions.CountAsync());

        var year = bootstrap.Store.BusinessDate[..4];
        Assert.Equal("MAIN", bootstrap.Store.StoreCode);
        Assert.Equal("MAIN", bootstrap.Store.BranchCode);
        Assert.Equal("PKR", bootstrap.Store.CurrencyCode);
        Assert.Equal("Store Owner", bootstrap.Store.OperatorName);
        Assert.NotNull(bootstrap.Store.OpenCashSession);
        Assert.Equal($"CS-{year}-000001", bootstrap.Store.OpenCashSession!.DocumentNumber);
        Assert.Equal(0, bootstrap.Store.OpenCashSession.OpeningFloatPaisa);
        Assert.Equal(0, bootstrap.Store.OpenCashSession.ExpectedCashPaisa);
        Assert.Contains(bootstrap.PaymentMethods, method => method.Code == "CASH" && method.IsCashDrawer);
        Assert.Equal(6, bootstrap.Units.Count);
        Assert.Equal(6, bootstrap.Categories.Count);
        Assert.Empty(bootstrap.Customers);
        Assert.Empty(bootstrap.Suppliers);
    }

    [Fact]
    public async Task Purchase_capitalizes_cost_updates_weighted_average_and_reconciles_supplier_ledger()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var year = bootstrap.Store.BusinessDate[..4];
        var bank = bootstrap.PaymentMethods.Single(method => method.Code == "BANK");
        var product = await CreateProductAsync(host, bootstrap, "SUGAR-1KG", salePricePaisa: 15_000, openingQuantityMilli: 5_000, openingUnitCostPaisa: 10_000);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(50_000, await DebitBalanceAsync(db, "1200"));
            Assert.Equal(-50_000, await DebitBalanceAsync(db, "3100"));
            Assert.Equal(1, await db.StockMovements.CountAsync());
            Assert.Equal("ADJ-" + year + "-000001", await db.StockAdjustments.Select(item => item.DocumentNumber).SingleAsync());
        }

        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Wholesale Traders", "03001234567", "Lahore", 200_000, true)));
        Assert.Equal("SUP-0001", supplier.Code);

        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(
            new CreatePurchaseRequest(
                supplier.Id,
                "SI-100",
                [new PurchaseLineRequest(product.Id, null, 10_000, 12_000, 2_000)],
                3_000,
                [new TenderRequest(bank.Id, 50_000, null, null)],
                "First purchase")));

        Assert.Equal($"PUR-{year}-000001", purchase.DocumentNumber);
        Assert.Equal("SI-100", purchase.SupplierInvoiceNumber);
        Assert.Equal(120_000, purchase.GrossTotalPaisa);
        Assert.Equal(2_000, purchase.LineDiscountTotalPaisa);
        Assert.Equal(3_000, purchase.InvoiceDiscountPaisa);
        Assert.Equal(0, purchase.TaxTotalPaisa);
        Assert.Equal(115_000, purchase.GrandTotalPaisa);
        Assert.Equal(50_000, purchase.PaidTotalPaisa);
        Assert.Equal(0, purchase.AdvanceAppliedPaisa);
        Assert.Equal(65_000, purchase.CreditPaisa);
        var purchaseItem = Assert.Single(purchase.Items);
        Assert.Equal(118_000, purchaseItem.LineTotalPaisa);
        Assert.Equal(11_500_000_000, purchaseItem.BaseUnitCostMicroPaisa);
        var purchasePayment = Assert.Single(purchase.Payments);
        Assert.Equal($"PAY-{year}-000001", purchasePayment.DocumentNumber);
        Assert.Equal("SupplierPayment", purchasePayment.Purpose);
        Assert.Equal("Bank Transfer", purchasePayment.MethodName);
        Assert.Equal(50_000, purchasePayment.AmountPaisa);

        var products = await host.CatalogAsync(service => service.GetProductsAsync());
        var updated = Assert.Single(products);
        Assert.Equal(15_000, updated.StockQuantityMilli);
        Assert.Equal(11_000, updated.AverageCostPaisa);
        Assert.Equal(165_000, updated.StockValuePaisa);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(165_000, await DebitBalanceAsync(db, "1200"));
            Assert.Equal(-50_000, await DebitBalanceAsync(db, "3100"));
            Assert.Equal(-65_000, await DebitBalanceAsync(db, "2000"));
            Assert.Equal(-50_000, await DebitBalanceAsync(db, "1020"));
            AssertSupplierLedgerReconciles(db, supplier.Id, 65_000);
            await AssertJournalsBalancedAsync(db);
            var movement = await db.StockMovements.SingleAsync(item => item.MovementType == StockMovementType.Purchase);
            Assert.Equal(115_000, movement.TotalCostPaisa);
            Assert.Equal(15_000, movement.BalanceAfterMilli);
        }

        var duplicate = await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service => service.CreatePurchaseAsync(
            new CreatePurchaseRequest(
                supplier.Id,
                "SI-100",
                [new PurchaseLineRequest(product.Id, null, 1_000, 12_000, 0)],
                0,
                [],
                null))));
        Assert.Equal("supplier_invoice_duplicate", duplicate.Code);
        Assert.Equal(409, duplicate.StatusCode);

        var settlement = await host.PartyAsync(service => service.PaySupplierAsync(
            new PartyPaymentRequest(supplier.Id, bank.Id, 65_000, null, "Settle invoice")));
        Assert.Equal($"PAY-{year}-000002", settlement.DocumentNumber);
        Assert.Equal(0, settlement.NewPartyBalancePaisa);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(0, await DebitBalanceAsync(db, "2000"));
            Assert.Equal(-115_000, await DebitBalanceAsync(db, "1020"));
            AssertSupplierLedgerReconciles(db, supplier.Id, 0);
            await AssertJournalsBalancedAsync(db);
        }
    }

    [Fact]
    public async Task Sale_with_advance_change_and_returns_reconciles_inventory_ledgers_and_documents()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var year = bootstrap.Store.BusinessDate[..4];
        var bank = bootstrap.PaymentMethods.Single(method => method.Code == "BANK");
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "TEA-1KG", salePricePaisa: 15_000, openingQuantityMilli: 10_000, openingUnitCostPaisa: 10_000, taxRateBasisPoints: 1_700);
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Ahmed Khan", "03001112233", "Multan", 100_000, true)));

        var advance = await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(customer.Id, bank.Id, 20_000, null, "Advance deposit")));
        Assert.Equal(-20_000, advance.NewPartyBalancePaisa);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(
                customer.Id,
                [new SaleLineRequest(product.Id, null, 3_000, null, 0)],
                1_500,
                [new TenderRequest(cash.Id, 20_000, 25_000, null)],
                "Credit with advance")));

        Assert.Equal($"INV-{year}-000001", sale.DocumentNumber);
        Assert.Equal(45_000, sale.SubtotalPaisa);
        Assert.Equal(1_500, sale.InvoiceDiscountPaisa);
        Assert.Equal(7_650, sale.TaxTotalPaisa);
        Assert.Equal(51_150, sale.GrandTotalPaisa);
        Assert.Equal(20_000, sale.PaidTotalPaisa);
        Assert.Equal(20_000, sale.AdvanceAppliedPaisa);
        Assert.Equal(11_150, sale.CreditPaisa);
        Assert.Equal(5_000, sale.ChangePaisa);
        Assert.Equal(30_000, sale.CostOfGoodsSoldPaisa);
        var saleItem = Assert.Single(sale.Items);
        Assert.Equal(10_000_000_000, saleItem.UnitCostMicroPaisa);
        Assert.Equal(30_000, saleItem.CostOfGoodsSoldPaisa);
        Assert.Equal(3_000, saleItem.ReturnableQuantityMilli);
        var salePayment = Assert.Single(sale.Payments);
        Assert.Equal($"PAY-{year}-000002", salePayment.DocumentNumber);
        Assert.Equal(20_000, salePayment.AmountPaisa);
        Assert.Equal(25_000, salePayment.TenderedAmountPaisa);
        Assert.True(salePayment.IsCashDrawer);

        var cashStatus = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.True(cashStatus.IsOpen);
        Assert.Equal(20_000, cashStatus.ExpectedCashPaisa);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(11_150, await DebitBalanceAsync(db, "1100"));
            Assert.Equal(70_000, await DebitBalanceAsync(db, "1200"));
            Assert.Equal(-43_500, await DebitBalanceAsync(db, "4000"));
            Assert.Equal(-7_650, await DebitBalanceAsync(db, "2100"));
            Assert.Equal(30_000, await DebitBalanceAsync(db, "5000"));
            Assert.Equal(20_000, await DebitBalanceAsync(db, "1000"));
            Assert.Equal(20_000, await DebitBalanceAsync(db, "1020"));
            await AssertCustomerLedgerReconcilesAsync(db, customer.Id, 11_150);
            await AssertJournalsBalancedAsync(db);
            var balance = await db.StockBalances.Select(item => new { item.QuantityMilli, item.AverageCostMicroPaisa }).SingleAsync();
            Assert.Equal(7_000, balance.QuantityMilli);
            Assert.Equal(10_000_000_000, balance.AverageCostMicroPaisa);
        }

        var creditReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(
            new CreateSaleReturnRequest(
                sale.Id,
                [new SaleReturnLineRequest(saleItem.Id, 1_000, true)],
                "Customer changed mind",
                null,
                null,
                null)));

        Assert.Equal($"SR-{year}-000001", creditReturn.DocumentNumber);
        Assert.Equal(17_050, creditReturn.GrandTotalPaisa);
        Assert.Equal(0, creditReturn.RefundedPaisa);
        Assert.Equal(17_050, creditReturn.CreditPaisa);
        Assert.Equal(10_000, creditReturn.InventoryCostRestoredPaisa);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(-5_900, await DebitBalanceAsync(db, "1100"));
            await AssertCustomerLedgerReconcilesAsync(db, customer.Id, -5_900);
            var saleRow = await db.Sales.SingleAsync();
            Assert.Equal(SaleStatus.Posted, saleRow.Status);
            await AssertJournalsBalancedAsync(db);
        }

        var cashReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(
            new CreateSaleReturnRequest(
                sale.Id,
                [new SaleReturnLineRequest(saleItem.Id, 2_000, false)],
                "Damaged goods",
                bank.Id,
                null,
                "Refunded by bank transfer")));

        Assert.Equal($"SR-{year}-000002", cashReturn.DocumentNumber);
        Assert.Equal(34_100, cashReturn.GrandTotalPaisa);
        Assert.Equal(34_100, cashReturn.RefundedPaisa);
        Assert.Equal(0, cashReturn.CreditPaisa);
        Assert.Equal(0, cashReturn.InventoryCostRestoredPaisa);

        var detail = await host.SalesAsync(service => service.GetSaleAsync(sale.Id));
        Assert.Equal("Reversed", detail.Status);
        Assert.Equal(0, detail.Items.Single().ReturnableQuantityMilli);
        Assert.Equal(3_000, detail.Items.Single().ReturnedQuantityMilli);

        var finalProducts = await host.CatalogAsync(service => service.GetProductsAsync());
        var finalProduct = Assert.Single(finalProducts);
        Assert.Equal(8_000, finalProduct.StockQuantityMilli);
        Assert.Equal(10_000, finalProduct.AverageCostPaisa);
        Assert.Equal(80_000, finalProduct.StockValuePaisa);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(20_000, await DebitBalanceAsync(db, "1000"));
            Assert.Equal(-14_100, await DebitBalanceAsync(db, "1020"));
            Assert.Equal(-5_900, await DebitBalanceAsync(db, "1100"));
            Assert.Equal(80_000, await DebitBalanceAsync(db, "1200"));
            Assert.Equal(-43_500, await DebitBalanceAsync(db, "4000"));
            Assert.Equal(43_500, await DebitBalanceAsync(db, "4100"));
            Assert.Equal(0, await DebitBalanceAsync(db, "2100"));
            Assert.Equal(20_000, await DebitBalanceAsync(db, "5000"));
            await AssertCustomerLedgerReconcilesAsync(db, customer.Id, -5_900);
            await AssertJournalsBalancedAsync(db);
            Assert.Equal(2, await db.SaleReturns.CountAsync());
            Assert.Equal(1, await db.StockMovements.CountAsync(item => item.MovementType == StockMovementType.SaleReturn));
            Assert.Equal("PAY-" + year + "-000003", await db.Payments.Where(item => item.Purpose == PaymentPurpose.SaleRefund).Select(item => item.DocumentNumber).SingleAsync());
        }
    }

    [Fact]
    public async Task Validation_failures_roll_back_and_do_not_consume_document_numbers()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var year = bootstrap.Store.BusinessDate[..4];
        var bank = bootstrap.PaymentMethods.Single(method => method.Code == "BANK");
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "RICE-1KG", salePricePaisa: 10_000, openingQuantityMilli: 2_000, openingUnitCostPaisa: 5_000);
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Limited Customer", null, null, 0, true)));

        var duplicateSku = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service => service.SaveProductAsync(
            new SaveProductRequest(null, "rice-1kg", "Duplicate", null, bootstrap.Units[0].Id, 1_000, 0, 0, true))));
        Assert.Equal("sku_duplicate", duplicateSku.Code);

        var creditLimit = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(customer.Id, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [], null))));
        Assert.Equal("credit_limit_exceeded", creditLimit.Code);

        var walkInCredit = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [], null))));
        Assert.Equal("credit_requires_customer", walkInCredit.Code);

        var overTender = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [new TenderRequest(bank.Id, 10_000, 12_000, null)], null))));
        Assert.Equal("non_cash_tender_invalid", overTender.Code);

        var shortTender = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [new TenderRequest(cash.Id, 10_000, 5_000, null)], null))));
        Assert.Equal("tender_insufficient", shortTender.Code);

        var overPayment = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [new TenderRequest(cash.Id, 12_000, null, null)], null))));
        Assert.Equal("payment_exceeds_total", overPayment.Code);

        var tooMuchStock = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 3_000, null, 0)], 0, [new TenderRequest(cash.Id, 30_000, null, null)], null))));
        Assert.Equal("insufficient_stock", tooMuchStock.Code);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(0, await db.Sales.CountAsync());
            var balance = await db.StockBalances.SingleAsync();
            Assert.Equal(2_000, balance.QuantityMilli);
            Assert.False(await db.NumberSequences.AnyAsync(item => item.DocumentType == DocumentType.Sale));
        }

        var updatedCustomer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(customer.Id, customer.Code, customer.Name, null, null, 10_000, true)));
        var creditSale = await host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(updatedCustomer.Id, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [], null)));
        Assert.Equal($"INV-{year}-000001", creditSale.DocumentNumber);
        Assert.Equal(10_000, creditSale.CreditPaisa);
        Assert.Equal(0, creditSale.PaidTotalPaisa);

        var receipt = await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(updatedCustomer.Id, bank.Id, 4_000, null, "Part payment")));
        Assert.Equal(6_000, receipt.NewPartyBalancePaisa);

        var cashSale = await host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [new TenderRequest(cash.Id, 10_000, 10_000, null)], null)));
        Assert.Equal($"INV-{year}-000002", cashSale.DocumentNumber);
        Assert.Equal(10_000, cashSale.PaidTotalPaisa);

        var soldOut = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [new TenderRequest(cash.Id, 10_000, null, null)], null))));
        Assert.Equal("insufficient_stock", soldOut.Code);

        var walkInReturn = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleReturnAsync(
            new CreateSaleReturnRequest(
                cashSale.Id,
                [new SaleReturnLineRequest(cashSale.Items.Single().Id, 500, true)],
                "No refund method",
                null,
                null,
                null))));
        Assert.Equal("walk_in_refund_required", walkInReturn.Code);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(2, await db.Sales.CountAsync());
            Assert.Equal(0, await db.NumberSequences.Where(item => item.DocumentType == DocumentType.SaleReturn).SumAsync(item => item.NextNumber - 1));
            await AssertCustomerLedgerReconcilesAsync(db, customer.Id, 6_000);
            await AssertJournalsBalancedAsync(db);
        }
    }

    [Fact]
    public async Task Cash_session_close_posts_variance_expense_and_reopen_tracks_float()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var year = bootstrap.Store.BusinessDate[..4];
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "MILK-1L", salePricePaisa: 5_000, openingQuantityMilli: 5_000, openingUnitCostPaisa: 4_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 1_000, null, 0)], 0, [new TenderRequest(cash.Id, 5_000, null, null)], null)));
        Assert.Equal(5_000, sale.GrandTotalPaisa);

        var status = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(5_000, status.ExpectedCashPaisa);
        var category = status.ExpenseCategories.Single(item => item.Code == "OTHER");
        var expense = await host.CashAsync(service => service.CreateExpenseAsync(
            new CreateExpenseRequest(category.Id, cash.Id, 1_200, "Cleaning supplies", "Local shop", null)));
        Assert.Equal($"EXP-{year}-000001", expense.DocumentNumber);

        status = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(3_800, status.ExpectedCashPaisa);
        Assert.Contains(status.Transactions, item => item.TransactionType == "ExpensePayment" && item.AmountPaisa == 1_200 && item.Direction == "Out");

        var overdrawExpense = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service => service.CreateExpenseAsync(
            new CreateExpenseRequest(category.Id, cash.Id, 3_900, "Too large", null, null))));
        Assert.Equal("insufficient_cash", overdrawExpense.Code);
        status = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(3_800, status.ExpectedCashPaisa);

        var closed = await host.CashAsync(service => service.CloseSessionAsync(new CloseCashSessionRequest(3_500, "Evening count")));
        Assert.False(closed.IsOpen);
        Assert.Null(closed.SessionId);

        await using (var db = host.CreateContext())
        {
            var session = await db.CashSessions.SingleAsync();
            Assert.Equal(CashSessionStatus.Closed, session.Status);
            Assert.Equal(3_800, session.ExpectedCashPaisa);
            Assert.Equal(3_500, session.CountedCashPaisa);
            Assert.Equal(-300, session.DifferencePaisa);
            Assert.Equal(3_500, await DebitBalanceAsync(db, "1000"));
            Assert.Equal(300, await DebitBalanceAsync(db, "5200"));
            Assert.Equal(1_200, await DebitBalanceAsync(db, "6400"));
            Assert.Equal(-5_000, await DebitBalanceAsync(db, "4000"));
            Assert.Equal(4_000, await DebitBalanceAsync(db, "5000"));
            await AssertJournalsBalancedAsync(db);

            var shortage = await db.JournalEntries
                .Where(item => item.SourceDocumentType == DocumentType.CashSession)
                .Select(item => new { item.DocumentNumber, item.Description, item.TotalDebitPaisa })
                .SingleAsync();
            Assert.StartsWith($"JV-{year}-", shortage.DocumentNumber);
            Assert.Equal(300, shortage.TotalDebitPaisa);
            Assert.Contains("shortage", shortage.Description, StringComparison.OrdinalIgnoreCase);
        }

        var reopenWithoutSession = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service => service.CloseSessionAsync(
            new CloseCashSessionRequest(0, null))));
        Assert.Equal("cash_session_not_open", reopenWithoutSession.Code);

        var tooSmallFloat = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service => service.OpenSessionAsync(
            new OpenCashSessionRequest(-1, null))));
        Assert.Equal("amount_invalid", tooSmallFloat.Code);

        var reopened = await host.CashAsync(service => service.OpenSessionAsync(new OpenCashSessionRequest(1_000, "Morning float")));
        Assert.True(reopened.IsOpen);
        Assert.Equal($"CS-{year}-000002", reopened.DocumentNumber);
        Assert.Equal(1_000, reopened.ExpectedCashPaisa);
        Assert.Contains(reopened.Transactions, item => item.TransactionType == "OpeningFloat" && item.AmountPaisa == 1_000);

        var doubleOpen = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service => service.OpenSessionAsync(
            new OpenCashSessionRequest(500, null))));
        Assert.Equal("cash_session_open", doubleOpen.Code);

        var exactClose = await host.CashAsync(service => service.CloseSessionAsync(new CloseCashSessionRequest(1_000, "Exact")));
        Assert.False(exactClose.IsOpen);
        await using (var db = host.CreateContext())
        {
            Assert.Equal(2, await db.CashSessions.CountAsync());
            Assert.Equal(2, await db.JournalEntries.CountAsync(item => item.SourceDocumentType == DocumentType.CashSession));
            Assert.Equal(4_500, await DebitBalanceAsync(db, "1000"));
            Assert.Equal(-1_000, await DebitBalanceAsync(db, "3000"));
            await AssertJournalsBalancedAsync(db);
        }
    }

    [Fact]
    public async Task Purchase_and_supplier_cash_payments_reject_overdrawn_drawer_without_postings()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "RICE-5KG", salePricePaisa: 12_000, openingQuantityMilli: 5_000, openingUnitCostPaisa: 10_000);
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Cash Supplier", null, null, 200_000, true)));

        var overdrawPurchase = await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service => service.CreatePurchaseAsync(
            new CreatePurchaseRequest(
                supplier.Id,
                "CASH-OVERDRAW-1",
                [new PurchaseLineRequest(product.Id, null, 2_000, 10_000, 0)],
                0,
                [new TenderRequest(cash.Id, 20_000, null, null)],
                null))));
        Assert.Equal("insufficient_cash", overdrawPurchase.Code);

        var overdrawSupplierPayment = await Assert.ThrowsAsync<AppException>(() => host.PartyAsync(service => service.PaySupplierAsync(
            new PartyPaymentRequest(supplier.Id, cash.Id, 500, null, null))));
        Assert.Equal("insufficient_cash", overdrawSupplierPayment.Code);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(0, await db.Purchases.CountAsync());
            Assert.Equal(0, await db.Payments.CountAsync());
            Assert.Equal(0, await db.CashTransactions.CountAsync());
            Assert.Equal(5_000, await db.StockBalances.SumAsync(item => item.QuantityMilli));
            await AssertJournalsBalancedAsync(db);
        }
    }

    [Fact]
    public async Task Dashboard_and_report_totals_match_posted_documents_and_trial_balance_balances()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var businessDate = DateOnly.ParseExact(bootstrap.Store.BusinessDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "FLOUR-1KG", salePricePaisa: 15_000, openingQuantityMilli: 10_000, openingUnitCostPaisa: 10_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(null, [new SaleLineRequest(product.Id, null, 2_000, null, 0)], 0, [new TenderRequest(cash.Id, 30_000, null, null)], null)));
        var saleReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(
            new CreateSaleReturnRequest(
                sale.Id,
                [new SaleReturnLineRequest(sale.Items.Single().Id, 1_000, true)],
                "Returned flour",
                cash.Id,
                null,
                null)));
        Assert.Equal(15_000, saleReturn.RefundedPaisa);

        var cashStatus = await host.CashAsync(service => service.GetCashStatusAsync());
        var expenseCategory = cashStatus.ExpenseCategories.Single(item => item.Code == "OTHER");
        await host.CashAsync(service => service.CreateExpenseAsync(
            new CreateExpenseRequest(expenseCategory.Id, cash.Id, 500, "Tea for staff", null, null)));

        var overdrawRefund = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleReturnAsync(
            new CreateSaleReturnRequest(
                sale.Id,
                [new SaleReturnLineRequest(sale.Items.Single().Id, 1_000, true)],
                "Second return should fail",
                cash.Id,
                null,
                null))));
        Assert.Equal("insufficient_cash", overdrawRefund.Code);

        var dashboard = await host.ReportsAsync(service => service.GetDashboardAsync());
        Assert.Equal(30_000, dashboard.TodaySalesPaisa);
        Assert.Equal(15_000, dashboard.TodayReturnsPaisa);
        Assert.Equal(1, dashboard.TodaySaleCount);
        Assert.Equal(15_000, dashboard.MonthRevenuePaisa);
        Assert.Equal(5_000, dashboard.MonthGrossProfitPaisa);
        Assert.Equal(0, dashboard.ReceivablesPaisa);
        Assert.Equal(0, dashboard.PayablesPaisa);
        Assert.Equal(90_000, dashboard.InventoryValuePaisa);
        Assert.Equal(14_500, dashboard.CashInDrawerPaisa);
        Assert.True(dashboard.CashSessionOpen);
        Assert.Single(dashboard.RecentSales);
        Assert.Single(dashboard.TopProducts);
        Assert.Equal(15_000, dashboard.TopProducts[0].RevenuePaisa);
        Assert.Equal(1_000, dashboard.TopProducts[0].QuantityMilli);

        var report = await host.ReportsAsync(service => service.GetReportAsync(businessDate.AddDays(-1), businessDate.AddDays(1)));
        Assert.Equal(30_000, report.TotalSalesPaisa);
        Assert.Equal(15_000, report.TotalReturnsPaisa);
        Assert.Equal(15_000, report.NetRevenuePaisa);
        Assert.Equal(10_000, report.TotalCogsPaisa);
        Assert.Equal(5_000, report.GrossProfitPaisa);
        Assert.Equal(500, report.TotalExpensesPaisa);
        Assert.Equal(4_500, report.NetProfitPaisa);
        Assert.Equal(90_000, report.InventoryValuePaisa);
        Assert.Equal(3, report.DailySales.Count);
        Assert.Equal(130_000, report.TrialBalance.Sum(row => row.DebitBalancePaisa));
        Assert.Equal(130_000, report.TrialBalance.Sum(row => row.CreditBalancePaisa));
        var statements = Assert.IsType<KiryanaPOS.Contracts.Reports.FinancialStatementsDto>(report.FinancialStatements);
        Assert.Equal(15_000, statements.TotalIncomePaisa);
        Assert.Equal(10_500, statements.TotalExpensesPaisa);
        Assert.Equal(4_500, statements.NetIncomePaisa);
        Assert.Equal(104_500, statements.TotalAssetsPaisa);
        Assert.Equal(statements.TotalAssetsPaisa, statements.TotalLiabilitiesPaisa + statements.TotalEquityPaisa);
        var cashSummary = Assert.Single(report.PaymentMethods);
        Assert.Equal("Cash", cashSummary.MethodName);
        Assert.Equal(30_000, cashSummary.MoneyInPaisa);
        Assert.Equal(15_500, cashSummary.MoneyOutPaisa);
        Assert.Equal(14_500, cashSummary.NetPaisa);

        var todayRow = report.DailySales.Single(row => row.Date == bootstrap.Store.BusinessDate);
        Assert.Equal(30_000, todayRow.SalesPaisa);
        Assert.Equal(15_000, todayRow.ReturnsPaisa);
        Assert.Equal(15_000, todayRow.NetRevenuePaisa);
        Assert.Equal(5_000, todayRow.GrossProfitPaisa);
    }

    [Fact]
    public async Task Discounted_sale_and_partial_return_reconcile_in_top_product_report()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var date = DateOnly.ParseExact(bootstrap.Store.BusinessDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "REPORT-DISCOUNT", 15_000, 5_000, 10_000);
        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(null,
            [new SaleLineRequest(product.Id, null, 2_000, null, 0)], 3_000,
            [new TenderRequest(cash.Id, 27_000, null, null)], null)));
        Assert.Equal(27_000, sale.GrandTotalPaisa);
        var returned = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id, [new SaleReturnLineRequest(sale.Items.Single().Id, 1_000, true)], "Partial discounted return", cash.Id, null, null)));
        Assert.Equal(13_500, returned.GrandTotalPaisa);

        var report = await host.ReportsAsync(service => service.GetReportAsync(date, date));
        Assert.Equal(13_500, report.NetRevenuePaisa);
        var topProduct = Assert.Single(report.TopProducts);
        Assert.Equal(1_000, topProduct.QuantityMilli);
        Assert.Equal(13_500, topProduct.RevenuePaisa);
    }

    private static async Task<SaveProductResultDto> CreateProductAsync(
        PosTestHost host,
        BootstrapDto bootstrap,
        string sku,
        long salePricePaisa,
        long openingQuantityMilli,
        long openingUnitCostPaisa,
        int taxRateBasisPoints = 0)
    {
        var unit = bootstrap.Units.Single(item => item.Code == "KG");
        return await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            sku,
            "Product " + sku,
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            salePricePaisa,
            taxRateBasisPoints,
            0,
            true,
            openingQuantityMilli,
            openingUnitCostPaisa)));
    }

    private static async Task<long> DebitBalanceAsync(KiryanaDbContext db, string accountCode)
    {
        var accountId = await db.Accounts
            .Where(account => account.Code == accountCode)
            .Select(account => account.Id)
            .SingleAsync();
        return await db.JournalLines
            .Where(line => line.AccountId == accountId)
            .SumAsync(line => (long?)(line.DebitPaisa - line.CreditPaisa)) ?? 0;
    }

    private static async Task AssertJournalsBalancedAsync(KiryanaDbContext db)
    {
        var entries = await db.JournalEntries
            .Select(entry => new
            {
                entry.Id,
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

    private static async Task AssertCustomerLedgerReconcilesAsync(KiryanaDbContext db, Guid customerId, long expectedBalance)
    {
        var entries = await db.CustomerLedgerEntries
            .Where(entry => entry.CustomerId == customerId)
            .OrderBy(entry => entry.CreatedAtUtc)
            .ThenBy(entry => entry.Id)
            .ToListAsync();
        var customer = await db.Customers.SingleAsync(item => item.Id == customerId);
        Assert.Equal(expectedBalance, customer.BalancePaisa);
        if (entries.Count == 0)
        {
            Assert.Equal(0, expectedBalance);
            return;
        }

        Assert.Contains(entries, entry => entry.BalanceAfterPaisa == expectedBalance);
        Assert.Equal(expectedBalance, entries.Sum(entry => entry.DebitPaisa - entry.CreditPaisa));
        Assert.Equal(expectedBalance, await DebitBalanceAsync(db, "1100"));
    }

    private static void AssertSupplierLedgerReconciles(KiryanaDbContext db, Guid supplierId, long expectedBalance)
    {
        var entries = db.SupplierLedgerEntries
            .Where(entry => entry.SupplierId == supplierId)
            .OrderBy(entry => entry.CreatedAtUtc)
            .ThenBy(entry => entry.Id)
            .ToList();
        var supplier = db.Suppliers.Single(item => item.Id == supplierId);
        Assert.Equal(expectedBalance, supplier.BalancePaisa);
        Assert.Equal(expectedBalance, entries.Sum(entry => entry.CreditPaisa - entry.DebitPaisa));
        Assert.Contains(entries, entry => entry.BalanceAfterPaisa == expectedBalance);
    }
}
