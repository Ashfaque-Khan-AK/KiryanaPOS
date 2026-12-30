using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class BusinessScenarioTests
{
    [Fact]
    public async Task Supplier_purchase_returns_reduce_stock_and_payable_and_prevent_over_returning()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Return Supplier", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "RETURN-1", "PC", 100);
        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id, "RETURN-INV-1", [new PurchaseLineRequest(product.Id, null, 5_000, 100, 0)], 0, [], null)));

        var first = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(
            purchase.Id, [new PurchaseReturnLineRequest(purchase.Items.Single().Id, 2_000)], "Damaged goods", null)));
        Assert.Equal(200, first.GrandTotalPaisa);
        Assert.Equal(200, first.CreditPaisa);
        Assert.Equal(200, first.InventoryValueRemovedPaisa);
        var afterFirstReturn = await host.PurchasingAsync(service => service.GetPurchaseAsync(purchase.Id));
        Assert.Equal(2_000, afterFirstReturn.Items.Single().ReturnedQuantityMilli);
        Assert.Equal(3_000, afterFirstReturn.Items.Single().ReturnableQuantityMilli);
        Assert.Equal(3_000, (await GetProductAsync(host, product.Id)).StockQuantityMilli);

        await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(
            purchase.Id, [new PurchaseReturnLineRequest(purchase.Items.Single().Id, 3_000)], "Remainder", null)));
        Assert.Equal("Reversed", (await host.PurchasingAsync(service => service.GetPurchaseAsync(purchase.Id))).Status);
        Assert.Equal(0, (await GetProductAsync(host, product.Id)).StockQuantityMilli);
        await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(purchase.Id, [new PurchaseReturnLineRequest(purchase.Items.Single().Id, 1_000)], "Too much", null))));
    }

    [Fact]
    public async Task Scenario01_purchase_10_cartons_of_12_and_sell_individual_bottles()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Beverage Distributor", "03001110001", "Lahore", 2_000_000, true)));

        var product = await CreateProductAsync(host, bootstrap, "WATER-500", "PC", 6_000);
        var cartonUnitId = await AddAlternateUnitAsync(host, product.Id, "CTN", "Carton", "ctn", 12, 1, defaultPurchase: false);

        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "WATER-CARTON-001",
            [new PurchaseLineRequest(product.Id, cartonUnitId, 10_000, 48_000, 0)],
            0,
            [],
            "10 cartons")));
        Assert.Equal(480_000, purchase.GrossTotalPaisa);
        Assert.Equal(480_000, purchase.CreditPaisa);
        Assert.Equal(0, purchase.PaidTotalPaisa);
        var purchaseItem = Assert.Single(purchase.Items);
        Assert.Equal(10_000, purchaseItem.QuantityMilli);
        Assert.Equal("Carton", purchaseItem.UnitName);
        Assert.Equal(4_000_000_000, purchaseItem.BaseUnitCostMicroPaisa);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 3_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 18_000, null, null)],
            null)));
        Assert.Equal(18_000, sale.GrandTotalPaisa);
        Assert.Equal(18_000, sale.PaidTotalPaisa);
        Assert.Equal(12_000, sale.CostOfGoodsSoldPaisa);
        var saleItem = Assert.Single(sale.Items);
        Assert.Equal(3_000, saleItem.QuantityMilli);
        Assert.Equal(12_000, saleItem.CostOfGoodsSoldPaisa);
        Assert.Equal(4_000_000_000, saleItem.UnitCostMicroPaisa);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(117_000, current.StockQuantityMilli);
        Assert.Equal(4_000, current.AverageCostPaisa);
        Assert.Equal(468_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        var purchaseItemRow = await db.PurchaseItems.SingleAsync();
        Assert.Equal(4_000_000_000, purchaseItemRow.BaseUnitCostMicroPaisa);
        var movements = await db.StockMovements.OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id).ToListAsync();
        var purchaseMovement = movements.Single(item => item.MovementType == StockMovementType.Purchase);
        Assert.Equal(120_000, purchaseMovement.QuantityInMilli);
        Assert.Equal(480_000, purchaseMovement.TotalCostPaisa);
        var saleMovement = movements.Single(item => item.MovementType == StockMovementType.Sale);
        Assert.Equal(3_000, saleMovement.QuantityOutMilli);
        Assert.Equal(12_000, saleMovement.TotalCostPaisa);

        Assert.Equal(468_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(-480_000, await AccountBalanceAsync(db, "2000"));
        Assert.Equal(-18_000, await AccountBalanceAsync(db, "4000"));
        Assert.Equal(12_000, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(18_000, await AccountBalanceAsync(db, "1000"));
        var supplierRow = await db.Suppliers.SingleAsync(item => item.Id == supplier.Id);
        Assert.Equal(480_000, supplierRow.BalancePaisa);
        Assert.Equal(480_000, await db.SupplierLedgerEntries.SumAsync(item => item.CreditPaisa - item.DebitPaisa));
        var status = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(18_000, status.ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario02_purchase_10_kg_rice_and_sell_250_grams()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var bank = bootstrap.PaymentMethods.Single(method => method.Code == "BANK");
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Rice Mill", "03001110002", "Sheikhupura", 500_000, true)));

        var product = await CreateProductAsync(host, bootstrap, "RICE-BASMATI", "GM", 25);
        var kgUnitId = await AddAlternateUnitAsync(host, product.Id, "KG", "Kilogram", "kg", 1_000, 1, defaultPurchase: false);

        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "RICE-10KG-001",
            [new PurchaseLineRequest(product.Id, kgUnitId, 10_000, 20_000, 0)],
            0,
            [new TenderRequest(bank.Id, 200_000, null, null)],
            null)));
        Assert.Equal(200_000, purchase.GrandTotalPaisa);
        Assert.Equal(200_000, purchase.PaidTotalPaisa);
        Assert.Equal(20_000_000, Assert.Single(purchase.Items).BaseUnitCostMicroPaisa);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 250_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 6_250, null, null)],
            null)));
        Assert.Equal(6_250, sale.GrandTotalPaisa);
        Assert.Equal(5_000, sale.CostOfGoodsSoldPaisa);
        var saleItem = Assert.Single(sale.Items);
        Assert.Equal(250_000, saleItem.QuantityMilli);
        Assert.Equal(20_000_000, saleItem.UnitCostMicroPaisa);
        Assert.Equal(5_000, saleItem.CostOfGoodsSoldPaisa);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(9_750_000, current.StockQuantityMilli);
        Assert.Equal(20, current.AverageCostPaisa);
        Assert.Equal(195_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        Assert.Equal(10_000_000, (await db.StockMovements.SingleAsync(item => item.MovementType == StockMovementType.Purchase)).QuantityInMilli);
        Assert.Equal(250_000, (await db.StockMovements.SingleAsync(item => item.MovementType == StockMovementType.Sale)).QuantityOutMilli);
        Assert.Equal(195_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(6_250, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(-200_000, await AccountBalanceAsync(db, "1020"));
        Assert.Equal(-6_250, await AccountBalanceAsync(db, "4000"));
        Assert.Equal(5_000, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(0, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
        Assert.Equal(6_250, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario03_sell_1_point_5_kg_sugar_uses_fractional_quantity()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "SUGAR-1KG", "KG", 12_000, 5_000, 10_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_500, null, 0)],
            0,
            [new TenderRequest(cash.Id, 18_000, null, null)],
            null)));
        Assert.Equal(18_000, sale.GrandTotalPaisa);
        Assert.Equal(15_000, sale.CostOfGoodsSoldPaisa);
        Assert.Equal(1_500, Assert.Single(sale.Items).QuantityMilli);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(3_500, current.StockQuantityMilli);
        Assert.Equal(10_000, current.AverageCostPaisa);
        Assert.Equal(35_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        Assert.Equal(18_000, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(35_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(-50_000, await AccountBalanceAsync(db, "3100"));
        Assert.Equal(-18_000, await AccountBalanceAsync(db, "4000"));
        Assert.Equal(15_000, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(18_000, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario04_weighted_average_cost_after_rs100_and_rs120_purchases()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Flour Mills", "03001110004", "Faisalabad", 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "FLOUR-10KG", "KG", 15_000);

        await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id, "FLOUR-001", [new PurchaseLineRequest(product.Id, null, 10_000, 10_000, 0)], 0, [], null)));
        await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id, "FLOUR-002", [new PurchaseLineRequest(product.Id, null, 10_000, 12_000, 0)], 0, [], null)));

        var stocked = await GetProductAsync(host, product.Id);
        Assert.Equal(20_000, stocked.StockQuantityMilli);
        Assert.Equal(11_000, stocked.AverageCostPaisa);
        Assert.Equal(220_000, stocked.StockValuePaisa);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 5_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 75_000, null, null)],
            null)));
        Assert.Equal(75_000, sale.GrandTotalPaisa);
        Assert.Equal(55_000, sale.CostOfGoodsSoldPaisa);

        var afterSale = await GetProductAsync(host, product.Id);
        Assert.Equal(15_000, afterSale.StockQuantityMilli);
        Assert.Equal(11_000, afterSale.AverageCostPaisa);
        Assert.Equal(165_000, afterSale.StockValuePaisa);

        await using var db = host.CreateContext();
        Assert.Equal(2, await db.Purchases.CountAsync());
        Assert.Equal(5_000, sale.Items.Single().QuantityMilli);
        Assert.Equal(11_000_000_000, sale.Items.Single().UnitCostMicroPaisa);
        Assert.Equal(165_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(-220_000, await AccountBalanceAsync(db, "2000"));
        Assert.Equal(-75_000, await AccountBalanceAsync(db, "4000"));
        Assert.Equal(55_000, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(75_000, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(220_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
        Assert.Equal(220_000, await db.SupplierLedgerEntries.SumAsync(item => item.CreditPaisa - item.DebitPaisa));
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario05_sell_goods_to_customer_on_udhar()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "RICE-UDHAR", "KG", 15_000, 10_000, 10_000);
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Ahmed Khan", "03001110005", "Multan", 100_000, true)));

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, null, 2_000, null, 0)],
            0,
            [],
            "Udhar sale")));
        Assert.Equal(30_000, sale.GrandTotalPaisa);
        Assert.Equal(0, sale.PaidTotalPaisa);
        Assert.Equal(30_000, sale.CreditPaisa);
        Assert.Equal(20_000, sale.CostOfGoodsSoldPaisa);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(8_000, current.StockQuantityMilli);
        Assert.Equal(80_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        var customerRow = await db.Customers.SingleAsync(item => item.Id == customer.Id);
        Assert.Equal(30_000, customerRow.BalancePaisa);
        var ledger = await db.CustomerLedgerEntries.SingleAsync(item => item.CustomerId == customer.Id);
        Assert.Equal(CustomerLedgerEntryType.CreditSale, ledger.EntryType);
        Assert.Equal(30_000, ledger.DebitPaisa);
        Assert.Equal(0, ledger.CreditPaisa);
        Assert.Equal(30_000, ledger.BalanceAfterPaisa);
        Assert.Equal(30_000, await AccountBalanceAsync(db, "1100"));
        Assert.Equal(-30_000, await AccountBalanceAsync(db, "4000"));
        Assert.Equal(20_000, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(0, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(0, await db.Payments.CountAsync());
        Assert.Equal(0, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario06_receive_partial_customer_payment()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "RICE-PARTIAL", "KG", 15_000, 10_000, 10_000);
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Bilal Ahmed", "03001110006", "Multan", 100_000, true)));

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, null, 2_000, null, 0)],
            0,
            [],
            null)));
        Assert.Equal(30_000, sale.CreditPaisa);

        var receipt = await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(customer.Id, cash.Id, 12_000, null, "Partial Udhar payment")));
        Assert.Equal(18_000, receipt.NewPartyBalancePaisa);
        Assert.Equal(12_000, receipt.AmountPaisa);

        await using var db = host.CreateContext();
        var customerRow = await db.Customers.SingleAsync(item => item.Id == customer.Id);
        Assert.Equal(18_000, customerRow.BalancePaisa);
        var ledger = await db.CustomerLedgerEntries.Where(item => item.CustomerId == customer.Id).OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id).ToListAsync();
        Assert.Equal(2, ledger.Count);
        Assert.Equal(CustomerLedgerEntryType.PaymentReceived, ledger[1].EntryType);
        Assert.Equal(12_000, ledger[1].CreditPaisa);
        Assert.Equal(18_000, ledger[1].BalanceAfterPaisa);
        Assert.Equal(18_000, await AccountBalanceAsync(db, "1100"));
        Assert.Equal(12_000, await AccountBalanceAsync(db, "1000"));
        var payment = await db.Payments.SingleAsync();
        Assert.Equal(PaymentPurpose.CustomerReceipt, payment.Purpose);
        Assert.Equal(12_000, payment.AmountPaisa);
        var cashTransaction = await db.CashTransactions.SingleAsync();
        Assert.Equal(CashTransactionType.CustomerReceipt, cashTransaction.TransactionType);
        Assert.Equal(CashFlowDirection.In, cashTransaction.Direction);
        Assert.Equal(12_000, cashTransaction.AmountPaisa);
        Assert.Equal(12_000, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario07_receive_customer_advance()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Advance Customer", "03001110007", "Lahore", 0, true)));

        var advance = await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(customer.Id, cash.Id, 5_000, null, "Advance deposit")));
        Assert.Equal(-5_000, advance.NewPartyBalancePaisa);

        await using var db = host.CreateContext();
        var customerRow = await db.Customers.SingleAsync(item => item.Id == customer.Id);
        Assert.Equal(-5_000, customerRow.BalancePaisa);
        var ledger = await db.CustomerLedgerEntries.SingleAsync();
        Assert.Equal(5_000, ledger.CreditPaisa);
        Assert.Equal(-5_000, ledger.BalanceAfterPaisa);
        Assert.Equal(-5_000, await AccountBalanceAsync(db, "1100"));
        Assert.Equal(5_000, await AccountBalanceAsync(db, "1000"));
        var payment = await db.Payments.SingleAsync();
        Assert.Equal(PaymentPurpose.CustomerReceipt, payment.Purpose);
        Assert.Equal(PaymentDirection.MoneyIn, payment.Direction);
        Assert.Equal(5_000, payment.AmountPaisa);
        Assert.Equal(5_000, (await db.CashTransactions.SingleAsync()).AmountPaisa);
        Assert.Equal(5_000, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario08_purchase_goods_on_supplier_credit()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Credit Supplier", "03001110008", "Lahore", 500_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "SUPPLIER-CREDIT", "KG", 15_000);

        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "CREDIT-001",
            [new PurchaseLineRequest(product.Id, null, 5_000, 10_000, 0)],
            0,
            [],
            "Credit purchase")));
        Assert.Equal(50_000, purchase.GrandTotalPaisa);
        Assert.Equal(0, purchase.PaidTotalPaisa);
        Assert.Equal(50_000, purchase.CreditPaisa);
        Assert.Empty(purchase.Payments);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(5_000, current.StockQuantityMilli);
        Assert.Equal(10_000, current.AverageCostPaisa);
        Assert.Equal(50_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        var supplierRow = await db.Suppliers.SingleAsync(item => item.Id == supplier.Id);
        Assert.Equal(50_000, supplierRow.BalancePaisa);
        var ledger = await db.SupplierLedgerEntries.SingleAsync();
        Assert.Equal(SupplierLedgerEntryType.CreditPurchase, ledger.EntryType);
        Assert.Equal(50_000, ledger.CreditPaisa);
        Assert.Equal(0, ledger.DebitPaisa);
        Assert.Equal(50_000, ledger.BalanceAfterPaisa);
        Assert.Equal(-50_000, await AccountBalanceAsync(db, "2000"));
        Assert.Equal(50_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(0, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(0, await db.Payments.CountAsync());
        Assert.Equal(0, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario09_make_partial_supplier_payment()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Partial Supplier", "03001110009", "Lahore", 500_000, true)));
        var saleProduct = await CreateProductAsync(host, bootstrap, "COUNTER-SALE", "KG", 10_000, 2_000, 5_000);
        var purchaseProduct = await CreateProductAsync(host, bootstrap, "STOCK-BOUGHT", "KG", 15_000);

        await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "SUPPLIER-PARTIAL-001",
            [new PurchaseLineRequest(purchaseProduct.Id, null, 5_000, 10_000, 0)],
            0,
            [],
            null)));

        await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(saleProduct.Id, null, 2_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 20_000, null, null)],
            null)));

        var payment = await host.PartyAsync(service => service.PaySupplierAsync(
            new PartyPaymentRequest(supplier.Id, cash.Id, 12_000, null, "Part payment")));
        Assert.Equal(38_000, payment.NewPartyBalancePaisa);

        await using var db = host.CreateContext();
        var supplierRow = await db.Suppliers.SingleAsync(item => item.Id == supplier.Id);
        Assert.Equal(38_000, supplierRow.BalancePaisa);
        var ledger = await db.SupplierLedgerEntries.OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id).ToListAsync();
        Assert.Equal(2, ledger.Count);
        Assert.Equal(SupplierLedgerEntryType.PaymentMade, ledger[1].EntryType);
        Assert.Equal(12_000, ledger[1].DebitPaisa);
        Assert.Equal(38_000, ledger[1].BalanceAfterPaisa);
        Assert.Equal(-38_000, await AccountBalanceAsync(db, "2000"));
        Assert.Equal(8_000, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(50_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(12_000, (await db.Payments.SingleAsync(item => item.Purpose == PaymentPurpose.SupplierPayment)).AmountPaisa);
        var cashOut = await db.CashTransactions.SingleAsync(item => item.TransactionType == CashTransactionType.SupplierPayment);
        Assert.Equal(CashFlowDirection.Out, cashOut.Direction);
        Assert.Equal(12_000, cashOut.AmountPaisa);
        Assert.Equal(8_000, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        Assert.Equal(0, (await db.StockBalances.SingleAsync(item => item.ProductId == saleProduct.Id)).QuantityMilli);
        Assert.Equal(5_000, (await db.StockBalances.SingleAsync(item => item.ProductId == purchaseProduct.Id)).QuantityMilli);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario10_return_previously_sold_goods()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "RETURN-GOODS", "KG", 15_000, 10_000, 10_000);
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Return Customer", "03001110010", "Multan", 100_000, true)));

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, null, 3_000, null, 0)],
            0,
            [],
            null)));
        var saleItemId = sale.Items.Single().Id;

        var saleReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(saleItemId, 1_000, true)],
            "Customer returned 1 kg",
            null,
            null,
            null)));
        Assert.Equal(15_000, saleReturn.GrandTotalPaisa);
        Assert.Equal(0, saleReturn.RefundedPaisa);
        Assert.Equal(15_000, saleReturn.CreditPaisa);
        Assert.Equal(10_000, saleReturn.InventoryCostRestoredPaisa);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(8_000, current.StockQuantityMilli);
        Assert.Equal(10_000, current.AverageCostPaisa);
        Assert.Equal(80_000, current.StockValuePaisa);

        var detail = await host.SalesAsync(service => service.GetSaleAsync(sale.Id));
        Assert.Equal("Posted", detail.Status);
        Assert.Equal(1_000, detail.Items.Single().ReturnedQuantityMilli);
        Assert.Equal(2_000, detail.Items.Single().ReturnableQuantityMilli);

        await using var db = host.CreateContext();
        var customerRow = await db.Customers.SingleAsync(item => item.Id == customer.Id);
        Assert.Equal(30_000, customerRow.BalancePaisa);
        var ledger = await db.CustomerLedgerEntries.OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id).ToListAsync();
        Assert.Equal(2, ledger.Count);
        Assert.Equal(CustomerLedgerEntryType.SalesReturn, ledger[1].EntryType);
        Assert.Equal(15_000, ledger[1].CreditPaisa);
        Assert.Equal(30_000, ledger[1].BalanceAfterPaisa);
        Assert.Equal(30_000, await AccountBalanceAsync(db, "1100"));
        Assert.Equal(-45_000, await AccountBalanceAsync(db, "4000"));
        Assert.Equal(15_000, await AccountBalanceAsync(db, "4100"));
        Assert.Equal(20_000, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(80_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(1, await db.SaleReturns.CountAsync());
        Assert.Equal(0, await AccountBalanceAsync(db, "1000"));
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario11_cash_sale_with_multiple_payment_methods()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var card = bootstrap.PaymentMethods.Single(method => method.Code == "CARD");
        var product = await CreateProductAsync(host, bootstrap, "MIXED-TENDER", "KG", 10_000, 5_000, 8_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            [
                new TenderRequest(cash.Id, 6_000, 6_000, null),
                new TenderRequest(card.Id, 4_000, null, null)
            ],
            "Split cash and card")));
        Assert.Equal(10_000, sale.GrandTotalPaisa);
        Assert.Equal(10_000, sale.PaidTotalPaisa);
        Assert.Equal(2, sale.Payments.Count);
        Assert.Contains(sale.Payments, payment => payment.MethodName == "Cash" && payment.AmountPaisa == 6_000 && payment.IsCashDrawer);
        Assert.Contains(sale.Payments, payment => payment.MethodName == "Card" && payment.AmountPaisa == 4_000 && !payment.IsCashDrawer);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(4_000, current.StockQuantityMilli);
        Assert.Equal(32_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        var payments = await db.Payments.OrderBy(item => item.AmountPaisa).ToListAsync();
        Assert.Equal(2, payments.Count);
        Assert.All(payments, payment => Assert.Equal(PaymentPurpose.SaleReceipt, payment.Purpose));
        var cashTransaction = await db.CashTransactions.SingleAsync();
        Assert.Equal(CashFlowDirection.In, cashTransaction.Direction);
        Assert.Equal(6_000, cashTransaction.AmountPaisa);
        Assert.Equal(6_000, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(4_000, await AccountBalanceAsync(db, "1010"));
        Assert.Equal(-10_000, await AccountBalanceAsync(db, "4000"));
        Assert.Equal(8_000, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(32_000, await AccountBalanceAsync(db, "1200"));
        var status = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(6_000, status.ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario12_expense_and_drawer_balance_verification()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var year = bootstrap.Store.BusinessDate[..4];
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "SHOP-SALE", "KG", 20_000, 5_000, 10_000);

        await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 20_000, null, null)],
            null)));

        var statusBeforeExpense = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(20_000, statusBeforeExpense.ExpectedCashPaisa);
        var rent = statusBeforeExpense.ExpenseCategories.Single(category => category.Code == "RENT");
        var expense = await host.CashAsync(service => service.CreateExpenseAsync(
            new CreateExpenseRequest(rent.Id, cash.Id, 7_500, "Shop rent", "Landlord", null)));
        Assert.Equal($"EXP-{year}-000001", expense.DocumentNumber);

        var statusAfterExpense = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(12_500, statusAfterExpense.ExpectedCashPaisa);
        Assert.Contains(statusAfterExpense.Transactions, item => item.TransactionType == "ExpensePayment" && item.Direction == "Out" && item.AmountPaisa == 7_500);

        var closed = await host.CashAsync(service => service.CloseSessionAsync(
            new CloseCashSessionRequest(12_000, "Counted cash")));
        Assert.False(closed.IsOpen);

        await using var db = host.CreateContext();
        var session = await db.CashSessions.SingleAsync();
        Assert.Equal(CashSessionStatus.Closed, session.Status);
        Assert.Equal(12_500, session.ExpectedCashPaisa);
        Assert.Equal(12_000, session.CountedCashPaisa);
        Assert.Equal(-500, session.DifferencePaisa);
        Assert.Equal(12_000, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(7_500, await AccountBalanceAsync(db, "6000"));
        Assert.Equal(500, await AccountBalanceAsync(db, "5200"));
        Assert.Equal(1, await db.Expenses.CountAsync());
        Assert.Equal(7_500, (await db.Expenses.SingleAsync()).AmountPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario13_attempt_to_sell_more_stock_than_available_is_rejected_without_postings()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "LOW-STOCK", "KG", 15_000, 2_000, 10_000);

        var error = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service => service.CreateSaleAsync(
            new CreateSaleRequest(
                null,
                [new SaleLineRequest(product.Id, null, 3_000, null, 0)],
                0,
                [new TenderRequest(cash.Id, 45_000, null, null)],
                null))));
        Assert.Equal("insufficient_stock", error.Code);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(2_000, current.StockQuantityMilli);
        Assert.Equal(20_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        Assert.Equal(0, await db.Sales.CountAsync());
        Assert.Equal(0, await db.SaleItems.CountAsync());
        Assert.Equal(0, await db.Payments.CountAsync());
        Assert.Equal(0, await db.CashTransactions.CountAsync());
        Assert.False(await db.NumberSequences.AnyAsync(item => item.DocumentType == DocumentType.Sale));
        Assert.Equal(1, await db.StockMovements.CountAsync(item => item.MovementType == StockMovementType.Opening));
        Assert.Equal(20_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(0, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(0, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario14_attempt_duplicate_supplier_invoice_is_rejected()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Duplicate Invoice Supplier", "03001110014", "Lahore", 500_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "INVOICE-CHECK", "KG", 12_000);

        await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "DUP-100",
            [new PurchaseLineRequest(product.Id, null, 1_000, 10_000, 0)],
            0,
            [],
            null)));

        var error = await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service => service.CreatePurchaseAsync(
            new CreatePurchaseRequest(
                supplier.Id,
                "DUP-100",
                [new PurchaseLineRequest(product.Id, null, 2_000, 10_000, 0)],
                0,
                [],
                null))));
        Assert.Equal("supplier_invoice_duplicate", error.Code);
        Assert.Equal(409, error.StatusCode);

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(1_000, current.StockQuantityMilli);
        Assert.Equal(10_000, current.StockValuePaisa);

        await using var db = host.CreateContext();
        Assert.Equal(1, await db.Purchases.CountAsync());
        Assert.Equal(1, await db.PurchaseItems.CountAsync());
        Assert.Equal(1, await db.StockMovements.CountAsync(item => item.MovementType == StockMovementType.Purchase));
        Assert.Equal(10_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
        Assert.Equal(-10_000, await AccountBalanceAsync(db, "2000"));
        Assert.Equal(10_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(0, await AccountBalanceAsync(db, "1000"));
        var sequence = await db.NumberSequences.SingleAsync(item => item.DocumentType == DocumentType.Purchase);
        Assert.Equal(2, sequence.NextNumber);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Scenario15_simulated_failed_posting_rolls_back_all_records()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "ROLLBACK-SALE", "KG", 15_000, 5_000, 10_000);

        await using (var db = host.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER TR_Test_FailJournalLines BEFORE INSERT ON JournalLines BEGIN SELECT RAISE(ABORT, 'simulated posting failure'); END;");
        }

        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => host.SalesAsync(service => service.CreateSaleAsync(
                new CreateSaleRequest(
                    null,
                    [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
                    0,
                    [new TenderRequest(cash.Id, 15_000, null, null)],
                    "Must roll back"))));
        }
        finally
        {
            await using var db = host.CreateContext();
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS TR_Test_FailJournalLines;");
        }

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(5_000, current.StockQuantityMilli);
        Assert.Equal(10_000, current.AverageCostPaisa);
        Assert.Equal(50_000, current.StockValuePaisa);

        await using var verify = host.CreateContext();
        Assert.Equal(0, await verify.Sales.CountAsync());
        Assert.Equal(0, await verify.SaleItems.CountAsync());
        Assert.Equal(0, await verify.Payments.CountAsync());
        Assert.Equal(0, await verify.CashTransactions.CountAsync());
        Assert.Equal(1, await verify.StockMovements.CountAsync(item => item.MovementType == StockMovementType.Opening));
        var balance = await verify.StockBalances.SingleAsync();
        Assert.Equal(5_000, balance.QuantityMilli);
        Assert.Equal(10_000_000_000, balance.AverageCostMicroPaisa);
        Assert.Equal(1, await verify.JournalEntries.CountAsync());
        Assert.DoesNotContain(await verify.NumberSequences.ToListAsync(), item => item.DocumentType is DocumentType.Sale or DocumentType.Payment);
        var journalSequence = await verify.NumberSequences.SingleAsync(item => item.DocumentType == DocumentType.JournalEntry);
        Assert.Equal(2, journalSequence.NextNumber);
        Assert.Equal(50_000, await AccountBalanceAsync(verify, "1200"));
        Assert.Equal(0, await AccountBalanceAsync(verify, "1000"));
        Assert.Equal(0, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        await AssertAccountingInvariantsAsync(verify);
    }

    [Fact]
    public async Task Scenario16_concurrent_transactions_preserve_stock_and_unique_document_numbers()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var year = bootstrap.Store.BusinessDate[..4];
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");

        var enoughStock = await CreateProductAsync(host, bootstrap, "CONCURRENT-TWO", "KG", 10_000, 2_000, 5_000);
        var gate1 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var saleTasksA = new[]
        {
            TrySellAsync(host, gate1, null, enoughStock.Id, 1_000, cash.Id, 10_000),
            TrySellAsync(host, gate1, null, enoughStock.Id, 1_000, cash.Id, 10_000)
        };
        gate1.SetResult(true);
        var salesA = await Task.WhenAll(saleTasksA);
        Assert.All(salesA, result => Assert.Null(result.Error));
        var docsA = salesA.Select(result => result.Sale!.DocumentNumber).OrderBy(value => value).ToList();
        Assert.Equal([$"INV-{year}-000001", $"INV-{year}-000002"], docsA);
        Assert.Equal(0, (await GetProductAsync(host, enoughStock.Id)).StockQuantityMilli);

        var scarceStock = await CreateProductAsync(host, bootstrap, "CONCURRENT-ONE", "KG", 10_000, 1_000, 5_000);
        var gate2 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var saleTasksB = new[]
        {
            TrySellAsync(host, gate2, null, scarceStock.Id, 1_000, cash.Id, 10_000),
            TrySellAsync(host, gate2, null, scarceStock.Id, 1_000, cash.Id, 10_000)
        };
        gate2.SetResult(true);
        var salesB = await Task.WhenAll(saleTasksB);
        Assert.Single(salesB, result => result.Sale is not null);
        var conflict = Assert.IsType<AppException>(Assert.Single(salesB, result => result.Error is not null).Error);
        Assert.Equal("insufficient_stock", conflict.Code);
        Assert.Equal(0, (await GetProductAsync(host, scarceStock.Id)).StockQuantityMilli);

        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Concurrent Supplier", "03001110016", "Lahore", 500_000, true)));
        var purchaseProduct = await CreateProductAsync(host, bootstrap, "CONCURRENT-INVOICE", "KG", 15_000);
        var gate3 = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var purchaseTasks = new[]
        {
            TryPurchaseAsync(host, gate3, supplier.Id, "RACE-INV-1", purchaseProduct.Id),
            TryPurchaseAsync(host, gate3, supplier.Id, "RACE-INV-1", purchaseProduct.Id)
        };
        gate3.SetResult(true);
        var purchases = await Task.WhenAll(purchaseTasks);
        Assert.Single(purchases, result => result.Purchase is not null);
        var duplicate = Assert.IsType<AppException>(Assert.Single(purchases, result => result.Error is not null).Error);
        Assert.Equal("supplier_invoice_duplicate", duplicate.Code);

        await using var db = host.CreateContext();
        Assert.Equal(3, await db.Sales.CountAsync());
        Assert.Equal(3, await db.Sales.Select(item => item.DocumentNumber).Distinct().CountAsync());
        Assert.Equal(1, await db.Purchases.CountAsync());
        Assert.Equal(1_000, await db.StockBalances.Where(item => item.ProductId == purchaseProduct.Id).Select(item => item.QuantityMilli).SingleAsync());
        Assert.Equal(10_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
        Assert.Equal(30_000, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(10_000, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(-10_000, await AccountBalanceAsync(db, "2000"));
        Assert.Equal(30_000, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);
        var saleSequence = await db.NumberSequences.SingleAsync(item => item.DocumentType == DocumentType.Sale);
        Assert.Equal(4, saleSequence.NextNumber);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Partial_returns_assign_rounding_remainders_to_the_final_return()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(method => method.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "ROUNDING-RETURN", "KG", 100, 1_000, 333, taxRateBasisPoints: 1_700);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 117, 117, null)],
            null)));
        Assert.Equal(17, sale.TaxTotalPaisa);
        Assert.Equal(333, sale.CostOfGoodsSoldPaisa);
        var saleItem = Assert.Single(sale.Items);

        var first = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(saleItem.Id, 500, true)],
            "First half",
            cash.Id,
            null,
            null)));
        var second = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(saleItem.Id, 500, true)],
            "Second half",
            cash.Id,
            null,
            null)));

        Assert.Equal(9, first.GrandTotalPaisa - 50);
        Assert.Equal(167, first.InventoryCostRestoredPaisa);
        Assert.Equal(8, second.GrandTotalPaisa - 50);
        Assert.Equal(166, second.InventoryCostRestoredPaisa);
        Assert.Equal(117, first.GrandTotalPaisa + second.GrandTotalPaisa);
        Assert.Equal(333, first.InventoryCostRestoredPaisa + second.InventoryCostRestoredPaisa);

        await using var db = host.CreateContext();
        Assert.Equal(1_000, (await db.StockBalances.SingleAsync()).QuantityMilli);
        Assert.Equal(333, await AccountBalanceAsync(db, "1200"));
        Assert.Equal(0, await AccountBalanceAsync(db, "5000"));
        Assert.Equal(0, await AccountBalanceAsync(db, "2100"));
        Assert.Equal(0, await AccountBalanceAsync(db, "1000"));
        Assert.Equal(0, await AccountBalanceAsync(db, "4000") + await AccountBalanceAsync(db, "4100"));
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Party_payments_enforce_reference_requirement_and_store_trimmed_reference()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var bank = bootstrap.PaymentMethods.Single(method => method.Code == "BANK");
        await using (var setup = host.CreateContext())
        {
            var method = await setup.PaymentMethods.SingleAsync(item => item.Id == bank.Id);
            method.RequiresReference = true;
            await setup.SaveChangesAsync();
        }

        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Reference Customer", null, null, 0, true)));
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Reference Supplier", null, null, 0, true)));

        var customerError = await Assert.ThrowsAsync<AppException>(() => host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(customer.Id, bank.Id, 1_000, "   ", null))));
        Assert.Equal("reference_required", customerError.Code);

        var supplierError = await Assert.ThrowsAsync<AppException>(() => host.PartyAsync(service => service.PaySupplierAsync(
            new PartyPaymentRequest(supplier.Id, bank.Id, 1_000, null, null))));
        Assert.Equal("reference_required", supplierError.Code);

        var receipt = await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(customer.Id, bank.Id, 1_000, "  TXN-123  ", null)));
        var payment = await host.PartyAsync(service => service.PaySupplierAsync(
            new PartyPaymentRequest(supplier.Id, bank.Id, 400, " SUP-777 ", null)));
        Assert.Equal(-1_000, receipt.NewPartyBalancePaisa);
        Assert.Equal(-400, payment.NewPartyBalancePaisa);

        await using var db = host.CreateContext();
        var references = await db.Payments.OrderBy(item => item.AmountPaisa).Select(item => item.ReferenceNumber).ToListAsync();
        Assert.Equal(["SUP-777", "TXN-123"], references);
        await AssertAccountingInvariantsAsync(db);
    }

    [Fact]
    public async Task Expired_price_rows_are_not_used_for_new_sales_or_catalog_reads()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "PRICE-WINDOW", "KG", 10_000, 1_000, 5_000);

        await using (var db = host.CreateContext())
        {
            var unitId = await db.ProductUnits.Where(item => item.ProductId == product.Id).Select(item => item.Id).SingleAsync();
            var now = DateTimeOffset.UtcNow;
            var existingPrices = await db.ProductPrices.Where(item => item.ProductId == product.Id).ToListAsync();
            foreach (var existing in existingPrices)
            {
                existing.EffectiveFromUtc = now.AddDays(-2);
                existing.EffectiveToUtc = now.AddDays(-1);
                existing.IsActive = true;
            }

            db.ProductPrices.Add(new ProductPrice
            {
                ProductId = product.Id,
                ProductUnitId = unitId,
                PriceType = PriceType.Retail,
                AmountPaisa = 12_000,
                EffectiveFromUtc = now.AddMinutes(-1),
                EffectiveToUtc = now.AddDays(1),
                IsActive = true,
                CreatedAtUtc = now,
                RowVersion = 1
            });
            await db.SaveChangesAsync();
        }

        var current = await GetProductAsync(host, product.Id);
        Assert.Equal(12_000, current.SalePricePaisa);
    }

    private static async Task<(SaleDetailDto? Sale, Exception? Error)> TrySellAsync(
        PosTestHost host,
        TaskCompletionSource<bool> gate,
        Guid? customerId,
        Guid productId,
        long quantityMilli,
        Guid methodId,
        long amountPaisa)
    {
        await gate.Task;
        try
        {
            var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
                customerId,
                [new SaleLineRequest(productId, null, quantityMilli, null, 0)],
                0,
                [new TenderRequest(methodId, amountPaisa, null, null)],
                null)));
            return (sale, null);
        }
        catch (Exception exception)
        {
            return (null, exception);
        }
    }

    private static async Task<(PurchaseDetailDto? Purchase, Exception? Error)> TryPurchaseAsync(
        PosTestHost host,
        TaskCompletionSource<bool> gate,
        Guid supplierId,
        string invoiceNumber,
        Guid productId)
    {
        await gate.Task;
        try
        {
            var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
                supplierId,
                invoiceNumber,
                [new PurchaseLineRequest(productId, null, 1_000, 10_000, 0)],
                0,
                [],
                null)));
            return (purchase, null);
        }
        catch (Exception exception)
        {
            return (null, exception);
        }
    }

    private static async Task<SaveProductResultDto> CreateProductAsync(
        PosTestHost host,
        BootstrapDto bootstrap,
        string sku,
        string unitCode,
        long salePricePaisa,
        long openingQuantityMilli = 0,
        long openingUnitCostPaisa = 0,
        int taxRateBasisPoints = 0)
    {
        var unit = bootstrap.Units.Single(item => item.Code == unitCode);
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

    private static async Task<Guid> AddAlternateUnitAsync(
        PosTestHost host,
        Guid productId,
        string unitCode,
        string unitName,
        string symbol,
        long numerator,
        long denominator,
        bool defaultPurchase)
    {
        await using var db = host.CreateContext();
        var unit = await db.Units.FirstOrDefaultAsync(item => item.Code == unitCode);
        if (unit is null)
        {
            unit = new Unit
            {
                Code = unitCode,
                Name = unitName,
                Symbol = symbol,
                Dimension = UnitDimension.Count,
                IsActive = true
            };
            db.Units.Add(unit);
        }

        var userId = await db.Users.Select(item => item.Id).FirstAsync();
        var productUnit = new ProductUnit
        {
            ProductId = productId,
            UnitId = unit.Id,
            ConversionNumerator = numerator,
            ConversionDenominator = denominator,
            IsBaseUnit = false,
            IsDefaultSaleUnit = false,
            IsDefaultPurchaseUnit = defaultPurchase,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = userId,
            RowVersion = 1
        };
        db.ProductUnits.Add(productUnit);
        await db.SaveChangesAsync();
        return productUnit.Id;
    }

    private static async Task<ProductDto> GetProductAsync(PosTestHost host, Guid productId)
    {
        var products = await host.CatalogAsync(service => service.GetProductsAsync());
        return products.Single(item => item.Id == productId);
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

    private static async Task AssertAccountingInvariantsAsync(KiryanaDbContext db)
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

        var customers = await db.Customers.Where(item => !item.IsDeleted).ToListAsync();
        var customerControl = await AccountBalanceAsync(db, "1100");
        Assert.Equal(customers.Sum(item => item.BalancePaisa), customerControl);
        foreach (var customer in customers)
        {
            var ledger = await db.CustomerLedgerEntries.Where(item => item.CustomerId == customer.Id).ToListAsync();
            Assert.Equal(customer.BalancePaisa, ledger.Sum(item => item.DebitPaisa - item.CreditPaisa));
        }

        var suppliers = await db.Suppliers.Where(item => !item.IsDeleted).ToListAsync();
        var payableControl = await AccountBalanceAsync(db, "2000");
        Assert.Equal(-suppliers.Sum(item => item.BalancePaisa), payableControl);
        foreach (var supplier in suppliers)
        {
            var ledger = await db.SupplierLedgerEntries.Where(item => item.SupplierId == supplier.Id).ToListAsync();
            Assert.Equal(supplier.BalancePaisa, ledger.Sum(item => item.CreditPaisa - item.DebitPaisa));
        }

        var sessions = await db.CashSessions.ToListAsync();
        long expectedCashGl = sessions
            .Where(item => item.Status == CashSessionStatus.Closed)
            .Sum(item => item.CountedCashPaisa ?? 0);
        foreach (var openSession in sessions.Where(item => item.Status == CashSessionStatus.Open))
        {
            var transactions = await db.CashTransactions.Where(item => item.CashSessionId == openSession.Id).ToListAsync();
            expectedCashGl += transactions.Sum(item => item.Direction == CashFlowDirection.In ? item.AmountPaisa : -item.AmountPaisa);
        }

        Assert.Equal(expectedCashGl, await AccountBalanceAsync(db, "1000"));
    }
}
