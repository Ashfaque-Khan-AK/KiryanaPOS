using KiryanaPOS.Api;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.Infrastructure.Services;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class DemoDataSeederTests
{
    [Fact]
    public async Task Demo_seeder_requires_completed_owner_setup()
    {
        await using var host = await PosTestHost.CreateAsync();
        await using var db = host.CreateContext();
        var seeder = new DemoDataSeeder(db, new NumberSequenceAllocator(db));

        var exception = await Assert.ThrowsAsync<AppException>(() => seeder.SeedAsync());

        Assert.Equal("owner_setup_required", exception.Code);
        Assert.False(await db.AppSettings.AnyAsync(item => item.SettingKey == DemoDataSeeder.CompletionSettingKey));
    }

    [Fact]
    public async Task Demo_seeder_posts_realistic_idempotent_business_data_through_services()
    {
        await using var host = await PosTestHost.CreateAsync();
        await CompleteOwnerSetupAsync(host);
        await ShiftFiscalPeriodBackOneYearAsync(host);

        DemoDataSeedResult firstResult;
        await using (var db = host.CreateContext())
        {
            var seeder = new DemoDataSeeder(db, new NumberSequenceAllocator(db));
            firstResult = await seeder.SeedAsync();
        }

        Assert.False(firstResult.AlreadySeeded);
        Assert.Equal(3, firstResult.CashiersCreated);
        Assert.Equal(15, firstResult.ProductsCreated);
        Assert.Equal(4, firstResult.CustomersCreated);
        Assert.Equal(3, firstResult.SuppliersCreated);
        Assert.Equal(3, firstResult.PurchasesCreated);
        Assert.Equal(5, firstResult.SalesCreated);
        Assert.Equal(2, firstResult.ExpensesCreated);
        Assert.Equal(1, firstResult.HeldSalesCreated);

        Guid gheeProductId;
        await using (var db = host.CreateContext())
        {
            var timeZoneId = await db.Stores.Select(item => item.TimeZoneId).SingleAsync();
            var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            var businessNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timeZone);
            var businessDate = DateOnly.FromDateTime(businessNow.DateTime);
            var periods = await db.FiscalPeriods.OrderBy(item => item.StartDate).ToListAsync();
            Assert.Equal(2, periods.Count);
            var currentPeriod = periods.Single(item => item.Name == $"FY{businessNow.Year}");
            Assert.Equal(FiscalPeriodStatus.Open, currentPeriod.Status);
            Assert.True(currentPeriod.StartDate <= businessDate && currentPeriod.EndDate >= businessDate);

            Assert.Equal(4, await db.Users.CountAsync(item => !item.IsDeleted));
            var cashiers = await db.Users
                .Where(item => item.NormalizedUserName.StartsWith("CASHIER") && !item.IsDeleted)
                .OrderBy(item => item.UserName)
                .ToListAsync();
            Assert.Equal(new[] { "cashier1", "cashier2", "cashier3" }, cashiers.Select(item => item.UserName).ToArray());
            Assert.True(cashiers.Single(item => item.UserName == "cashier1").IsActive);
            Assert.True(cashiers.Single(item => item.UserName == "cashier2").IsActive);
            Assert.False(cashiers.Single(item => item.UserName == "cashier3").IsActive);

            var hasher = new PasswordHasher<User>();
            var cashier1 = cashiers.Single(item => item.UserName == "cashier1");
            Assert.NotEqual(DemoDataSeeder.DemoCashierPassword, cashier1.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success,
                hasher.VerifyHashedPassword(cashier1, cashier1.PasswordHash, DemoDataSeeder.DemoCashierPassword));

            var cashier2 = cashiers.Single(item => item.UserName == "cashier2");
            var discountOverride = await (
                from permissionOverride in db.UserPermissionOverrides
                join permission in db.Permissions on permissionOverride.PermissionId equals permission.Id
                where permissionOverride.UserId == cashier2.Id && permission.Code == "sales.discount.item"
                select permissionOverride).SingleAsync();
            Assert.True(discountOverride.IsGranted);

            Assert.Equal(15, await db.Products.CountAsync(item => item.Sku.StartsWith("DEMO-") && !item.IsDeleted));
            Assert.Equal(2, await db.ProductPrices.CountAsync(item => item.PriceType == PriceType.MinimumSale && item.IsActive));
            Assert.Equal(30, await db.ProductTranslations.CountAsync(item => item.LanguageCode == "ur" || item.LanguageCode == "sd"));
            Assert.Equal(12, await db.LocalizedResources.CountAsync(item => item.ResourceNamespace == "CategoryName"));
            Assert.Equal(8, await db.LocalizedResources.CountAsync(item => item.ResourceNamespace == "PaymentMethodName"));

            Assert.Equal(3, await db.Purchases.CountAsync());
            Assert.Equal(
                new[] { "DEMO-SI-1001", "DEMO-SI-2001", "DEMO-SI-3001" },
                await db.Purchases.OrderBy(item => item.SupplierInvoiceNumber)
                    .Select(item => item.SupplierInvoiceNumber!).ToArrayAsync());
            Assert.Equal(11_704_920, await db.Purchases.SumAsync(item => item.GrandTotalPaisa));
            Assert.Equal(6_815_000, await db.Purchases.SumAsync(item => item.PaidTotalPaisa));
            Assert.Equal(4_889_920, await db.Purchases.SumAsync(item => item.CreditPaisa));
            Assert.Equal(2, await db.ProductBatches.CountAsync());

            var ghee = await db.Products.SingleAsync(item => item.Sku == "DEMO-GHEE-1KG");
            gheeProductId = ghee.Id;
            var gheeBalance = await db.StockBalances.SingleAsync(item => item.ProductId == ghee.Id);
            Assert.Equal(3_000, gheeBalance.QuantityMilli);
            Assert.Equal(5_000, gheeBalance.ReorderLevelMilli);
            Assert.True(gheeBalance.QuantityMilli <= gheeBalance.ReorderLevelMilli);
            Assert.Equal(1, await db.NotificationLogs.CountAsync(
                item => item.TemplateCode == "LOW_STOCK" && item.RelatedDocumentId == ghee.Id));
            Assert.All(await db.StockBalances.ToListAsync(), balance => Assert.True(balance.QuantityMilli >= 0));

            Assert.Equal(5, await db.Sales.CountAsync());
            Assert.Equal(1_501_620, await db.Sales.SumAsync(item => item.GrandTotalPaisa));
            Assert.Equal(23_120, await db.Sales.SumAsync(item => item.TaxTotalPaisa));
            Assert.Equal(221_500, await db.Sales.SumAsync(item => item.CreditPaisa));
            Assert.Equal(221_500, await db.Customers
                .Where(item => item.Code == "CUS-DEMO02")
                .Select(item => item.BalancePaisa)
                .SingleAsync());
            Assert.Equal(3_280_000, await db.Suppliers
                .Where(item => item.Code == "SUP-DEMO01")
                .Select(item => item.BalancePaisa)
                .SingleAsync());
            Assert.Equal(0, await db.Suppliers
                .Where(item => item.Code == "SUP-DEMO02")
                .Select(item => item.BalancePaisa)
                .SingleAsync());
            Assert.Equal(1_609_920, await db.Suppliers
                .Where(item => item.Code == "SUP-DEMO03")
                .Select(item => item.BalancePaisa)
                .SingleAsync());

            Assert.Equal(2, await db.Expenses.CountAsync());
            Assert.Equal(160_000, await db.Expenses.SumAsync(item => item.AmountPaisa));
            Assert.Equal(1, await db.HeldSales.CountAsync());
            Assert.True(await db.AuditLogs.AnyAsync(item => item.Action == "demo.seed.completed"));

            var marker = await db.AppSettings.SingleAsync(
                item => item.SettingKey == DemoDataSeeder.CompletionSettingKey && item.BranchId == null);
            Assert.Equal(DemoDataSeeder.CompletionSettingValue, marker.SettingValue);

            var journalEntries = await db.JournalEntries.ToListAsync();
            Assert.NotEmpty(journalEntries);
            foreach (var entry in journalEntries)
            {
                var lines = await db.JournalLines.Where(item => item.JournalEntryId == entry.Id).ToListAsync();
                var debitTotal = lines.Sum(item => item.DebitPaisa);
                var creditTotal = lines.Sum(item => item.CreditPaisa);
                Assert.Equal(debitTotal, creditTotal);
                Assert.Equal(entry.TotalDebitPaisa, debitTotal);
                Assert.Equal(entry.TotalCreditPaisa, creditTotal);
            }
        }

        await using (var db = host.CreateContext())
        {
            var ownerId = await db.Users
                .Where(item => item.NormalizedUserName == "OWNER")
                .Select(item => item.Id)
                .SingleAsync();
            db.CurrentUserId = ownerId;
            var cashStatus = await new CashService(db, new NumberSequenceAllocator(db)).GetCashStatusAsync();
            Assert.True(cashStatus.IsOpen);
            Assert.Equal(323_220, cashStatus.ExpectedCashPaisa);
        }

        // A second run is short-circuited by the completion marker.
        await using (var db = host.CreateContext())
        {
            var second = await new DemoDataSeeder(db, new NumberSequenceAllocator(db)).SeedAsync();
            Assert.True(second.AlreadySeeded);
            Assert.Equal(0, second.CashiersCreated);
            Assert.Equal(0, second.ProductsCreated);
            Assert.Equal(0, second.PurchasesCreated);
            Assert.Equal(0, second.SalesCreated);
            Assert.Equal(0, second.ExpensesCreated);
            Assert.Equal(0, second.HeldSalesCreated);
        }

        // Removing only the marker simulates a partial/restarted fixture; per-record lookups must
        // not duplicate any business records while restoring the marker.
        await using (var db = host.CreateContext())
        {
            var marker = await db.AppSettings.SingleAsync(
                item => item.SettingKey == DemoDataSeeder.CompletionSettingKey && item.BranchId == null);
            db.AppSettings.Remove(marker);
            await db.SaveChangesAsync();
        }

        await using (var db = host.CreateContext())
        {
            var resumed = await new DemoDataSeeder(db, new NumberSequenceAllocator(db)).SeedAsync();
            Assert.False(resumed.AlreadySeeded);
            Assert.Equal(0, resumed.CashiersCreated + resumed.ProductsCreated + resumed.CustomersCreated
                + resumed.SuppliersCreated + resumed.PurchasesCreated + resumed.SalesCreated
                + resumed.ExpensesCreated + resumed.HeldSalesCreated);
        }

        await using (var db = host.CreateContext())
        {
            Assert.Equal(4, await db.Users.CountAsync(item => !item.IsDeleted));
            Assert.Equal(15, await db.Products.CountAsync(item => item.Sku.StartsWith("DEMO-") && !item.IsDeleted));
            Assert.Equal(3, await db.Purchases.CountAsync());
            Assert.Equal(5, await db.Sales.CountAsync());
            Assert.Equal(2, await db.Expenses.CountAsync());
            Assert.Equal(1, await db.HeldSales.CountAsync());
            Assert.Equal(30, await db.ProductTranslations.CountAsync());
            Assert.Equal(1, await db.NotificationLogs.CountAsync(
                item => item.TemplateCode == "LOW_STOCK" && item.RelatedDocumentId == gheeProductId));
            Assert.Equal(DemoDataSeeder.CompletionSettingValue, await db.AppSettings
                .Where(item => item.SettingKey == DemoDataSeeder.CompletionSettingKey && item.BranchId == null)
                .Select(item => item.SettingValue)
                .SingleAsync());
        }
    }

    private static async Task CompleteOwnerSetupAsync(PosTestHost host)
    {
        await using var db = host.CreateContext();
        var owner = await db.Users.SingleAsync(item => item.NormalizedUserName == "OWNER");
        owner.PasswordHash = new PasswordHasher<User>().HashPassword(owner, "OwnerDemoTest#2027");
        owner.MustChangePassword = false;
        await db.SaveChangesAsync();
    }

    private static async Task ShiftFiscalPeriodBackOneYearAsync(PosTestHost host)
    {
        await using var db = host.CreateContext();
        var period = await db.FiscalPeriods.SingleAsync();
        period.StartDate = period.StartDate.AddYears(-1);
        period.EndDate = period.EndDate.AddYears(-1);
        period.Name = $"FY{period.StartDate.Year}";
        await db.SaveChangesAsync();
    }
}
