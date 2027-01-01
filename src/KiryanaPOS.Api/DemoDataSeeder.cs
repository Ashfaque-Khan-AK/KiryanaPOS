using System.Globalization;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Application.Sales;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Finance;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Api;

public sealed record DemoDataSeedResult(
    bool AlreadySeeded,
    int CashiersCreated,
    int ProductsCreated,
    int CustomersCreated,
    int SuppliersCreated,
    int PurchasesCreated,
    int SalesCreated,
    int ExpensesCreated,
    int HeldSalesCreated)
{
    public string ToConsoleSummary() => AlreadySeeded
        ? "Demo data is already seeded (demo.seed.version=1). No changes were made."
        : $"Demo data seeded successfully: {CashiersCreated} cashiers, {ProductsCreated} products, "
          + $"{CustomersCreated} customers, {SuppliersCreated} suppliers, {PurchasesCreated} purchases, "
          + $"{SalesCreated} sales, {ExpensesCreated} expenses, {HeldSalesCreated} held bills. "
          + $"Demo cashier password: {DemoDataSeeder.DemoCashierPassword}";
}

/// <summary>
/// Explicit, idempotent demo fixture created only by the <c>--seed-demo</c> CLI switch.
/// It never writes business tables directly: every transaction, posting, audit and stock movement
/// goes through the production application services. Re-running resumes missing records and the
/// completion marker in AppSettings prevents duplicate work once the fixture is complete.
/// </summary>
public sealed class DemoDataSeeder
{
    public const string DemoCashierPassword = "DemoCashier#2027";
    public const string CompletionSettingKey = "demo.seed.version";
    public const string CompletionSettingValue = "1";
    private const string PendingOwnerSentinel = "!local-operator-mode";
    private static readonly PasswordHasher<User> PasswordHasher = new();

    private readonly KiryanaDbContext _db;
    private readonly ICatalogService _catalog;
    private readonly IInventoryService _inventory;
    private readonly IPartyService _parties;
    private readonly IPurchasingService _purchasing;
    private readonly ISalesService _sales;
    private readonly ICashService _cash;
    private readonly IFinanceAdminService _finance;

    public DemoDataSeeder(KiryanaDbContext db, INumberSequenceAllocator allocator)
    {
        _db = db;
        _catalog = new CatalogService(db, allocator);
        _inventory = new InventoryService(db, allocator);
        _parties = new PartyService(db, allocator);
        _purchasing = new PurchasingService(db, allocator);
        _sales = new SalesService(db, allocator);
        _cash = new CashService(db, allocator);
        _finance = new FinanceAdminService(db);
    }

    private sealed record DemoProduct(
        string Sku,
        string Name,
        string CategoryCode,
        string UnitCode,
        long SalePricePaisa,
        int TaxRateBasisPoints,
        long ReorderLevelMilli,
        string? UrduName,
        string? SindhiName,
        string Barcode,
        bool IsBatchTracked = false,
        bool IsExpiryTracked = false);

