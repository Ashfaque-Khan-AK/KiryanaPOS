using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class ReversalTransferAndBackupTests
{
    [Fact]
    public async Task Supplier_refund_and_purchase_return_reversal_restore_inventory_and_balances()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Refund Supplier", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "REFUND-STOCK", 30_000);

        var purchase = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "REFUND-INVOICE",
            [new PurchaseLineRequest(product.Id, null, 5_000, 10_000, 0)],
            0,
            [new TenderRequest(bank.Id, 30_000, null, "SUP-PAY-1")],
            null)));
        Assert.Equal(20_000, purchase.CreditPaisa);

        var returned = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(
            new CreatePurchaseReturnRequest(
                purchase.Id,
                [new PurchaseReturnLineRequest(purchase.Items.Single().Id, 5_000)],
                "Full return with refund",
                null,
                bank.Id)));
        Assert.Equal(50_000, returned.GrandTotalPaisa);
        Assert.Equal(30_000, returned.RefundReceivedPaisa);
        Assert.Equal(20_000, returned.CreditPaisa);
        Assert.Equal("Reversed", (await host.PurchasingAsync(service => service.GetPurchaseAsync(purchase.Id))).Status);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(0, (await db.StockBalances.SingleAsync(item => item.ProductId == product.Id)).QuantityMilli);
            Assert.Equal(0, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            Assert.Equal(0, await AccountBalanceAsync(db, "1020"));
            Assert.Equal(0, await AccountBalanceAsync(db, "2000"));
            await AssertJournalIntegrityAsync(db);
        }

        var rejected = await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service =>
            service.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(
                purchase.Id,
                [new PurchaseReturnLineRequest(purchase.Items.Single().Id, 1_000)],
                "Over return",
                null))));
        Assert.Equal("purchase_not_returnable", rejected.Code);

        var reversal = await host.PurchasingAsync(service => service.ReversePurchaseReturnAsync(
            returned.Id,
            new ReversePurchaseReturnRequest("Supplier accepted return cancellation")));
        Assert.Equal(50_000, reversal.GrandTotalPaisa);
        Assert.Equal(30_000, reversal.RefundReceivedPaisa);

        var purchaseAfterReversal = await host.PurchasingAsync(service => service.GetPurchaseAsync(purchase.Id));
        Assert.Equal("Posted", purchaseAfterReversal.Status);
        Assert.All(purchaseAfterReversal.Items, item => Assert.Equal(5_000, item.ReturnableQuantityMilli));

        var history = await host.PurchasingAsync(service => service.GetPurchaseReturnsAsync());
        Assert.Contains(history, item => item.Id == returned.Id && item.Status == "Reversed" && !item.IsReversal);
        Assert.Contains(history, item => item.Id == reversal.Id && item.Status == "Posted" && item.IsReversal);

        await using (var db = host.CreateContext())
        {
            var balance = await db.StockBalances.SingleAsync(item => item.ProductId == product.Id);
            Assert.Equal(5_000, balance.QuantityMilli);
            Assert.Equal(10_000 * WeightedAverageCost.MicroPaisaPerPaisa, balance.AverageCostMicroPaisa);
            Assert.Equal(20_000, (await db.Suppliers.SingleAsync(item => item.Id == supplier.Id)).BalancePaisa);
            Assert.Equal(-30_000, await AccountBalanceAsync(db, "1020"));
            Assert.Equal(-20_000, await AccountBalanceAsync(db, "2000"));
            Assert.Equal(50_000, await AccountBalanceAsync(db, "1200"));
            await AssertJournalIntegrityAsync(db);
        }

        var replay = await Assert.ThrowsAsync<AppException>(() => host.PurchasingAsync(service =>
            service.ReversePurchaseReturnAsync(returned.Id, new ReversePurchaseReturnRequest("Second reversal"))));
        Assert.True(replay.Code is "purchase_return_already_reversed" or "purchase_return_not_reversible");
    }

    [Fact]
    public async Task Expense_reversal_restores_cash_expense_account_and_history_links()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(item => item.Code == "CASH");
        var product = await CreateProductAsync(host, bootstrap, "EXPENSE-REV", 5_000, 5_000, 4_000);
        await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 5_000, null, null)],
            null)));

        var status = await host.CashAsync(service => service.GetCashStatusAsync());
        var category = status.ExpenseCategories.Single(item => item.Code == "OTHER");
        var expense = await host.CashAsync(service => service.CreateExpenseAsync(new CreateExpenseRequest(
            category.Id,
            cash.Id,
            1_200,
            "Cleaning supplies",
            "Local shop",
            null)));
        Assert.Equal(3_800, (await host.CashAsync(service => service.GetCashStatusAsync())).ExpectedCashPaisa);

        var reversal = await host.CashAsync(service => service.ReverseExpenseAsync(
            expense.Id,
            new ReverseExpenseRequest("Entered twice")));
        Assert.Equal(expense.Id, reversal.ReversalOfExpenseId);
        Assert.Equal("Posted", reversal.Status);

        var after = await host.CashAsync(service => service.GetCashStatusAsync());
        Assert.Equal(5_000, after.ExpectedCashPaisa);
        Assert.Contains(after.Transactions, item => item.TransactionType == "ExpenseReversal" && item.Direction == "In" && item.AmountPaisa == 1_200);
        Assert.Contains(after.RecentExpenses, item => item.Id == expense.Id && item.Status == "Reversed");
        Assert.Contains(after.RecentExpenses, item => item.Id == reversal.Id && item.ReversalOfExpenseId == expense.Id);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(5_000, await AccountBalanceAsync(db, "1000"));
            Assert.Equal(0, await AccountBalanceAsync(db, "6400"));
            Assert.Equal(2, await db.Expenses.CountAsync());
            Assert.Equal(2, await db.CashTransactions.CountAsync(item => item.ExpenseId != null));
            await AssertJournalIntegrityAsync(db);
        }

        var replay = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service =>
            service.ReverseExpenseAsync(expense.Id, new ReverseExpenseRequest("Again"))));
        Assert.True(replay.Code is "expense_already_reversed" or "expense_not_reversible");
        var reverseMirror = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service =>
            service.ReverseExpenseAsync(reversal.Id, new ReverseExpenseRequest("Mirror"))));
        Assert.Equal("reversal_not_reversible", reverseMirror.Code);
    }

    [Fact]
    public async Task Standalone_party_payments_can_be_reversed_but_document_payments_cannot()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Reversal Customer", null, null, 0, true)));
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Reversal Supplier", null, null, 0, true)));

        var receipt = await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(customer.Id, bank.Id, 1_000, "BANK-RCPT-1", null)));
        var receiptReversal = await host.PartyAsync(service => service.ReversePaymentAsync(
            receipt.PaymentId,
            new ReversePaymentRequest("BANK-RVRS-1", "Wrong customer")));
        Assert.Equal(0, receiptReversal.NewPartyBalancePaisa);
        Assert.Equal(1_000, receiptReversal.AmountPaisa);

        var supplierPayment = await host.PartyAsync(service => service.PaySupplierAsync(
            new PartyPaymentRequest(supplier.Id, bank.Id, 400, "BANK-SUP-1", null)));
        var supplierReversal = await host.PartyAsync(service => service.ReversePaymentAsync(
            supplierPayment.PaymentId,
            new ReversePaymentRequest("BANK-SUP-RVRS", "Wrong supplier")));
        Assert.Equal(0, supplierReversal.NewPartyBalancePaisa);

        var product = await CreateProductAsync(host, bootstrap, "LINKED-PAY", 10_000, 2_000, 5_000);
        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 10_000, null, "BANK-SALE-1")],
            null)));
        var linkedPayment = Assert.Single(sale.Payments);
        var linkedFailure = await Assert.ThrowsAsync<AppException>(() => host.PartyAsync(service =>
            service.ReversePaymentAsync(linkedPayment.Id, new ReversePaymentRequest(null, "Must reverse sale"))));
        Assert.Equal("payment_not_standalone", linkedFailure.Code);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(10_000, await AccountBalanceAsync(db, "1020"));
            Assert.Equal(0, await AccountBalanceAsync(db, "1100"));
            Assert.Equal(0, await AccountBalanceAsync(db, "2000"));
            Assert.Equal(-10_000, await AccountBalanceAsync(db, "4000") + await AccountBalanceAsync(db, "4100"));
            Assert.Equal(5, await db.Payments.CountAsync());
            await AssertJournalIntegrityAsync(db);
        }

        var replay = await Assert.ThrowsAsync<AppException>(() => host.PartyAsync(service =>
            service.ReversePaymentAsync(receipt.PaymentId, new ReversePaymentRequest("Again", null))));
        Assert.True(replay.Code is "payment_already_reversed" or "payment_not_reversible");
    }

    [Fact]
    public async Task Inter_branch_transfer_moves_stock_through_in_transit_and_enforces_branch_roles()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var mainBranchId = bootstrap.Store.BranchId;
        var product = await CreateProductAsync(host, bootstrap, "TRANSFER-1", 15_000, 10_000, 10_000);
        Guid destinationBranchId;
        await using (var db = host.CreateContext())
        {
            var storeId = await db.Stores.Select(item => item.Id).SingleAsync();
            var destination = new Branch
            {
                StoreId = storeId,
                Code = "BR2",
                Name = "Second Branch",
                IsHeadOffice = false,
                IsActive = true
            };
            db.Branches.Add(destination);
            await db.SaveChangesAsync();
            destinationBranchId = destination.Id;
        }

        var draft = await host.InventoryAsync(service => service.CreateTransferAsync(new CreateStockTransferRequest(
            destinationBranchId,
            [new StockTransferLineRequest(product.Id, 6_000)],
            "Replenish second branch")));
        Assert.Equal("Draft", draft.Status);
        Assert.Equal(mainBranchId, draft.FromBranchId);
        Assert.Equal(0, draft.TotalCostPaisa);

        var dispatched = await host.InventoryAsync(service => service.DispatchTransferAsync(draft.Id));
        Assert.Equal("InTransit", dispatched.Status);
        Assert.Equal(60_000, dispatched.TotalCostPaisa);

        var wrongReceive = await Assert.ThrowsAsync<AppException>(() => host.InventoryAsync(service =>
            service.ReceiveTransferAsync(draft.Id)));
        Assert.Equal("transfer_branch_mismatch", wrongReceive.Code);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(4_000, (await db.StockBalances.SingleAsync(item => item.BranchId == mainBranchId && item.ProductId == product.Id)).QuantityMilli);
            Assert.False(await db.StockBalances.AnyAsync(item => item.BranchId == destinationBranchId && item.ProductId == product.Id));
            Assert.Equal(60_000, await AccountBalanceAsync(db, "1210"));
            Assert.Equal(40_000, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(1, await db.JournalEntries.CountAsync(item => item.SourceDocumentType == DocumentType.StockTransfer));
            var owner = await db.Users.SingleAsync(item => item.UserName == "owner");
            owner.HomeBranchId = destinationBranchId;
            await db.SaveChangesAsync();
        }

        var received = await host.InventoryAsync(service => service.ReceiveTransferAsync(draft.Id));
        Assert.Equal("Received", received.Status);
        Assert.Equal(60_000, received.TotalCostPaisa);

        await using (var db = host.CreateContext())
        {
            var mainBalance = await db.StockBalances.SingleAsync(item => item.BranchId == mainBranchId && item.ProductId == product.Id);
            var destinationBalance = await db.StockBalances.SingleAsync(item => item.BranchId == destinationBranchId && item.ProductId == product.Id);
            Assert.Equal(4_000, mainBalance.QuantityMilli);
            Assert.Equal(6_000, destinationBalance.QuantityMilli);
            Assert.Equal(10_000 * WeightedAverageCost.MicroPaisaPerPaisa, destinationBalance.AverageCostMicroPaisa);
            Assert.Equal(0, await AccountBalanceAsync(db, "1210"));
            Assert.Equal(100_000, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(2, await db.StockMovements.CountAsync(item => item.SourceDocumentId == draft.Id));
            await AssertJournalIntegrityAsync(db);
        }

        var list = await host.InventoryAsync(service => service.GetTransfersAsync());
        var listed = Assert.Single(list);
        Assert.Equal("Second Branch", listed.ToBranchName);
        Assert.Equal(6_000, Assert.Single(listed.Items).QuantityMilli);

        var replay = await Assert.ThrowsAsync<AppException>(() => host.InventoryAsync(service =>
            service.ReceiveTransferAsync(draft.Id)));
        Assert.Equal("transfer_not_receivable", replay.Code);
    }

    [Fact]
    public async Task Verified_backup_can_be_restored_with_pre_restore_copy_and_audit()
    {
        await using var host = await PosTestHost.CreateAsync();
        await using var seeded = host.CreateContext();
        var backup = await host.BackupAsync(service => service.CreateBackupAsync());
        Assert.Equal("Verified", backup.Status);
        Assert.False(string.IsNullOrWhiteSpace(backup.Sha256));
        var backupPath = Path.Combine(Path.GetDirectoryName(host.DatabasePath)!, backup.RelativePath);
        Assert.True(File.Exists(backupPath));

        var laterCustomer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "After Backup Customer", null, null, 0, true)));
        Assert.Contains(await host.PartyAsync(service => service.GetCustomersAsync()), item => item.Id == laterCustomer.Id);

        var restore = await host.BackupAsync(service => service.RestoreBackupAsync(backup.Id));
        Assert.True(restore.Restored);
        Assert.Equal("PreRestore", restore.PreRestoreBackup.BackupType);
        Assert.Equal("Verified", restore.PreRestoreBackup.Status);

        var customersAfter = await host.PartyAsync(service => service.GetCustomersAsync());
        Assert.DoesNotContain(customersAfter, item => item.Id == laterCustomer.Id);
        var backups = await host.BackupAsync(service => service.GetBackupsAsync());
        Assert.Contains(backups, item => item.Id == backup.Id);
        Assert.Contains(backups, item => item.Id == restore.PreRestoreBackup.Id);
        await using (var db = host.CreateContext())
        {
            Assert.True(await db.AuditLogs.AnyAsync(item => item.Action == "backup.restore" && item.EntityId == backup.Id.ToString()));
            Assert.Equal(0, await db.Customers.CountAsync(item => item.Id == laterCustomer.Id));
        }
    }

    [Fact]
    public async Task Sqlite_transaction_manager_retries_a_transient_busy_database()
    {
        await using var host = await PosTestHost.CreateAsync();
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = host.DatabasePath,
            ForeignKeys = true,
            DefaultTimeout = 0,
            Pooling = false
        }.ToString();
        var options = new DbContextOptionsBuilder<KiryanaDbContext>().UseSqlite(connectionString).Options;

        await using var lockConnection = new SqliteConnection(connectionString);
        await lockConnection.OpenAsync();
        await using (var beginLock = lockConnection.CreateCommand())
        {
            beginLock.CommandText = "PRAGMA busy_timeout=0; BEGIN IMMEDIATE;";
            await beginLock.ExecuteNonQueryAsync();
        }

        await using var db = new KiryanaDbContext(options);
        var transactionTask = Task.Run(() => db.BeginImmediateAsync());
        await Task.Delay(120);
        await using (var release = lockConnection.CreateCommand())
        {
            release.CommandText = "ROLLBACK;";
            await release.ExecuteNonQueryAsync();
        }

        await using var transaction = await transactionTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(transaction);
        await transaction.CommitAsync();
    }

    [Fact]
    public async Task Multi_product_invoice_discount_and_full_return_reconcile_in_top_product_report()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var date = DateOnly.ParseExact(bootstrap.Store.BusinessDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var cash = bootstrap.PaymentMethods.Single(item => item.Code == "CASH");
        var first = await CreateProductAsync(host, bootstrap, "MULTI-A", 10_000, 10_000, 4_000);
        var second = await CreateProductAsync(host, bootstrap, "MULTI-B", 20_000, 10_000, 6_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [
                new SaleLineRequest(first.Id, null, 1_000, null, 0),
                new SaleLineRequest(second.Id, null, 1_000, null, 0)
            ],
            3_000,
            [new TenderRequest(cash.Id, 27_000, null, null)],
            null)));
        Assert.Equal(27_000, sale.GrandTotalPaisa);

        var report = await host.ReportsAsync(service => service.GetReportAsync(date, date));
        Assert.Equal(27_000, report.NetRevenuePaisa);
        Assert.Equal(27_000, report.TopProducts.Sum(item => item.RevenuePaisa));
        var firstRow = report.TopProducts.Single(item => item.ProductName == first.Name);
        var secondRow = report.TopProducts.Single(item => item.ProductName == second.Name);
        Assert.Equal(9_000, firstRow.RevenuePaisa);
        Assert.Equal(18_000, secondRow.RevenuePaisa);

        var returned = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            sale.Items.Select(item => new SaleReturnLineRequest(item.Id, 1_000, true)).ToList(),
            "Full discounted return",
            cash.Id,
            null,
            null)));
        Assert.Equal(27_000, returned.GrandTotalPaisa);

        var afterReturn = await host.ReportsAsync(service => service.GetReportAsync(date, date));
        Assert.Equal(0, afterReturn.NetRevenuePaisa);
        Assert.Equal(0, afterReturn.TopProducts.Sum(item => item.RevenuePaisa));
    }

    [Fact]
    public async Task Sequential_partial_returns_on_a_partially_paid_credit_sale_cap_refunds_and_credit_the_remainder()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Partial Refund Customer", null, null, 1_000_000, true)));
        var product = await CreateProductAsync(host, bootstrap, "PARTIAL-CAP", 10_000, 2_000, 5_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, null, 2_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 6_000, null, "BANK-PARTIAL-1")],
            null)));
        Assert.Equal(20_000, sale.GrandTotalPaisa);
        Assert.Equal(14_000, sale.CreditPaisa);

        var firstReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(sale.Items.Single().Id, 1_000, true)],
            "First partial return",
            bank.Id,
            "BANK-REFUND-1",
            null)));
        Assert.Equal(10_000, firstReturn.GrandTotalPaisa);
        Assert.Equal(6_000, firstReturn.RefundedPaisa);
        Assert.Equal(4_000, firstReturn.CreditPaisa);

        var secondReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(sale.Items.Single().Id, 1_000, true)],
            "Second partial return",
            bank.Id,
            null,
            null)));
        Assert.Equal(10_000, secondReturn.GrandTotalPaisa);
        Assert.Equal(0, secondReturn.RefundedPaisa);
        Assert.Equal(10_000, secondReturn.CreditPaisa);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(0, (await db.Customers.SingleAsync(item => item.Id == customer.Id)).BalancePaisa);
            Assert.Equal(0, await AccountBalanceAsync(db, "1020"));
            Assert.Equal(0, await AccountBalanceAsync(db, "1100"));
            await AssertJournalIntegrityAsync(db);
        }
    }

    private static async Task<SaveProductResultDto> CreateProductAsync(
        PosTestHost host,
        BootstrapDto bootstrap,
        string sku,
        long salePricePaisa,
        long openingQuantityMilli = 0,
        long openingUnitCostPaisa = 0)
    {
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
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
