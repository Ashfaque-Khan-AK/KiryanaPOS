using System.Globalization;
using System.Text.Json;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Finance;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Contracts.System;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.Infrastructure.Services;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class DeferredWorkflowTests
{
    [Fact]
    public async Task Category_and_payment_method_translations_round_trip_through_resources_and_audit()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var category = bootstrap.Categories.First();
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");

        Assert.Empty(await host.CatalogAsync(service => service.GetCategoryTranslationsAsync(category.Id)));
        Assert.Empty(await host.CatalogAsync(service => service.GetPaymentMethodTranslationsAsync(bank.Id)));

        var saved = await host.CatalogAsync(service =>
            service.SaveCategoryTranslationAsync(category.Id, new SaveEntityTranslationRequest("UR", "گروسری")));
        Assert.Equal("ur", saved.LanguageCode);
        Assert.Equal("گروسری", saved.Name);

        var updated = await host.CatalogAsync(service =>
            service.SaveCategoryTranslationAsync(category.Id, new SaveEntityTranslationRequest("ur", "گروسری اور کریانہ")));
        Assert.Equal("گروسری اور کریانہ", updated.Name);

        var methodSaved = await host.CatalogAsync(service =>
            service.SavePaymentMethodTranslationAsync(bank.Id, new SaveEntityTranslationRequest("ur", "بینک")));
        Assert.Equal("ur", methodSaved.LanguageCode);
        Assert.Equal("بینک", methodSaved.Name);

        var categoryTranslations = await host.CatalogAsync(service => service.GetCategoryTranslationsAsync(category.Id));
        Assert.Single(categoryTranslations);
        Assert.Equal("گروسری اور کریانہ", categoryTranslations[0].Name);

        var refreshed = await host.CatalogAsync(service => service.GetBootstrapAsync());
        Assert.Equal("گروسری اور کریانہ", refreshed.Categories.Single(item => item.Id == category.Id).Translations!.Single().Name);
        Assert.Equal("بینک", refreshed.PaymentMethods.Single(item => item.Id == bank.Id).Translations!.Single().Name);

        var invalidLanguage = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveCategoryTranslationAsync(category.Id, new SaveEntityTranslationRequest("xx", "Bad language"))));
        Assert.Equal("translation_language_invalid", invalidLanguage.Code);

        var emptyName = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveCategoryTranslationAsync(category.Id, new SaveEntityTranslationRequest("ur", "   "))));
        Assert.Equal("translation_name_invalid", emptyName.Code);

        await using var db = host.CreateContext();
        var audits = await db.AuditLogs
            .Where(item => item.Action == "category.translation_saved")
            .OrderBy(item => item.OccurredAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync();
        Assert.Equal(2, audits.Count);
        Assert.Null(audits[0].BeforeJson);
        using (var firstAfter = JsonDocument.Parse(audits[0].AfterJson!))
        {
            Assert.Equal("گروسری", firstAfter.RootElement.GetProperty("Value").GetString());
        }

        using (var secondBefore = JsonDocument.Parse(audits[1].BeforeJson!))
        using (var secondAfter = JsonDocument.Parse(audits[1].AfterJson!))
        {
            Assert.Equal("گروسری", secondBefore.RootElement.GetProperty("Value").GetString());
            Assert.Equal("گروسری اور کریانہ", secondAfter.RootElement.GetProperty("Value").GetString());
        }

        Assert.Equal("LocalizedResource", audits[1].EntityType);
        Assert.Contains(category.Id.ToString("D"), audits[1].Details);
        Assert.Contains("CategoryName", audits[1].Details);
        Assert.Contains(await db.LocalizedResources.ToListAsync(), item =>
            item.ResourceNamespace == "CategoryName"
            && item.ResourceKey == category.Id.ToString("D")
            && item.LanguageCode == "ur"
            && item.Value == "گروسری اور کریانہ");
        Assert.Contains(await db.LocalizedResources.ToListAsync(), item =>
            item.ResourceNamespace == "PaymentMethodName"
            && item.ResourceKey == bank.Id.ToString("D")
            && item.LanguageCode == "ur"
            && item.Value == "بینک");
    }

    [Fact]
    public async Task Minimum_price_override_wholesale_reference_credit_limit_and_stock_are_enforced()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "MIN-TEST", 15_000, 10_000, 0, 10_000);
        await host.CatalogAsync(service => service.SaveProductPriceAsync(
            product.Id, new SaveProductPriceRequest(product.UnitId, "MinimumSale", 14_000)));
        await host.CatalogAsync(service => service.SaveProductPriceAsync(
            product.Id, new SaveProductPriceRequest(product.UnitId, "Wholesale", 12_000)));
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Credit Limit Customer", null, null, 20_000, true)));

        var cashierId = await CreateCashierAsync(host, "minimum-price-cashier",
            ["sales.create", "sales.hold", "sales.view.all"]);

        var held = await host.SalesAsync(service => service.HoldSaleAsync(new CreateHeldSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, 13_000, 0)],
            0,
            "Below minimum hold")));
        Assert.Equal(13_000, held.GrandTotalPaisa);
        Assert.Equal(13_000, held.Items.Single().UnitPricePaisa);

        var resumed = await SalesAsAsync(host, cashierId, service => service.ResumeHeldSaleAsync(held.Id));
        Assert.Equal("Resumed", resumed.Status);

        CreateSaleRequest HeldSaleCheckout() => new(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 13_000, null, "MIN-HELD-1")],
            null,
            held.Id);

        var denied = await Assert.ThrowsAsync<AppException>(() =>
            SalesAsAsync(host, cashierId, service => service.CreateSaleAsync(HeldSaleCheckout())));
        Assert.Equal("minimum_price_override_required", denied.Code);
        Assert.Equal(403, denied.StatusCode);

        await using (var db = host.CreateContext())
        {
            var permissionId = await db.Permissions.Where(item => item.Code == "sales.price.override")
                .Select(item => item.Id).SingleAsync();
            db.UserPermissionOverrides.Add(new UserPermissionOverride
            {
                UserId = cashierId,
                PermissionId = permissionId,
                IsGranted = true
            });
            await db.SaveChangesAsync();
        }

        var completed = await SalesAsAsync(host, cashierId, service => service.CreateSaleAsync(HeldSaleCheckout()));
        Assert.Equal(13_000, completed.GrandTotalPaisa);
        Assert.Equal(13_000, completed.Items.Single().UnitPricePaisa);
        await using (var db = host.CreateContext())
        {
            var heldState = await db.HeldSales.Where(item => item.Id == held.Id).Select(item => item.Status).SingleAsync();
            Assert.Equal("Completed", heldState.ToString());
        }

        var retailSale = await SalesAsAsync(host, cashierId, service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 15_000, null, "RETAIL-ONLY-1")],
            null)));
        Assert.Equal(15_000, retailSale.Items.Single().UnitPricePaisa);
        Assert.Equal(15_000, retailSale.GrandTotalPaisa);

        var allowedCredit = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            [],
            null)));
        Assert.Equal(15_000, allowedCredit.GrandTotalPaisa);
        Assert.Equal(15_000, allowedCredit.CreditPaisa);
        var creditFailure = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                customer.Id,
                [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
                0,
                [],
                null))));
        Assert.Equal("credit_limit_exceeded", creditFailure.Code);

        var overStock = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                null,
                [new SaleLineRequest(product.Id, product.UnitId, 20_000, null, 0)],
                0,
                [new TenderRequest(bank.Id, 300_000, null, "OVER-STOCK-1")],
                null))));
        Assert.Equal("insufficient_stock", overStock.Code);
    }

    [Fact]
    public async Task Device_linked_sales_holds_and_expenses_create_owner_notifications_with_low_stock_dedupe()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "LOW-STOCK", 15_000, 10_000, 10_000, 5_000);
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var ownerId = await GetOwnerIdAsync(host);
        var device = await host.SystemAsync(service => service.RegisterDeviceAsync(
            new RegisterDeviceRequest("COUNTER-1", "Front Counter", "fingerprint-counter-1", "Desktop", "Windows", "1.0")));
        var correlationId = Guid.NewGuid();

        var firstSale = await SalesAsAsync(host, ownerId, service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 4_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 60_000, null, "DEVICE-SALE-1")],
            null,
            null,
            device.Id)),
            db =>
            {
                db.CurrentCorrelationId = correlationId;
                db.CurrentHttpMethod = "POST";
                db.CurrentPath = "/api/sales";
                db.CurrentIpAddress = "127.0.0.1";
            });
        Assert.Equal(device.Id, firstSale.DeviceRegistrationId);

        await using (var db = host.CreateContext())
        {
            var audit = await db.AuditLogs.SingleAsync(item =>
                item.Action == "sale.post" && item.EntityId == firstSale.Id.ToString());
            Assert.Equal(device.Id, audit.DeviceRegistrationId);
            Assert.Equal(correlationId, audit.CorrelationId);
            Assert.Equal("POST", audit.HttpMethod);
            Assert.Equal("/api/sales", audit.Path);
            Assert.Equal("127.0.0.1", audit.IpAddress);
            var lowStock = await db.NotificationLogs.Where(item => item.TemplateCode == "LOW_STOCK").ToListAsync();
            Assert.Single(lowStock);
            Assert.Equal(ownerId, lowStock[0].UserId);
            Assert.Equal("owner", lowStock[0].Recipient);
            Assert.Equal("InApp", lowStock[0].Channel.ToString());
            Assert.Equal("Sent", lowStock[0].Status.ToString());
            Assert.Equal(product.Id, lowStock[0].RelatedDocumentId);
            Assert.Contains(product.Sku, lowStock[0].Body);
        }

        await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 500, null, 0)],
            0,
            [new TenderRequest(bank.Id, 7_500, null, "DEVICE-SALE-2")],
            null,
            null,
            device.Id)));
        await using (var db = host.CreateContext())
        {
            Assert.Equal(1, await db.NotificationLogs.CountAsync(item => item.TemplateCode == "LOW_STOCK"));
        }

        var unread = await host.SystemAsync(service => service.GetNotificationsAsync(50, true));
        var firstAlert = Assert.Single(unread, item => item.TemplateCode == "LOW_STOCK");
        var read = await host.SystemAsync(service => service.MarkNotificationReadAsync(firstAlert.Id));
        Assert.Equal("Read", read.Status);
        Assert.NotNull(read.ReadAtUtc);

        await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 100, null, 0)],
            0,
            [new TenderRequest(bank.Id, 1_500, null, "DEVICE-SALE-3")],
            null,
            null,
            device.Id)));
        await using (var db = host.CreateContext())
        {
            var alerts = await db.NotificationLogs
                .Where(item => item.TemplateCode == "LOW_STOCK")
                .OrderBy(item => item.CreatedAtUtc)
                .ThenBy(item => item.Id)
                .ToListAsync();
            Assert.Equal(2, alerts.Count);
            Assert.Equal("Read", alerts[0].Status.ToString());
            Assert.Equal("Sent", alerts[1].Status.ToString());
        }

        var held = await host.SalesAsync(service => service.HoldSaleAsync(new CreateHeldSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            "Device hold",
            device.Id)));
        Assert.Equal(device.Id, held.DeviceRegistrationId);

        Guid expenseCategoryId;
        await using (var db = host.CreateContext())
        {
            expenseCategoryId = await db.ExpenseCategories
                .Where(item => item.IsActive && !item.IsDeleted)
                .Select(item => item.Id)
                .FirstAsync();
        }

        var expense = await host.CashAsync(service => service.CreateExpenseAsync(new CreateExpenseRequest(
            expenseCategoryId,
            bank.Id,
            2_500,
            "Utilities",
            "Power company",
            "EXP-REF-1",
            null,
            device.Id)));
        Assert.Equal(2_500, expense.AmountPaisa);

        await using (var db = host.CreateContext())
        {
            var expenseAlerts = await db.NotificationLogs
                .Where(item => item.TemplateCode == "EXPENSE_RECORDED")
                .ToListAsync();
            var alert = Assert.Single(expenseAlerts);
            Assert.Equal(ownerId, alert.UserId);
            Assert.Equal("owner", alert.Recipient);
            Assert.Equal(expense.Id, alert.RelatedDocumentId);
            Assert.Equal("Expense", alert.RelatedDocumentType.ToString());
            Assert.Equal("Sent", alert.Status.ToString());
            var audit = await db.AuditLogs.SingleAsync(item =>
                item.Action == "expense.post" && item.EntityId == expense.Id.ToString());
            Assert.Equal(device.Id, audit.DeviceRegistrationId);
        }

        var invalidSale = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                null,
                [new SaleLineRequest(product.Id, product.UnitId, 100, null, 0)],
                0,
                [new TenderRequest(bank.Id, 1_500, null, "INVALID-DEVICE-1")],
                null,
                null,
                Guid.NewGuid()))));
        Assert.Equal("device_registration_invalid", invalidSale.Code);

        var invalidExpense = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service =>
            service.CreateExpenseAsync(new CreateExpenseRequest(
                expenseCategoryId,
                bank.Id,
                1_000,
                "Invalid device expense",
                null,
                "INVALID-DEVICE-2",
                null,
                Guid.NewGuid()))));
        Assert.Equal("device_registration_invalid", invalidExpense.Code);

        await host.SystemAsync(service => service.RevokeDeviceAsync(device.Id));
        var revokedSale = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                null,
                [new SaleLineRequest(product.Id, product.UnitId, 100, null, 0)],
                0,
                [new TenderRequest(bank.Id, 1_500, null, "REVOKED-DEVICE-1")],
                null,
                null,
                device.Id))));
        Assert.Equal("device_registration_invalid", revokedSale.Code);
    }

    [Fact]
    public async Task Backdated_postings_require_an_existing_open_period_and_reject_future_dates()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "BACKDATE", 15_000, 10_000, 0, 5_000);
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var businessDate = DateOnly.ParseExact(bootstrap.Store.BusinessDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        Guid expenseCategoryId;
        DateOnly periodStart;
        DateOnly periodEnd;
        await using (var db = host.CreateContext())
        {
            var period = await db.FiscalPeriods.SingleAsync();
            periodStart = period.StartDate;
            periodEnd = period.EndDate;
            expenseCategoryId = await db.ExpenseCategories
                .Where(item => item.IsActive && !item.IsDeleted)
                .Select(item => item.Id)
                .FirstAsync();
            Assert.Equal(1, await db.FiscalPeriods.CountAsync());
        }

        var outsideDate = periodStart.AddDays(-1);
        var outsideTimestamp = LocalTimestamp(outsideDate, bootstrap.Store.TimeZoneId);
        var outsideSale = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                null,
                [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
                0,
                [new TenderRequest(bank.Id, 15_000, null, "OUTSIDE-SALE-1")],
                null,
                SaleDateUtc: outsideTimestamp))));
        Assert.Equal("period_not_open", outsideSale.Code);

        var outsideExpense = await Assert.ThrowsAsync<AppException>(() => host.CashAsync(service =>
            service.CreateExpenseAsync(new CreateExpenseRequest(
                expenseCategoryId,
                bank.Id,
                1_000,
                "Outside period",
                null,
                "OUTSIDE-EXP-1",
                outsideTimestamp))));
        Assert.Equal("period_not_open", outsideExpense.Code);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(1, await db.FiscalPeriods.CountAsync());
        }

        var insideTimestamp = DateTimeOffset.UtcNow;
        var insideSale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 15_000, null, "INSIDE-SALE-1")],
            null,
            SaleDateUtc: insideTimestamp)));
        Assert.Equal(insideTimestamp.ToUniversalTime(), insideSale.SaleDateUtc.ToUniversalTime());

        var insideExpense = await host.CashAsync(service => service.CreateExpenseAsync(new CreateExpenseRequest(
            expenseCategoryId,
            bank.Id,
            1_000,
            "Inside period",
            null,
            "INSIDE-EXP-1",
            insideTimestamp)));
        Assert.Equal(insideTimestamp.ToUniversalTime(), insideExpense.ExpenseDateUtc.ToUniversalTime());

        var futureSale = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                null,
                [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
                0,
                [new TenderRequest(bank.Id, 15_000, null, "FUTURE-SALE-1")],
                null,
                SaleDateUtc: DateTimeOffset.UtcNow.AddMinutes(5)))));
        Assert.Equal("posting_date_invalid", futureSale.Code);
        Assert.True(periodEnd >= periodStart);
    }

    [Fact]
    public async Task Finance_admin_protects_system_accounts_rejects_cycles_and_manages_period_lifecycle()
    {
        await using var host = await PosTestHost.CreateAsync();
        var accounts = await host.FinanceAsync(service => service.GetAccountsAsync());
        var systemAccount = accounts.First(item => item.IsSystemAccount);

        var protectedFailure = await Assert.ThrowsAsync<AppException>(() => host.FinanceAsync(service =>
            service.SaveAccountAsync(new SaveAccountRequest(
                systemAccount.Id,
                "9999",
                systemAccount.Name,
                systemAccount.AccountType,
                systemAccount.NormalBalance,
                systemAccount.ParentAccountId,
                systemAccount.Description,
                systemAccount.IsActive))));
        Assert.Equal("system_account_protected", protectedFailure.Code);

        var parent = await host.FinanceAsync(service => service.SaveAccountAsync(new SaveAccountRequest(
            null, "9100", "Custom Expense Parent", "Expense", "Debit", null, "Parent account")));
        var child = await host.FinanceAsync(service => service.SaveAccountAsync(new SaveAccountRequest(
            null, "9101", "Custom Expense Child", "Expense", "Debit", parent.Id, "Child account")));

        var duplicate = await Assert.ThrowsAsync<AppException>(() => host.FinanceAsync(service =>
            service.SaveAccountAsync(new SaveAccountRequest(
                null, "9100", "Duplicate Code", "Expense", "Debit", null, null))));
        Assert.Equal("account_code_duplicate", duplicate.Code);

        var cycle = await Assert.ThrowsAsync<AppException>(() => host.FinanceAsync(service =>
            service.SaveAccountAsync(new SaveAccountRequest(
                parent.Id, parent.Code, parent.Name, parent.AccountType, parent.NormalBalance, child.Id, parent.Description, parent.IsActive))));
        Assert.Equal("account_parent_invalid", cycle.Code);

        var updatedParent = await host.FinanceAsync(service => service.SaveAccountAsync(new SaveAccountRequest(
            parent.Id, parent.Code, parent.Name, parent.AccountType, parent.NormalBalance, null, "Updated parent account", true)));
        Assert.Equal("Updated parent account", updatedParent.Description);

        await using (var db = host.CreateContext())
        {
            var audit = await db.AuditLogs.SingleAsync(item =>
                item.Action == "finance.account_updated" && item.EntityId == parent.Id.ToString());
            Assert.Contains("Parent account", audit.BeforeJson);
            Assert.Contains("Updated parent account", audit.AfterJson);
        }

        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "CLOSED-PERIOD", 15_000, 10_000, 0, 5_000);
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");

        var periods = await host.FinanceAsync(service => service.GetFiscalPeriodsAsync());
        var current = periods.Single(item =>
            string.CompareOrdinal(item.StartDate, DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) <= 0
            && string.CompareOrdinal(item.EndDate, DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) >= 0);

        var overlap = await Assert.ThrowsAsync<AppException>(() => host.FinanceAsync(service =>
            service.SaveFiscalPeriodAsync(new SaveFiscalPeriodRequest(null, "Overlapping Period", current.StartDate, current.EndDate))));
        Assert.Equal("fiscal_period_overlap", overlap.Code);

        var currentStart = DateOnly.ParseExact(current.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var currentEnd = DateOnly.ParseExact(current.EndDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var nextStart = currentEnd.AddDays(1);
        var nextEnd = nextStart.AddYears(1).AddDays(-1);
        var next = await host.FinanceAsync(service => service.SaveFiscalPeriodAsync(new SaveFiscalPeriodRequest(
            null,
            "Next Fiscal Period",
            nextStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            nextEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));
        Assert.Equal("Open", next.Status);

        var closeOrder = await Assert.ThrowsAsync<AppException>(() => host.FinanceAsync(service =>
            service.CloseFiscalPeriodAsync(current.Id)));
        Assert.Equal("fiscal_period_close_order", closeOrder.Code);

        var closedNext = await host.FinanceAsync(service => service.CloseFiscalPeriodAsync(next.Id));
        Assert.Equal("Closed", closedNext.Status);
        Assert.NotNull(closedNext.ClosedAtUtc);

        var closedCurrent = await host.FinanceAsync(service => service.CloseFiscalPeriodAsync(current.Id));
        Assert.Equal("Closed", closedCurrent.Status);

        var editClosed = await Assert.ThrowsAsync<AppException>(() => host.FinanceAsync(service =>
            service.SaveFiscalPeriodAsync(new SaveFiscalPeriodRequest(current.Id, "Renamed Closed", current.StartDate, current.EndDate))));
        Assert.Equal("period_closed", editClosed.Code);

        var closedSale = await Assert.ThrowsAsync<AppException>(() => host.SalesAsync(service =>
            service.CreateSaleAsync(new CreateSaleRequest(
                null,
                [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
                0,
                [new TenderRequest(bank.Id, 15_000, null, "CLOSED-PERIOD-1")],
                null))));
        Assert.Equal("period_closed", closedSale.Code);

        var reopened = await host.FinanceAsync(service => service.ReopenFiscalPeriodAsync(current.Id));
        Assert.Equal("Open", reopened.Status);
        Assert.Null(reopened.ClosedAtUtc);

        var edited = await host.FinanceAsync(service => service.SaveFiscalPeriodAsync(new SaveFiscalPeriodRequest(
            current.Id, "Current Fiscal Period Renamed", current.StartDate, current.EndDate)));
        Assert.Equal("Current Fiscal Period Renamed", edited.Name);

        await using (var db = host.CreateContext())
        {
            Assert.True(await db.AuditLogs.AnyAsync(item =>
                item.Action == "finance.fiscal_period_created" && item.EntityId == next.Id.ToString() && item.AfterJson != null));
            Assert.True(await db.AuditLogs.AnyAsync(item =>
                item.Action == "finance.fiscal_period_closed" && item.EntityId == current.Id.ToString()));
            Assert.True(await db.AuditLogs.AnyAsync(item =>
                item.Action == "finance.fiscal_period_reopened" && item.EntityId == current.Id.ToString()));
            Assert.True(await db.AuditLogs.AnyAsync(item =>
                item.Action == "finance.fiscal_period_updated" && item.EntityId == current.Id.ToString()
                && item.BeforeJson != null && item.AfterJson != null));
        }
    }

    [Fact]
    public async Task Customer_and_supplier_statements_and_end_of_day_report_reconcile_real_transactions()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var businessDate = DateOnly.ParseExact(bootstrap.Store.BusinessDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var mainProduct = await CreateProductAsync(host, bootstrap, "EOD-MAIN", 15_000, 10_000, 4_000, 10_000);
        var lowProduct = await CreateProductAsync(host, bootstrap, "EOD-LOW", 5_000, 4_000, 5_000, 2_000);
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Statement Customer", "03001234567", "Lahore", 100_000, true)));
        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Statement Supplier", null, null, 100_000, true)));

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(mainProduct.Id, mainProduct.UnitId, 2_000, null, 0)],
            0,
            [],
            null)));
        Assert.Equal(30_000, sale.GrandTotalPaisa);
        Assert.Equal(30_000, sale.CreditPaisa);

        await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(new PartyPaymentRequest(
            customer.Id, bank.Id, 12_000, "CUST-PAY-1", "Part payment")));
        await host.PartyAsync(service => service.PaySupplierAsync(new PartyPaymentRequest(
            supplier.Id, bank.Id, 5_000, "SUP-PAY-1", "Supplier advance")));

        Guid expenseCategoryId;
        await using (var db = host.CreateContext())
        {
            expenseCategoryId = await db.ExpenseCategories
                .Where(item => item.IsActive && !item.IsDeleted)
                .OrderBy(item => item.Name)
                .Select(item => item.Id)
                .FirstAsync();
        }

        var expense = await host.CashAsync(service => service.CreateExpenseAsync(new CreateExpenseRequest(
            expenseCategoryId,
            bank.Id,
            3_000,
            "Shop electricity",
            "Power company",
            "EOD-EXP-1")));
        Assert.Equal(3_000, expense.AmountPaisa);

        var customerStatement = await host.ReportsAsync(service =>
            service.GetCustomerStatementAsync(customer.Id, businessDate, businessDate));
        Assert.Equal("Customer", customerStatement.PartyType);
        Assert.Equal(customer.Id, customerStatement.PartyId);
        Assert.Equal(0, customerStatement.OpeningBalancePaisa);
        Assert.Equal(18_000, customerStatement.ClosingBalancePaisa);
        Assert.Equal(2, customerStatement.Lines.Count);
        Assert.Equal(30_000, customerStatement.Lines[0].DebitPaisa);
        Assert.Equal(30_000, customerStatement.Lines[0].BalancePaisa);
        Assert.Equal(12_000, customerStatement.Lines[1].CreditPaisa);
        Assert.Equal(18_000, customerStatement.Lines[1].BalancePaisa);

        var supplierStatement = await host.ReportsAsync(service =>
            service.GetSupplierStatementAsync(supplier.Id, businessDate, businessDate));
        Assert.Equal("Supplier", supplierStatement.PartyType);
        Assert.Equal(0, supplierStatement.OpeningBalancePaisa);
        Assert.Equal(-5_000, supplierStatement.ClosingBalancePaisa);
        var supplierLine = Assert.Single(supplierStatement.Lines);
        Assert.Equal(5_000, supplierLine.DebitPaisa);
        Assert.Equal(0, supplierLine.CreditPaisa);
        Assert.Equal(-5_000, supplierLine.BalancePaisa);

        var invalidRange = await Assert.ThrowsAsync<AppException>(() => host.ReportsAsync(service =>
            service.GetCustomerStatementAsync(customer.Id, businessDate.AddDays(1), businessDate)));
        Assert.Equal("date_range_invalid", invalidRange.Code);

        var eod = await host.ReportsAsync(service => service.GetEndOfDayReportAsync(businessDate));
        Assert.Equal(businessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), eod.BusinessDate);
        Assert.Equal(bootstrap.Store.StoreName, eod.StoreName);
        Assert.Equal(bootstrap.Store.BranchName, eod.BranchName);
        Assert.Equal(bootstrap.Store.OperatorName, eod.GeneratedBy);
        Assert.True(eod.CashSessionOpen);
        Assert.Equal(0, eod.OpeningFloatPaisa);
        Assert.Equal(0, eod.CashInPaisa);
        Assert.Equal(0, eod.CashOutPaisa);
        Assert.Equal(0, eod.ExpectedCashPaisa);
        Assert.Equal(1, eod.SaleCount);
        Assert.Equal(0, eod.ReturnCount);
        Assert.Equal(30_000, eod.SalesPaisa);
        Assert.Equal(0, eod.ReturnsPaisa);
        Assert.Equal(30_000, eod.NetRevenuePaisa);
        Assert.Equal(20_000, eod.CogsPaisa);
        Assert.Equal(10_000, eod.GrossProfitPaisa);
        Assert.Equal(3_000, eod.ExpensesPaisa);
        Assert.Equal(7_000, eod.NetProfitPaisa);
        Assert.Equal(18_000, eod.ReceivablesPaisa);
        Assert.Equal(0, eod.PayablesPaisa);
        Assert.Equal(88_000, eod.InventoryValuePaisa);
        Assert.Equal(1, eod.LowStockCount);
        Assert.Equal(lowProduct.Id, Assert.Single(eod.LowStockItems).ProductId);

        var bankSummary = eod.PaymentMethods.Single(item => item.MethodName == bank.Name);
        Assert.Equal(12_000, bankSummary.MoneyInPaisa);
        Assert.Equal(8_000, bankSummary.MoneyOutPaisa);
        Assert.Equal(4_000, bankSummary.NetPaisa);
        var expenseRow = Assert.Single(eod.Expenses);
        Assert.Equal(expense.Id, expenseRow.Id);
        Assert.Equal(3_000, expenseRow.AmountPaisa);
        Assert.False(expenseRow.IsReversal);
    }

    [Fact]
    public async Task Backdated_customer_sales_produce_chronological_statement_balances_and_historical_end_of_day()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var businessDate = DateOnly.ParseExact(bootstrap.Store.BusinessDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var product = await CreateProductAsync(host, bootstrap, "BACKDATE-STMT", 15_000, 10_000, 0, 5_000);
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Backdated Customer", null, null, 100_000, true)));
        await using (var db = host.CreateContext())
        {
            var prices = await db.ProductPrices.Where(item => item.ProductId == product.Id).ToListAsync();
            foreach (var price in prices)
            {
                price.EffectiveFromUtc = LocalTimestamp(businessDate.AddDays(-3), bootstrap.Store.TimeZoneId);
            }

            await db.SaveChangesAsync();
        }

        var periods = await host.FinanceAsync(service => service.GetFiscalPeriodsAsync());
        var current = periods.Single(item =>
            string.CompareOrdinal(item.StartDate, businessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) <= 0
            && string.CompareOrdinal(item.EndDate, businessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) >= 0);
        var currentStart = DateOnly.ParseExact(current.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var extendedStart = currentStart < businessDate.AddDays(-2) ? currentStart : businessDate.AddDays(-2);
        await host.FinanceAsync(service => service.SaveFiscalPeriodAsync(new SaveFiscalPeriodRequest(
            current.Id,
            current.Name,
            extendedStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            current.EndDate)));

        var laterSale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            [],
            null,
            SaleDateUtc: DateTimeOffset.UtcNow.AddSeconds(-1))));
        var earlierSale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            [],
            null,
            SaleDateUtc: LocalTimestamp(businessDate.AddDays(-1), bootstrap.Store.TimeZoneId))));
        Assert.Equal(15_000, laterSale.GrandTotalPaisa);
        Assert.Equal(15_000, earlierSale.GrandTotalPaisa);

        var statement = await host.ReportsAsync(service =>
            service.GetCustomerStatementAsync(customer.Id, businessDate.AddDays(-2), businessDate));
        Assert.Equal(2, statement.Lines.Count);
        Assert.Equal(earlierSale.DocumentNumber, statement.Lines[0].DocumentNumber);
        Assert.Equal(laterSale.DocumentNumber, statement.Lines[1].DocumentNumber);
        Assert.Equal(15_000, statement.Lines[0].BalancePaisa);
        Assert.Equal(30_000, statement.Lines[1].BalancePaisa);
        Assert.Equal(30_000, statement.ClosingBalancePaisa);

        var historicalEndOfDay = await host.ReportsAsync(service =>
            service.GetEndOfDayReportAsync(businessDate.AddDays(-1)));
        Assert.False(historicalEndOfDay.CashSessionOpen);
        Assert.Null(historicalEndOfDay.CashSessionDocumentNumber);
        Assert.Equal(0, historicalEndOfDay.OpeningFloatPaisa);
        Assert.Equal(0, historicalEndOfDay.ExpectedCashPaisa);
        Assert.Equal(1, historicalEndOfDay.SaleCount);
        Assert.Equal(15_000, historicalEndOfDay.SalesPaisa);
    }

    [Fact]
    public async Task Database_triggers_reject_mutating_posted_financial_fields_and_negative_stock()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var product = await CreateProductAsync(host, bootstrap, "TRIGGER-TEST", 15_000, 10_000, 0, 5_000);
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, product.UnitId, 1_000, null, 0)],
            0,
            [new TenderRequest(bank.Id, 15_000, null, "TRIGGER-SALE-1")],
            null)));

        var saleId = sale.Id.ToString("D").ToUpperInvariant();
        await using (var db = host.CreateContext())
        {
            await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"Sales\" SET \"GrandTotalPaisa\" = 1 WHERE \"Id\" = {saleId}"));
        }

        var productId = product.Id.ToString("D").ToUpperInvariant();
        await using (var db = host.CreateContext())
        {
            await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"StockBalances\" SET \"QuantityMilli\" = -1 WHERE \"ProductId\" = {productId}"));
        }

        Guid journalId;
        await using (var db = host.CreateContext())
        {
            journalId = await db.JournalEntries.Where(item => item.SourceDocumentId == sale.Id)
                .Select(item => item.Id).SingleAsync();
        }

        var journalKey = journalId.ToString("D").ToUpperInvariant();
        await using (var db = host.CreateContext())
        {
            await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"JournalEntries\" SET \"TotalDebitPaisa\" = 1 WHERE \"Id\" = {journalKey}"));
        }
    }

    private sealed record ProductSetup(Guid Id, string Sku, Guid UnitId);

    private static async Task<ProductSetup> CreateProductAsync(
        PosTestHost host,
        BootstrapDto bootstrap,
        string sku,
        long salePricePaisa,
        long openingCostPaisa,
        long reorderLevelMilli,
        long openingQuantityMilli)
    {
        var categoryId = bootstrap.Categories.First().Id;
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var product = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            sku,
            $"Product {sku}",
            categoryId,
            unit.Id,
            salePricePaisa,
            0,
            reorderLevelMilli,
            true,
            openingQuantityMilli,
            openingCostPaisa)));
        await using var db = host.CreateContext();
        var unitId = await db.ProductUnits
            .Where(item => item.ProductId == product.Id)
            .OrderByDescending(item => item.IsDefaultSaleUnit)
            .Select(item => item.Id)
            .FirstAsync();
        return new ProductSetup(product.Id, product.Sku, unitId);
    }

    private static async Task<Guid> GetOwnerIdAsync(PosTestHost host)
    {
        await using var db = host.CreateContext();
        return await db.Users.Where(item => item.NormalizedUserName == "OWNER").Select(item => item.Id).SingleAsync();
    }

    private static async Task<Guid> CreateCashierAsync(PosTestHost host, string userName, string[] grantedPermissions)
    {
        await using var db = host.CreateContext();
        var storeId = await db.Stores.Select(item => item.Id).SingleAsync();
        var cashierRole = await db.Roles.SingleAsync(item => item.NormalizedName == "CASHIER");
        var cashier = new User
        {
            StoreId = storeId,
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            FullName = "Test Cashier",
            PasswordHash = "test-only",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            RowVersion = 1
        };
        db.Users.Add(cashier);
        db.UserRoles.Add(new UserRole { UserId = cashier.Id, RoleId = cashierRole.Id });
        var permissionIds = await db.Permissions
            .Where(item => grantedPermissions.Contains(item.Code))
            .Select(item => item.Id)
            .ToListAsync();
        foreach (var permissionId in permissionIds)
        {
            db.UserPermissionOverrides.Add(new UserPermissionOverride
            {
                UserId = cashier.Id,
                PermissionId = permissionId,
                IsGranted = true
            });
        }

        await db.SaveChangesAsync();
        return cashier.Id;
    }

    private static async Task<T> SalesAsAsync<T>(
        PosTestHost host,
        Guid userId,
        Func<ISalesService, Task<T>> action,
        Action<KiryanaDbContext>? configure = null)
    {
        await using var db = host.CreateContext();
        db.CurrentUserId = userId;
        configure?.Invoke(db);
        return await action(new SalesService(db, new NumberSequenceAllocator(db)));
    }

    private static DateTimeOffset LocalTimestamp(DateOnly date, string timeZoneId)
    {
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (Exception)
        {
            zone = TimeZoneInfo.CreateCustomTimeZone("TestFallback", TimeSpan.FromHours(5), "Test", "Test");
        }

        var local = DateTime.SpecifyKind(date.ToDateTime(new TimeOnly(12, 0)), DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