    private static readonly DemoProduct[] DemoProducts =
    [
        new("DEMO-RICE-1KG", "Super Basmati Rice 1kg", "GRO", "KG", 32_000, 0, 5_000,
            "باسمتی چاول", "باسمتي چانور", "8900000000101"),
        new("DEMO-SUGAR-1KG", "Refined Sugar 1kg", "GRO", "KG", 16_500, 0, 5_000,
            "چینی", "کنڊ", "8900000000102"),
        new("DEMO-OIL-5L", "Cooking Oil 5L Bottle", "GRO", "PC", 225_000, 0, 3_000,
            "کھانے کا تیل", "کاڌي جو تيل", "8900000000103"),
        new("DEMO-LENTILS-1KG", "Red Lentils 1kg", "GRO", "KG", 28_000, 0, 5_000,
            "مسور دال", "مسور دال", "8900000000104"),
        new("DEMO-BESAN-1KG", "Gram Flour 1kg", "GRO", "PC", 42_000, 0, 3_000,
            "بیسن", "ٻيسن", "8900000000105"),
        new("DEMO-SALT-800G", "Iodized Salt 800g", "GRO", "PC", 6_000, 0, 5_000,
            "نمک", "لوڻ", "8900000000106"),
        new("DEMO-TEA-950G", "Premium Black Tea 950g", "GRO", "PC", 115_000, 0, 3_000,
            "چائے کی پتی", "چانهه جي پتي", "8900000000107"),
        new("DEMO-MILK-1L", "Full Cream Milk 1L", "DAI", "PC", 22_000, 0, 10_000,
            "دودھ", "کير", "8900000000108", IsBatchTracked: true, IsExpiryTracked: true),
        new("DEMO-YOGURT-1KG", "Fresh Yogurt 1kg", "DAI", "PC", 28_000, 0, 5_000,
            "دہی", "دہي", "8900000000109", IsBatchTracked: true, IsExpiryTracked: true),
        new("DEMO-GHEE-1KG", "Pure Desi Ghee 1kg", "DAI", "PC", 185_000, 0, 5_000,
            "دیسی گھی", "ديشي گيهه", "8900000000110"),
        new("DEMO-BISCUIT-FAM", "Tea Biscuit Family Pack", "SNA", "PC", 10_000, 1_700, 10_000,
            "بسکٹ", "بسڪٽ", "8900000000111"),
        new("DEMO-CHIPS-70G", "Potato Chips 70g", "SNA", "PC", 6_000, 1_700, 12_000,
            "آلو چپس", "آلو چپس", "8900000000112"),
        new("DEMO-COLA-1.5L", "Cola Soft Drink 1.5L", "BEV", "PC", 18_000, 1_700, 12_000,
            "کولا مشروب", "ڪولا مشروب", "8900000000113"),
        new("DEMO-DETERGENT-1KG", "Laundry Detergent 1kg", "HOU", "PC", 26_000, 1_700, 5_000,
            "کپڑے دھونے کا پاؤڈر", "ڪپڙا ڌوئڻ جو پائوڊر", "8900000000114"),
        new("DEMO-SOAP-100G", "Bath Soap 100g", "HOU", "PC", 13_000, 0, 10_000,
            "نہانے کا صابن", "غسل جو صابن", "8900000000115")
    ];

    private static readonly (string Code, string Urdu, string Sindhi)[] CategoryTranslations =
    [
        ("GEN", "عمومی", "عام"),
        ("BEV", "مشروبات", "مشروبات"),
        ("GRO", "گروسری", "گروسري"),
        ("DAI", "ڈیری", "ڊيري"),
        ("SNA", "اسنیکس", "اسنڪس"),
        ("HOU", "گھریلو سامان", "گھريلو سامان")
    ];

    private static readonly (string Code, string Urdu, string Sindhi)[] PaymentTranslations =
    [
        ("CASH", "نقد", "نقد"),
        ("CARD", "کارڈ", "ڪارڊ"),
        ("BANK", "بینک ٹرانسفر", "بينڪ ٽرانسفر"),
        ("WALLET", "موبائل والٹ", "موبائل والٽ")
    ];

