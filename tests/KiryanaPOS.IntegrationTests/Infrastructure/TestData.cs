using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Purchasing;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Infrastructure.Persistence;

namespace KiryanaPOS.IntegrationTests.Infrastructure;

internal sealed record Basics(
    Store Store,
    Branch Branch,
    User User,
    Account CashAccount,
    Account SalesAccount,
    Account ReceivableAccount,
    Account InventoryAccount,
    Account CogsAccount,
    Account PayableAccount,
    PaymentMethod CashMethod,
    FiscalPeriod FiscalPeriod);

internal sealed record ProductFixture(Unit Unit, Product Product, ProductUnit ProductUnit);

internal static class TestData
{
    public static async Task<Basics> SeedBasicsAsync(KiryanaDbContext db)
    {
        var store = new Store
        {
            Code = "STORE",
            Name = "Test Kiryana Store",
            DefaultLanguageCode = "en"
        };
        db.Stores.Add(store);

        var branch = new Branch
        {
            StoreId = store.Id,
            Code = "MAIN",
            Name = "Main Branch",
            IsHeadOffice = true
        };
        db.Branches.Add(branch);

        var user = new User
        {
            StoreId = store.Id,
            HomeBranchId = branch.Id,
            UserName = "owner",
            NormalizedUserName = "OWNER",
            FullName = "Test Owner",
            PasswordHash = "test-only-hash"
        };
        db.Users.Add(user);

        var cash = NewAccount(store.Id, "1000", "Cash in Hand", AccountType.Asset, NormalBalance.Debit, control: true);
        var sales = NewAccount(store.Id, "4000", "Sales Revenue", AccountType.Income, NormalBalance.Credit);
        var receivable = NewAccount(store.Id, "1100", "Accounts Receivable", AccountType.Asset, NormalBalance.Debit, control: true);
        var inventory = NewAccount(store.Id, "1200", "Inventory", AccountType.Asset, NormalBalance.Debit, control: true);
        var cogs = NewAccount(store.Id, "5000", "Cost of Goods Sold", AccountType.Expense, NormalBalance.Debit);
        var payable = NewAccount(store.Id, "2000", "Accounts Payable", AccountType.Liability, NormalBalance.Credit, control: true);
        db.Accounts.AddRange(cash, sales, receivable, inventory, cogs, payable);

        var cashMethod = new PaymentMethod
        {
            StoreId = store.Id,
            Code = "CASH",
            Name = "Cash",
            Kind = PaymentMethodKind.Cash,
            AccountId = cash.Id,
            IsCashDrawer = true,
            IsSystemMethod = true
        };
        db.PaymentMethods.Add(cashMethod);

        var period = new FiscalPeriod
        {
            StoreId = store.Id,
            Name = "FY2026",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31)
        };
        db.FiscalPeriods.Add(period);

        await db.SaveChangesAsync();

        return new Basics(store, branch, user, cash, sales, receivable, inventory, cogs, payable, cashMethod, period);
    }

    public static async Task<ProductFixture> AddProductAsync(
        KiryanaDbContext db,
        Basics basics,
        string sku = "SUGAR-1KG",
        string unitCode = "KG")
    {
        var unit = new Unit
        {
            Code = unitCode,
            Name = "Kilogram",
            Symbol = "kg",
            Dimension = UnitDimension.Mass
        };
        var product = new Product
        {
            StoreId = basics.Store.Id,
            BaseUnitId = unit.Id,
            Sku = sku,
            Name = "Sugar",
            IsStockTracked = true
        };
        var productUnit = new ProductUnit
        {
            ProductId = product.Id,
            UnitId = unit.Id,
            ConversionNumerator = 1,
            ConversionDenominator = 1,
            IsBaseUnit = true,
            IsDefaultSaleUnit = true,
            IsDefaultPurchaseUnit = true
        };
        db.AddRange(unit, product, productUnit);
        await db.SaveChangesAsync();
        return new ProductFixture(unit, product, productUnit);
    }

    public static Account NewAccount(
        Guid storeId,
        string code,
        string name,
        AccountType type,
        NormalBalance normalBalance,
        bool control = false)
    {
        return new Account
        {
            StoreId = storeId,
            Code = code,
            Name = name,
            AccountType = type,
            NormalBalance = normalBalance,
            IsControlAccount = control,
            IsSystemAccount = control
        };
    }

    public static Sale CreateValidSale(
        Basics basics,
        Guid? customerId,
        string documentNumber = "INV-000001",
        Guid? branchId = null)
    {
        var hasCustomer = customerId is not null;
        return new Sale
        {
            StoreId = basics.Store.Id,
            BranchId = branchId ?? basics.Branch.Id,
            DocumentNumber = documentNumber,
            CustomerId = customerId,
            SoldByUserId = basics.User.Id,
            Status = SaleStatus.Posted,
            SubtotalPaisa = 9_500,
            LineDiscountTotalPaisa = 0,
            InvoiceDiscountPaisa = 0,
            TaxTotalPaisa = 0,
            GrandTotalPaisa = 9_500,
            PaidTotalPaisa = hasCustomer ? 4_000 : 9_500,
            AdvanceAppliedPaisa = hasCustomer ? 1_000 : 0,
            CreditPaisa = hasCustomer ? 4_500 : 0,
            ChangePaisa = 0,
            CostOfGoodsSoldPaisa = 6_000
        };
    }

    public static JournalEntry CreateBalancedJournal(Basics basics, string documentNumber = "JV-000001")
    {
        var entry = new JournalEntry
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            FiscalPeriodId = basics.FiscalPeriod.Id,
            DocumentNumber = documentNumber,
            PostingDate = new DateOnly(2026, 12, 29),
            Description = "Test journal",
            SourceDocumentType = DocumentType.JournalEntry,
            TotalDebitPaisa = 1_000,
            TotalCreditPaisa = 1_000,
            PostedByUserId = basics.User.Id
        };
        return entry;
    }

    public static Customer CreateCustomer(Basics basics, string code = "CUST-1", string name = "Ahmed")
    {
        return new Customer
        {
            StoreId = basics.Store.Id,
            Code = code,
            Name = name,
            Phone = "03001234567"
        };
    }

    public static Purchase CreateValidPurchase(Basics basics, Guid supplierId, string documentNumber = "PUR-000001")
    {
        return new Purchase
        {
            StoreId = basics.Store.Id,
            BranchId = basics.Branch.Id,
            DocumentNumber = documentNumber,
            SupplierId = supplierId,
            Status = PurchaseStatus.Posted,
            GrossTotalPaisa = 20_000,
            LineDiscountTotalPaisa = 0,
            InvoiceDiscountPaisa = 0,
            TaxTotalPaisa = 0,
            GrandTotalPaisa = 20_000,
            PaidTotalPaisa = 5_000,
            AdvanceAppliedPaisa = 0,
            CreditPaisa = 15_000
        };
    }
}
