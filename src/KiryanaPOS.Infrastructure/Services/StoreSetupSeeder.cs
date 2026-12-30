using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace KiryanaPOS.Infrastructure.Services;

/// <summary>
/// Creates the single-store, single-branch operating baseline on first run: store, branch,
/// local operator, roles/permissions, chart of accounts, units, categories, payment methods,
/// expense categories, fiscal year, cash register and an open cash session with zero float.
/// The operation is transactional and idempotent.
/// </summary>
public sealed class StoreSetupSeeder : IStoreSetupService
{
    private readonly KiryanaDbContext _db;
    private readonly INumberSequenceAllocator _allocator;
    private readonly IConfiguration _configuration;
    private readonly ILogger<StoreSetupSeeder> _logger;

    public StoreSetupSeeder(
        KiryanaDbContext db,
        INumberSequenceAllocator allocator,
        IConfiguration configuration,
        ILogger<StoreSetupSeeder> logger)
    {
        _db = db;
        _allocator = allocator;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task EnsureSeededAsync(CancellationToken cancellationToken = default)
    {
        if (await _db.Stores.AnyAsync(cancellationToken))
        {
            return;
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        if (await _db.Stores.AnyAsync(cancellationToken))
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var storeName = _configuration["Store:Name"] ?? "My Kiryana Store";
        var branchName = _configuration["Store:BranchName"] ?? "Main Branch";
        var city = _configuration["Store:City"];

        var store = new Store
        {
            Code = "MAIN",
            Name = storeName,
            Phone = _configuration["Store:Phone"],
            AddressLine1 = _configuration["Store:Address"],
            City = city,
            CurrencyCode = "PKR",
            TimeZoneId = "Asia/Karachi",
            DefaultLanguageCode = "en",
            IsActive = true,
            CreatedAtUtc = now,
            RowVersion = 1
        };
        _db.Stores.Add(store);
        await _db.SaveChangesAsync(cancellationToken);

        var branch = new Branch
        {
            StoreId = store.Id,
            Code = "MAIN",
            Name = branchName,
            City = city,
            IsHeadOffice = true,
            IsActive = true,
            CreatedAtUtc = now,
            RowVersion = 1
        };
        _db.Branches.Add(branch);
        await _db.SaveChangesAsync(cancellationToken);

        var owner = new User
        {
            StoreId = store.Id,
            HomeBranchId = branch.Id,
            UserName = "owner",
            NormalizedUserName = "OWNER",
            FullName = _configuration["Store:OperatorName"] ?? "Store Owner",
            PasswordHash = "!local-operator-mode",
            SecurityStamp = Guid.CreateVersion7(),
            IsActive = true,
            MustChangePassword = false,
            CreatedAtUtc = now,
            RowVersion = 1
        };
        _db.Users.Add(owner);
        await _db.SaveChangesAsync(cancellationToken);

        var accounts = BuildAccounts(store.Id, now);
        _db.Accounts.AddRange(accounts);
        var units = BuildUnits();
        _db.Units.AddRange(units);
        var categories = BuildCategories(store.Id, now);
        _db.Categories.AddRange(categories);
        await _db.SaveChangesAsync(cancellationToken);

        var accountByCode = accounts.ToDictionary(account => account.Code, StringComparer.Ordinal);

        var paymentMethods = new[]
        {
            NewPaymentMethod(store.Id, now, "CASH", "Cash", PaymentMethodKind.Cash, accountByCode[AccountCodes.CashInDrawer].Id, true, sortOrder: 1),
            NewPaymentMethod(store.Id, now, "CARD", "Card", PaymentMethodKind.Card, accountByCode[AccountCodes.CardClearing].Id, false, sortOrder: 2),
            NewPaymentMethod(store.Id, now, "BANK", "Bank Transfer", PaymentMethodKind.BankTransfer, accountByCode[AccountCodes.BankClearing].Id, false, sortOrder: 3),
            NewPaymentMethod(store.Id, now, "WALLET", "Mobile Wallet", PaymentMethodKind.MobileWallet, accountByCode[AccountCodes.WalletClearing].Id, false, sortOrder: 4)
        };
        _db.PaymentMethods.AddRange(paymentMethods);

        var expenseCategories = new[]
        {
            NewExpenseCategory(store.Id, now, "RENT", "Rent", accountByCode[AccountCodes.RentExpense].Id),
            NewExpenseCategory(store.Id, now, "UTIL", "Utilities", accountByCode[AccountCodes.UtilitiesExpense].Id),
            NewExpenseCategory(store.Id, now, "SAL", "Salaries", accountByCode[AccountCodes.SalariesExpense].Id),
            NewExpenseCategory(store.Id, now, "TRANS", "Transport", accountByCode[AccountCodes.TransportExpense].Id),
            NewExpenseCategory(store.Id, now, "OTHER", "Other Expenses", accountByCode[AccountCodes.OtherExpense].Id)
        };
        _db.ExpenseCategories.AddRange(expenseCategories);

        var year = BusinessTime.ToBusinessDate(now, store.TimeZoneId).Year;
        var period = new FiscalPeriod
        {
            StoreId = store.Id,
            Name = $"FY{year}",
            StartDate = new DateOnly(year, 1, 1),
            EndDate = new DateOnly(year, 12, 31),
            Status = FiscalPeriodStatus.Open
        };
        _db.FiscalPeriods.Add(period);

        var register = new CashRegister
        {
            StoreId = store.Id,
            BranchId = branch.Id,
            Code = "MAIN",
            Name = "Main Counter",
            IsActive = true,
            CreatedAtUtc = now,
            RowVersion = 1
        };
        _db.CashRegisters.Add(register);

        var permissions = new[]
        {
            NewPermission("catalog.manage", "Manage products and catalog", "Catalog"),
            NewPermission("sales.post", "Post sales", "Sales"),
            NewPermission("sales.return", "Post sale returns", "Sales"),
            NewPermission("purchases.post", "Post purchases", "Purchasing"),
            NewPermission("parties.manage", "Manage customers and suppliers", "Parties"),
            NewPermission("cash.manage", "Manage cash sessions and expenses", "Cash"),
            NewPermission("reports.view", "View reports", "Reports"),
            NewPermission("settings.manage", "Manage settings", "Settings")
        };
        _db.Permissions.AddRange(permissions);

        var ownerRole = new Role
        {
            StoreId = store.Id,
            Name = "Owner",
            NormalizedName = "OWNER",
            Description = "Full store access",
            IsSystemRole = true,
            IsActive = true,
            CreatedAtUtc = now,
            RowVersion = 1
        };
        var cashierRole = new Role
        {
            StoreId = store.Id,
            Name = "Cashier",
            NormalizedName = "CASHIER",
            Description = "Point-of-sale operator",
            IsSystemRole = true,
            IsActive = true,
            CreatedAtUtc = now,
            RowVersion = 1
        };
        _db.Roles.AddRange(ownerRole, cashierRole);

        _db.UserRoles.Add(new UserRole
        {
            UserId = owner.Id,
            RoleId = ownerRole.Id,
            AssignedAtUtc = now,
            AssignedByUserId = owner.Id
        });

        foreach (var permission in permissions)
        {
            _db.RolePermissions.Add(new RolePermission
            {
                RoleId = ownerRole.Id,
                PermissionId = permission.Id,
                GrantedAtUtc = now,
                GrantedByUserId = owner.Id
            });
        }

        _db.RolePermissions.Add(new RolePermission
        {
            RoleId = cashierRole.Id,
            PermissionId = permissions.Single(item => item.Code == "sales.post").Id,
            GrantedAtUtc = now,
            GrantedByUserId = owner.Id
        });

        await _db.SaveChangesAsync(cancellationToken);

        var context = new PostingContext(store, branch, owner, BusinessTime.ToBusinessDate(now, store.TimeZoneId));
        var sessionNumber = await PostingSupport.ReserveNumberAsync(
            _db,
            _allocator,
            context,
            DocumentType.CashSession,
            cancellationToken);

        var session = new CashSession
        {
            StoreId = store.Id,
            BranchId = branch.Id,
            CashRegisterId = register.Id,
            DocumentNumber = sessionNumber,
            OpenedByUserId = owner.Id,
            OpenedAtUtc = now,
            OpeningFloatPaisa = 0,
            Status = CashSessionStatus.Open,
            Notes = "First-run session with zero opening float",
            CreatedAtUtc = now,
            RowVersion = 1
        };
        _db.CashSessions.Add(session);

        PostingSupport.AddAudit(_db, context, "setup.seed", nameof(Store), store.Id, "Seeded baseline store configuration.");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation("Initial store baseline created for {StoreName} with cash session {SessionNumber}.", store.Name, sessionNumber);
    }

    private static List<Account> BuildAccounts(Guid storeId, DateTimeOffset now)
    {
        Account Make(string code, string name, AccountType type, NormalBalance normal, bool system, bool control = false) => new()
        {
            StoreId = storeId,
            Code = code,
            Name = name,
            AccountType = type,
            NormalBalance = normal,
            IsSystemAccount = system,
            IsControlAccount = control,
            IsActive = true,
            CreatedAtUtc = now,
            RowVersion = 1
        };

        return
        [
            Make(AccountCodes.CashInDrawer, "Cash in Drawer", AccountType.Asset, NormalBalance.Debit, true, true),
            Make(AccountCodes.CardClearing, "Card Clearing", AccountType.Asset, NormalBalance.Debit, true, true),
            Make(AccountCodes.BankClearing, "Bank Clearing", AccountType.Asset, NormalBalance.Debit, true, true),
            Make(AccountCodes.WalletClearing, "Mobile Wallet Clearing", AccountType.Asset, NormalBalance.Debit, true, true),
            Make(AccountCodes.OtherClearing, "Other Clearing", AccountType.Asset, NormalBalance.Debit, true, true),
            Make(AccountCodes.AccountsReceivable, "Accounts Receivable", AccountType.Asset, NormalBalance.Debit, true, true),
            Make(AccountCodes.Inventory, "Inventory", AccountType.Asset, NormalBalance.Debit, true, true),
            Make(AccountCodes.AccountsPayable, "Accounts Payable", AccountType.Liability, NormalBalance.Credit, true, true),
            Make(AccountCodes.TaxPayable, "Tax Payable", AccountType.Liability, NormalBalance.Credit, true),
            Make(AccountCodes.OwnerEquity, "Owner's Equity", AccountType.Equity, NormalBalance.Credit, false),
            Make(AccountCodes.OpeningBalanceEquity, "Opening Balance Equity", AccountType.Equity, NormalBalance.Credit, true),
            Make(AccountCodes.SalesRevenue, "Sales Revenue", AccountType.Income, NormalBalance.Credit, true),
            Make(AccountCodes.SalesReturns, "Sales Returns", AccountType.Income, NormalBalance.Debit, true),
            Make(AccountCodes.InventoryAdjustmentGain, "Inventory Adjustment Gain", AccountType.Income, NormalBalance.Credit, true),
            Make(AccountCodes.PurchasePriceVariance, "Purchase Price Variance", AccountType.Income, NormalBalance.Credit, true),
            Make(AccountCodes.CostOfGoodsSold, "Cost of Goods Sold", AccountType.Expense, NormalBalance.Debit, true),
            Make(AccountCodes.InventoryWriteOff, "Inventory Write-Off", AccountType.Expense, NormalBalance.Debit, true),
            Make(AccountCodes.CashOverShort, "Cash Over / Short", AccountType.Expense, NormalBalance.Debit, true),
            Make(AccountCodes.RentExpense, "Rent Expense", AccountType.Expense, NormalBalance.Debit, false),
            Make(AccountCodes.UtilitiesExpense, "Utilities Expense", AccountType.Expense, NormalBalance.Debit, false),
            Make(AccountCodes.SalariesExpense, "Salaries Expense", AccountType.Expense, NormalBalance.Debit, false),
            Make(AccountCodes.TransportExpense, "Transport Expense", AccountType.Expense, NormalBalance.Debit, false),
            Make(AccountCodes.OtherExpense, "Other Expenses", AccountType.Expense, NormalBalance.Debit, false)
        ];
    }

    private static Unit[] BuildUnits() =>
    [
        new() { Code = "PC", Name = "Piece", Symbol = "pc", Dimension = UnitDimension.Count },
        new() { Code = "KG", Name = "Kilogram", Symbol = "kg", Dimension = UnitDimension.Mass },
        new() { Code = "GM", Name = "Gram", Symbol = "g", Dimension = UnitDimension.Mass },
        new() { Code = "LTR", Name = "Litre", Symbol = "L", Dimension = UnitDimension.Volume },
        new() { Code = "ML", Name = "Millilitre", Symbol = "ml", Dimension = UnitDimension.Volume },
        new() { Code = "DOZEN", Name = "Dozen", Symbol = "dz", Dimension = UnitDimension.Count }
    ];

    private static Category[] BuildCategories(Guid storeId, DateTimeOffset now)
    {
        Category Make(string code, string name, int sortOrder) => new()
        {
            StoreId = storeId,
            Code = code,
            Name = name,
            SortOrder = sortOrder,
            IsActive = true,
            IsDeleted = false,
            CreatedAtUtc = now,
            RowVersion = 1
        };

        return
        [
            Make("GEN", "General", 1),
            Make("BEV", "Beverages", 2),
            Make("GRO", "Grocery", 3),
            Make("DAI", "Dairy", 4),
            Make("SNA", "Snacks", 5),
            Make("HOU", "Household", 6)
        ];
    }

    private static PaymentMethod NewPaymentMethod(
        Guid storeId,
        DateTimeOffset now,
        string code,
        string name,
        PaymentMethodKind kind,
        Guid accountId,
        bool isCashDrawer,
        int sortOrder) => new()
    {
        StoreId = storeId,
        Code = code,
        Name = name,
        Kind = kind,
        AccountId = accountId,
        IsCashDrawer = isCashDrawer,
        RequiresReference = false,
        IsSystemMethod = true,
        IsActive = true,
        SortOrder = sortOrder,
        CreatedAtUtc = now,
        RowVersion = 1
    };

    private static ExpenseCategory NewExpenseCategory(Guid storeId, DateTimeOffset now, string code, string name, Guid accountId) => new()
    {
        StoreId = storeId,
        Code = code,
        Name = name,
        ExpenseAccountId = accountId,
        IsActive = true,
        CreatedAtUtc = now,
        RowVersion = 1
    };

    private static Permission NewPermission(string code, string name, string module) => new()
    {
        Code = code,
        Name = name,
        Module = module,
        IsActive = true
    };
}