    public async Task<DemoDataSeedResult> SeedAsync(CancellationToken cancellationToken = default)
    {
        var ct = cancellationToken;
        var store = await _db.Stores
            .Where(item => item.IsActive)
            .OrderBy(item => item.Code)
            .FirstOrDefaultAsync(ct)
            ?? throw new AppException("setup_missing", "The store has not been initialized.", 503);

        var owner = await (from user in _db.Users
                           join userRole in _db.UserRoles on user.Id equals userRole.UserId
                           join role in _db.Roles on userRole.RoleId equals role.Id
                           where user.StoreId == store.Id
                                 && user.IsActive && !user.IsDeleted
                                 && role.NormalizedName == "OWNER" && role.IsActive && !role.IsDeleted
                           select user).FirstOrDefaultAsync(ct)
                    ?? throw new AppException("owner_missing", "No active Owner account exists for the store.", 409);

        if (owner.PasswordHash == PendingOwnerSentinel)
        {
            throw AppException.Conflict("owner_setup_required",
                "Complete the first-run Owner setup before seeding demo data.");
        }

        _db.CurrentUserId = owner.Id;

        var existingMarker = await _db.AppSettings.FirstOrDefaultAsync(
            item => item.StoreId == store.Id
                    && item.BranchId == null
                    && item.SettingKey == CompletionSettingKey,
            ct);
        if (existingMarker?.SettingValue == CompletionSettingValue)
        {
            return EmptyResult(alreadySeeded: true);
        }

        // Demo postings use the current business date, so make sure an open fiscal period covers
        // it. If a prior period exists (for example the baseline was initialized last year), add
        // the current calendar year through the production finance administration service.
        await EnsureOpenFiscalPeriodAsync(store.TimeZoneId, ct);

        var bootstrap = await _catalog.GetBootstrapAsync(ct);
        var storeId = bootstrap.Store.StoreId;
        var branchId = bootstrap.Store.BranchId;
        var categories = bootstrap.Categories.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var units = bootstrap.Units.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var paymentMethods = bootstrap.PaymentMethods.ToDictionary(item => item.Code, StringComparer.OrdinalIgnoreCase);
        var productsBySku = DemoProducts.ToDictionary(item => item.Sku, StringComparer.Ordinal);

        var cashiersCreated = 0;
        var productsCreated = 0;
        var customersCreated = 0;
        var suppliersCreated = 0;
        var purchasesCreated = 0;
        var salesCreated = 0;
        var expensesCreated = 0;
        var heldSalesCreated = 0;

        // 1. Cashier accounts. SecurityApi only exposes cashier creation over HTTP, so the CLI
        // fixture inserts users through the same hashing and role assignment rules and audits it.
        var cashierRole = await _db.Roles.SingleAsync(
            item => item.StoreId == storeId && item.NormalizedName == "CASHIER" && item.IsActive && !item.IsDeleted,
            ct);
        var cashierDefinitions = new[]
        {
            (UserName: "cashier1", FullName: "Bilal Ahmed", Phone: "0300-1112233", Discount: 5, IsActive: true, AddDiscountPermission: false),
            (UserName: "cashier2", FullName: "Sana Khan", Phone: "0300-2223344", Discount: 10, IsActive: true, AddDiscountPermission: true),
            (UserName: "cashier3", FullName: "Usman Ali", Phone: "0300-3334455", Discount: 0, IsActive: false, AddDiscountPermission: false)
        };
        var cashierIds = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;
        foreach (var definition in cashierDefinitions)
        {
            var normalized = definition.UserName.ToUpperInvariant();
            var user = await _db.Users.FirstOrDefaultAsync(
                item => item.StoreId == storeId && item.NormalizedUserName == normalized,
                ct);
            if (user is null)
            {
                user = new User
                {
                    StoreId = storeId,
                    HomeBranchId = branchId,
                    UserName = definition.UserName,
                    NormalizedUserName = normalized,
                    FullName = definition.FullName,
                    Phone = definition.Phone,
                    PasswordHash = string.Empty,
                    SecurityStamp = Guid.CreateVersion7(),
                    IsActive = definition.IsActive,
                    MustChangePassword = false,
                    MaximumDiscountPercent = definition.Discount,
                    CreatedAtUtc = now,
                    CreatedByUserId = owner.Id,
                    RowVersion = 1
                };
                user.PasswordHash = PasswordHasher.HashPassword(user, DemoCashierPassword);
                _db.Users.Add(user);
                _db.UserRoles.Add(new UserRole
                {
                    UserId = user.Id,
                    RoleId = cashierRole.Id,
                    AssignedAtUtc = now,
                    AssignedByUserId = owner.Id
                });
                AddAudit(storeId, branchId, owner.Id, "demo.seed.cashier_created", nameof(User), user.Id.ToString(),
                    $"Seeded demo cashier '{definition.UserName}' ({definition.FullName}).");
                cashiersCreated++;
            }

            cashierIds[definition.UserName] = user.Id;
        }

        var discountPermissionId = await _db.Permissions
            .Where(item => item.Code == "sales.discount.item" && item.IsActive)
            .Select(item => (Guid?)item.Id)
            .FirstOrDefaultAsync(ct);
        if (discountPermissionId is { } permissionId && cashierIds.TryGetValue("cashier2", out var cashier2Id))
        {
            var existingOverride = await _db.UserPermissionOverrides.FirstOrDefaultAsync(
                item => item.UserId == cashier2Id && item.PermissionId == permissionId,
                ct);
            if (existingOverride is null)
            {
                var permissionOverride = new UserPermissionOverride
                {
                    UserId = cashier2Id,
                    PermissionId = permissionId,
                    IsGranted = true,
                    ChangedByUserId = owner.Id,
                    ChangedAtUtc = now
                };
                _db.UserPermissionOverrides.Add(permissionOverride);
                AddAudit(storeId, branchId, owner.Id, "demo.seed.permission_override",
                    nameof(UserPermissionOverride), permissionOverride.Id.ToString(),
                    "Granted sales.discount.item to demo cashier2 in addition to role defaults.");
            }
        }
        await _db.SaveChangesAsync(ct);

        // 2. Localized category and payment labels for the multilingual UI.
        foreach (var translation in CategoryTranslations)
        {
            if (!categories.TryGetValue(translation.Code, out var category)) continue;
            await EnsureCategoryTranslationAsync(category.Id, "ur", translation.Urdu, ct);
            await EnsureCategoryTranslationAsync(category.Id, "sd", translation.Sindhi, ct);
        }
        foreach (var translation in PaymentTranslations)
        {
            if (!paymentMethods.TryGetValue(translation.Code, out var method)) continue;
            await EnsurePaymentMethodTranslationAsync(method.Id, "ur", translation.Urdu, ct);
            await EnsurePaymentMethodTranslationAsync(method.Id, "sd", translation.Sindhi, ct);
        }

        // 3. Products start with zero opening stock; inventory enters through purchases (and one
        // explicit opening adjustment for ghee to exercise the low-stock alert path).
        var productIds = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var definition in DemoProducts)
        {
            var existingProductId = await _db.Products
                .Where(item => item.StoreId == storeId && item.Sku == definition.Sku && !item.IsDeleted)
                .Select(item => (Guid?)item.Id)
                .FirstOrDefaultAsync(ct);
            if (existingProductId is { } id)
            {
                productIds[definition.Sku] = id;
                continue;
            }

            var translations = new List<SaveProductTranslationRequest>();
            if (!string.IsNullOrWhiteSpace(definition.UrduName))
                translations.Add(new SaveProductTranslationRequest("ur", definition.UrduName));
            if (!string.IsNullOrWhiteSpace(definition.SindhiName))
                translations.Add(new SaveProductTranslationRequest("sd", definition.SindhiName));

            var saved = await _catalog.SaveProductAsync(new SaveProductRequest(
                Id: null,
                Sku: definition.Sku,
                Name: definition.Name,
                CategoryId: categories[definition.CategoryCode].Id,
                BaseUnitId: units[definition.UnitCode].Id,
                SalePricePaisa: definition.SalePricePaisa,
                TaxRateBasisPoints: definition.TaxRateBasisPoints,
                ReorderLevelMilli: definition.ReorderLevelMilli,
                IsActive: true,
                Barcode: definition.Barcode,
                IsBatchTracked: definition.IsBatchTracked,
                IsExpiryTracked: definition.IsExpiryTracked,
                Translations: translations.Count == 0 ? null : translations), ct);
            productIds[definition.Sku] = saved.Id;
            productsCreated++;
        }

        var minimumPrices = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["DEMO-RICE-1KG"] = 29_000,
            ["DEMO-TEA-950G"] = 105_000
        };
        foreach (var (sku, minimumPrice) in minimumPrices)
        {
            var productId = productIds[sku];
            var productUnit = (await _catalog.GetProductUnitsAsync(productId, ct)).FirstOrDefault();
            if (productUnit is null) continue;
            var alreadyHasMinimum = await _db.ProductPrices.AnyAsync(
                item => item.ProductId == productId
                        && item.ProductUnitId == productUnit.Id
                        && item.PriceType == PriceType.MinimumSale,
                ct);
            if (!alreadyHasMinimum)
            {
                await _catalog.SaveProductPriceAsync(productId,
                    new SaveProductPriceRequest(productUnit.Id, "MinimumSale", minimumPrice), ct);
            }
        }

        // 4. Customers and suppliers with realistic credit limits and fixed demo codes.
        async Task<Guid> EnsureCustomerAsync(string code, string name, string phone, string address, long creditLimitPaisa)
        {
            var existingId = await _db.Customers
                .Where(item => item.StoreId == storeId && item.Code == code && !item.IsDeleted)
                .Select(item => (Guid?)item.Id)
                .FirstOrDefaultAsync(ct);
            if (existingId is { } id) return id;
            var saved = await _parties.SaveCustomerAsync(
                new SavePartyRequest(null, code, name, phone, address, creditLimitPaisa, true), ct);
            customersCreated++;
            return saved.Id;
        }

        async Task<Guid> EnsureSupplierAsync(string code, string name, string phone, string address, long creditLimitPaisa)
        {
            var existingId = await _db.Suppliers
                .Where(item => item.StoreId == storeId && item.Code == code && !item.IsDeleted)
                .Select(item => (Guid?)item.Id)
                .FirstOrDefaultAsync(ct);
            if (existingId is { } id) return id;
            var saved = await _parties.SaveSupplierAsync(
                new SavePartyRequest(null, code, name, phone, address, creditLimitPaisa, true), ct);
            suppliersCreated++;
            return saved.Id;
        }

        var customerAhmed = await EnsureCustomerAsync("CUS-DEMO01", "Muhammad Ahmed", "0300-1000001",
            "Shop 12, Jodia Bazar, Karachi", 5_000_000);
        var customerFatima = await EnsureCustomerAsync("CUS-DEMO02", "Fatima Bibi", "0300-1000002",
            "House 44, Block 6, Gulshan-e-Iqbal, Karachi", 3_000_000);
        var customerAli = await EnsureCustomerAsync("CUS-DEMO03", "Ali Raza", "0300-1000003",
            "Flat 3B, PECHS, Karachi", 2_000_000);
        var customerAyeshaTraders = await EnsureCustomerAsync("CUS-DEMO04", "Ayesha Traders", "0300-1000004",
            "Shop 7, Bolton Market, Karachi", 10_000_000);
        _ = customerAhmed;
        _ = customerAli;

        var supplierGrocery = await EnsureSupplierAsync("SUP-DEMO01", "Karachi Wholesale Supply", "0300-2000001",
            "Warehouse 2, SITE Area, Karachi", 20_000_000);
        var supplierDairy = await EnsureSupplierAsync("SUP-DEMO02", "Fresh Dairy Distributors", "0300-2000002",
            "Dairy Farm Road, Malir, Karachi", 5_000_000);
        var supplierSnacks = await EnsureSupplierAsync("SUP-DEMO03", "Al-Madina Snacks & Beverages", "0300-2000003",
            "Sector 15, Korangi Industrial Area, Karachi", 10_000_000);

        Guid ProductId(string sku) => productIds[sku];
        var bankMethodId = paymentMethods["BANK"].Id;
        var cardMethodId = paymentMethods["CARD"].Id;
        var cashMethodId = paymentMethods["CASH"].Id;
        var walletMethodId = paymentMethods["WALLET"].Id;

        async Task EnsurePurchaseAsync(
            Guid supplierId,
            string invoiceNumber,
            IReadOnlyList<PurchaseLineRequest> lines,
            IReadOnlyList<TenderRequest> payments,
            string notes)
        {
            if (await _db.Purchases.AnyAsync(
                    item => item.StoreId == storeId && item.SupplierInvoiceNumber == invoiceNumber, ct))
                return;
            await _purchasing.CreatePurchaseAsync(
                new CreatePurchaseRequest(supplierId, invoiceNumber, lines, 0, payments, notes), ct);
            purchasesCreated++;
        }

        // 5. Purchases supply initial stock with a mix of full bank payment and supplier credit.
        await EnsurePurchaseAsync(supplierGrocery, "DEMO-SI-1001",
            [
                new PurchaseLineRequest(ProductId("DEMO-RICE-1KG"), null, 50_000, 27_000, 0),
                new PurchaseLineRequest(ProductId("DEMO-SUGAR-1KG"), null, 40_000, 14_000, 0),
                new PurchaseLineRequest(ProductId("DEMO-OIL-5L"), null, 12_000, 185_000, 0),
                new PurchaseLineRequest(ProductId("DEMO-LENTILS-1KG"), null, 30_000, 23_500, 0),
                new PurchaseLineRequest(ProductId("DEMO-BESAN-1KG"), null, 24_000, 35_000, 0),
                new PurchaseLineRequest(ProductId("DEMO-SALT-800G"), null, 40_000, 4_500, 0),
                new PurchaseLineRequest(ProductId("DEMO-TEA-950G"), null, 15_000, 95_000, 0)
            ],
            [new TenderRequest(bankMethodId, 4_000_000, null, "DEMO-BANK-PUR-1001")],
            "[DEMO] Dry grocery opening purchase; partial bank payment and supplier credit.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await EnsurePurchaseAsync(supplierDairy, "DEMO-SI-2001",
            [
                new PurchaseLineRequest(ProductId("DEMO-MILK-1L"), null, 40_000, 18_500, 0,
                    BatchNumber: "DEMO-MILK-001", ExpiryDate: today.AddDays(30),
                    ManufacturingDate: today.AddDays(-3)),
                new PurchaseLineRequest(ProductId("DEMO-YOGURT-1KG"), null, 25_000, 23_000, 0,
                    BatchNumber: "DEMO-YOG-001", ExpiryDate: today.AddDays(10),
                    ManufacturingDate: today.AddDays(-2))
            ],
            [new TenderRequest(bankMethodId, 1_315_000, null, "DEMO-BANK-PUR-2001")],
            "[DEMO] Dairy opening purchase with batch and expiry tracking; fully paid by bank.");

        await EnsurePurchaseAsync(supplierSnacks, "DEMO-SI-3001",
            [
                new PurchaseLineRequest(ProductId("DEMO-BISCUIT-FAM"), null, 60_000, 7_800, 0),
                new PurchaseLineRequest(ProductId("DEMO-CHIPS-70G"), null, 80_000, 4_500, 0),
                new PurchaseLineRequest(ProductId("DEMO-COLA-1.5L"), null, 48_000, 14_000, 0),
                new PurchaseLineRequest(ProductId("DEMO-DETERGENT-1KG"), null, 36_000, 21_000, 0),
                new PurchaseLineRequest(ProductId("DEMO-SOAP-100G"), null, 48_000, 9_800, 0)
            ],
            [new TenderRequest(bankMethodId, 1_500_000, null, "DEMO-BANK-PUR-3001")],
            "[DEMO] Snacks, beverages and household opening purchase; partial bank payment and supplier credit.");

        // 6. Ghee is intentionally kept below reorder level using a real stock adjustment.
        var gheeId = ProductId("DEMO-GHEE-1KG");
        if (!await _db.StockMovements.AnyAsync(item => item.StoreId == storeId && item.ProductId == gheeId, ct))
        {
            await _inventory.CreateAdjustmentAsync(new CreateStockAdjustmentRequest(
                "Increase",
                "Demo opening stock for low-stock demonstration",
                [new StockAdjustmentLineRequest(gheeId, 3_000, 150_000,
                    "Three units received; reorder level is five so a low-stock alert is raised.")],
                "[DEMO] Ghee opening adjustment"), ct);
        }

        // 7. Ensure a cash session exists before any cash sale or cash expense is posted.
        var cashStatus = await _cash.GetCashStatusAsync(ct);
        if (!cashStatus.IsOpen)
        {
            await _cash.OpenSessionAsync(new OpenCashSessionRequest(500_000,
                "Demo opening float for --seed-demo"), ct);
        }

        // Sales cover cash, card, mobile wallet and customer credit (Udhar) with exact tender totals.
        async Task EnsureSaleAsync(
            string noteMarker,
            Guid? customerId,
            IReadOnlyList<(string Sku, long QuantityMilli)> items,
            Func<long, IReadOnlyList<TenderRequest>> buildTenders)
        {
            if (await _db.Sales.AnyAsync(item => item.StoreId == storeId && item.Notes == noteMarker, ct))
                return;
            var calculationLines = new List<SaleCalculationLine>();
            var saleLines = new List<SaleLineRequest>();
            foreach (var (sku, quantityMilli) in items)
            {
                var definition = productsBySku[sku];
                calculationLines.Add(new SaleCalculationLine(
                    quantityMilli, definition.SalePricePaisa, 0, definition.TaxRateBasisPoints));
                saleLines.Add(new SaleLineRequest(productIds[sku], null, quantityMilli, null, 0));
            }
            var grandTotal = SaleCalculator.Calculate(calculationLines, 0).GrandTotalPaisa;
            await _sales.CreateSaleAsync(
                new CreateSaleRequest(customerId, saleLines, 0, buildTenders(grandTotal), noteMarker), ct);
            salesCreated++;
        }

        await EnsureSaleAsync("[DEMO] Walk-in cash sale", null,
            [
                ("DEMO-MILK-1L", 2_000),
                ("DEMO-BISCUIT-FAM", 3_000),
                ("DEMO-COLA-1.5L", 2_000),
                ("DEMO-SOAP-100G", 1_000)
            ],
            total => [new TenderRequest(cashMethodId, total, total + 5_000, null)]);

        await EnsureSaleAsync("[DEMO] Card sale - Ayesha Traders", customerAyeshaTraders,
            [
                ("DEMO-RICE-1KG", 5_000),
                ("DEMO-OIL-5L", 2_000),
                ("DEMO-TEA-950G", 2_000)
            ],
            total => [new TenderRequest(cardMethodId, total, null, "DEMO-CARD-1001")]);

        await EnsureSaleAsync("[DEMO] Wallet sale - Ali Raza", customerAli,
            [
                ("DEMO-DETERGENT-1KG", 2_000),
                ("DEMO-CHIPS-70G", 3_000)
            ],
            total => [new TenderRequest(walletMethodId, total, null, "DEMO-WALLET-2001")]);

        await EnsureSaleAsync("[DEMO] Credit sale - Fatima Bibi", customerFatima,
            [
                ("DEMO-TEA-950G", 2_000),
                ("DEMO-SUGAR-1KG", 3_000),
                ("DEMO-BESAN-1KG", 1_000)
            ],
            total =>
            {
                var cashPaid = Math.Min(total, 100_000);
                return [new TenderRequest(cashMethodId, cashPaid, cashPaid, null)];
            });

        await EnsureSaleAsync("[DEMO] Walk-in cash sale - staples", null,
            [
                ("DEMO-YOGURT-1KG", 2_000),
                ("DEMO-LENTILS-1KG", 2_000),
                ("DEMO-SALT-800G", 2_000)
            ],
            total => [new TenderRequest(cashMethodId, total, total + 5_000, null)]);

        // 8. One parked bill so the Hold/Resume workflow has real data without affecting stock yet.
        const string heldMarker = "[DEMO] Held bill - collect after Asr";
        if (!await _db.HeldSales.AnyAsync(item => item.StoreId == storeId && item.Notes == heldMarker, ct))
        {
            await _sales.HoldSaleAsync(new CreateHeldSaleRequest(customerFatima,
                [
                    new SaleLineRequest(ProductId("DEMO-MILK-1L"), null, 1_000, null, 0),
                    new SaleLineRequest(ProductId("DEMO-BISCUIT-FAM"), null, 1_000, null, 0)
                ],
                0, heldMarker), ct);
            heldSalesCreated++;
        }

        // 9. One cash expense and one bank expense. Cash expense is posted after cash sales so the
        // drawer has sufficient funds; a fresh session receives a small demo float in step 7.
        var expenseCategories = await _db.ExpenseCategories
            .Where(item => item.StoreId == storeId && !item.IsDeleted && item.IsActive)
            .ToDictionaryAsync(item => item.Code, item => item.Id, StringComparer.OrdinalIgnoreCase, ct);

        async Task EnsureExpenseAsync(
            string reference,
            string categoryCode,
            Guid paymentMethodId,
            long amountPaisa,
            string description,
            string payeeName)
        {
            if (await _db.Expenses.AnyAsync(
                    item => item.StoreId == storeId && item.ReferenceNumber == reference, ct))
                return;
            await _cash.CreateExpenseAsync(new CreateExpenseRequest(
                expenseCategories[categoryCode],
                paymentMethodId,
                amountPaisa,
                description,
                payeeName,
                reference), ct);
            expensesCreated++;
        }

        await EnsureExpenseAsync("DEMO-EXP-CASH-01", "TRANS", cashMethodId, 35_000,
            "Local delivery and loading charges", "Rickshaw driver");
        await EnsureExpenseAsync("DEMO-EXP-UTIL-01", "UTIL", bankMethodId, 125_000,
            "Shop electricity bill", "LESCO");

        // 10. Completion marker written only after every fixture step has posted successfully.
        existingMarker ??= new AppSetting
        {
            StoreId = storeId,
            BranchId = null,
            SettingKey = CompletionSettingKey,
            ValueType = "String",
            Description = "Version of demo data created by the explicit --seed-demo CLI switch.",
            IsEditable = false,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = owner.Id,
            RowVersion = 1
        };
        if (_db.Entry(existingMarker).State == EntityState.Detached)
            _db.AppSettings.Add(existingMarker);
        existingMarker.SettingValue = CompletionSettingValue;
        existingMarker.UpdatedAtUtc = DateTimeOffset.UtcNow;
        existingMarker.UpdatedByUserId = owner.Id;
        AddAudit(storeId, branchId, owner.Id, "demo.seed.completed", nameof(AppSetting), existingMarker.Id.ToString(),
            $"Demo data version {CompletionSettingValue} seeded through production services.");
        await _db.SaveChangesAsync(ct);

        return new DemoDataSeedResult(false, cashiersCreated, productsCreated, customersCreated, suppliersCreated,
            purchasesCreated, salesCreated, expensesCreated, heldSalesCreated);
    }

    private async Task EnsureOpenFiscalPeriodAsync(string timeZoneId, CancellationToken cancellationToken)
    {
        var businessDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId)).DateTime);
        var periods = await _finance.GetFiscalPeriodsAsync(cancellationToken);
        var covering = periods
            .Where(item => ParseDate(item.StartDate) <= businessDate && ParseDate(item.EndDate) >= businessDate)
            .OrderByDescending(item => ParseDate(item.StartDate))
            .FirstOrDefault();
        if (covering is not null)
        {
            if (!string.Equals(covering.Status, "Open", StringComparison.OrdinalIgnoreCase))
            {
                throw AppException.Conflict("period_closed",
                    $"The fiscal period '{covering.Name}' covering {businessDate:yyyy-MM-dd} is closed. Reopen it before seeding demo data.");
            }

            return;
        }

        var start = new DateOnly(businessDate.Year, 1, 1);
        var end = new DateOnly(businessDate.Year, 12, 31);
        var overlapping = periods.Any(item => ParseDate(item.StartDate) <= end && ParseDate(item.EndDate) >= start);
        if (overlapping)
        {
            throw AppException.Conflict("fiscal_period_overlap",
                $"Cannot create a demo fiscal period for {businessDate.Year} because another fiscal period overlaps it.");
        }

        await _finance.SaveFiscalPeriodAsync(new SaveFiscalPeriodRequest(
            null,
            $"FY{businessDate.Year}",
            start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), cancellationToken);
    }

    private static DateOnly ParseDate(string value) =>
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private async Task EnsureCategoryTranslationAsync(
        Guid categoryId,
        string languageCode,
        string value,
        CancellationToken cancellationToken)
    {
        var current = await _catalog.GetCategoryTranslationsAsync(categoryId, cancellationToken);
        var existing = current.FirstOrDefault(item => item.LanguageCode == languageCode);
        if (existing is { IsActive: true } && existing.Name == value) return;
        await _catalog.SaveCategoryTranslationAsync(categoryId,
            new SaveEntityTranslationRequest(languageCode, value, true), cancellationToken);
    }

    private async Task EnsurePaymentMethodTranslationAsync(
        Guid paymentMethodId,
        string languageCode,
        string value,
        CancellationToken cancellationToken)
    {
        var current = await _catalog.GetPaymentMethodTranslationsAsync(paymentMethodId, cancellationToken);
        var existing = current.FirstOrDefault(item => item.LanguageCode == languageCode);
        if (existing is { IsActive: true } && existing.Name == value) return;
        await _catalog.SavePaymentMethodTranslationAsync(paymentMethodId,
            new SaveEntityTranslationRequest(languageCode, value, true), cancellationToken);
    }

    private void AddAudit(
        Guid storeId,
        Guid branchId,
        Guid userId,
        string action,
        string entityType,
        string? entityId,
        string details)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            StoreId = storeId,
            BranchId = branchId,
            UserId = userId,
            OccurredAtUtc = DateTimeOffset.UtcNow,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Outcome = "Success",
            Details = details
        });
    }

    private static DemoDataSeedResult EmptyResult(bool alreadySeeded) =>
        new(alreadySeeded, 0, 0, 0, 0, 0, 0, 0, 0);
}
