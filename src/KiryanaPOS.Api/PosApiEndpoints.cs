using System.Globalization;
using System.Text.Json;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Finance;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Printing;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Contracts.System;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Api;

public static class PosApiEndpoints
{
    public static IEndpointRouteBuilder MapPosApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");

        api.MapGet("/bootstrap", async (ICatalogService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                var bootstrap = await service.GetBootstrapAsync(ct);
                if (http.Items["IsOwner"] is true) return Results.Ok(bootstrap);
                var canViewCustomerBalance = await SecurityApi.HasCurrentUserPermissionAsync(http, db, "customers.balance.view", ct);
                var canViewSuppliers = await SecurityApi.HasCurrentUserPermissionAsync(http, db, "suppliers.view", ct);
                var canViewSupplierBalance = await SecurityApi.HasCurrentUserPermissionAsync(http, db, "suppliers.balance.view", ct);
                var canViewAllCash = await SecurityApi.HasCurrentUserPermissionAsync(http, db, "cash.view.all", ct);
                var currentUser = (User)http.Items[typeof(User)]!;
                var hasOwnOpenCashSession = await db.CashSessions.AnyAsync(session => session.BranchId == bootstrap.Store.BranchId
                    && session.Status == CashSessionStatus.Open
                    && session.OpenedByUserId == currentUser.Id, ct);
                var canViewCash = canViewAllCash || hasOwnOpenCashSession;
                var safeCustomers = bootstrap.Customers.Select(customer => canViewCustomerBalance
                    ? customer
                    : customer with { CreditLimitPaisa = 0, BalancePaisa = 0 }).ToArray();
                var safeSuppliers = canViewSuppliers
                    ? bootstrap.Suppliers.Select(supplier => canViewSupplierBalance
                        ? supplier
                        : supplier with { CreditLimitPaisa = 0, BalancePaisa = 0 }).ToArray()
                    : [];
                var store = bootstrap.Store;
                var safeOpenCashSession = store.OpenCashSession;
                if (!canViewCash && safeOpenCashSession is not null)
                    safeOpenCashSession = safeOpenCashSession with { OpeningFloatPaisa = 0, ExpectedCashPaisa = 0 };
                return Results.Ok(bootstrap with
                {
                    Store = store with { OpenCashSession = safeOpenCashSession },
                    Customers = safeCustomers,
                    Suppliers = safeSuppliers
                });
            })
            .WithTags("Setup")
            .WithName("GetBootstrap")
            .RequirePermission("catalog.view");

        MapProducts(api);
        MapInventory(api);
        MapStoreSettings(api);
        MapParties(api);
        MapSales(api);
        MapPurchases(api);
        MapCash(api);
        MapReports(api);
        MapFinance(api);
        MapPrinting(api);
        MapBackups(api);
        MapSystemManagement(api);

        return endpoints;
    }

    private static void MapProducts(IEndpointRouteBuilder api)
    {
        api.MapGet("/categories", async (KiryanaDbContext db, HttpContext http, CancellationToken ct) =>
            {
                var user = (User)http.Items[typeof(User)]!;
                var rows = await db.Categories.Where(item => item.StoreId == user.StoreId && !item.IsDeleted)
                    .OrderBy(item => item.SortOrder).ThenBy(item => item.Name)
                    .Select(item => new CatalogLabelDto(item.Id, item.Code, item.Name, item.Description, item.IsActive))
                    .ToListAsync(ct);
                return Results.Ok(rows);
            }).WithTags("Catalog").RequirePermission("catalog.view");

        api.MapPost("/categories", async (SaveCatalogLabelRequest request, KiryanaDbContext db, HttpContext http, CancellationToken ct) =>
            await SaveCatalogLabelAsync(request, db, http, ct, category: true))
            .WithTags("Catalog").RequirePermission("catalog.manage");

        api.MapGet("/categories/{id:guid}/translations", async (Guid id, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetCategoryTranslationsAsync(id, ct)))
            .WithTags("Catalog")
            .WithName("GetCategoryTranslations")
            .RequirePermission("catalog.view");

        api.MapPost("/categories/{id:guid}/translations", async (Guid id, SaveEntityTranslationRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SaveCategoryTranslationAsync(id, request, ct)))
            .WithTags("Catalog")
            .WithName("SaveCategoryTranslation")
            .RequirePermission("catalog.manage");

        api.MapGet("/payment-methods/{id:guid}/translations", async (Guid id, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetPaymentMethodTranslationsAsync(id, ct)))
            .WithTags("Catalog")
            .WithName("GetPaymentMethodTranslations")
            .RequirePermission("catalog.view");

        api.MapPost("/payment-methods/{id:guid}/translations", async (Guid id, SaveEntityTranslationRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SavePaymentMethodTranslationAsync(id, request, ct)))
            .WithTags("Catalog")
            .WithName("SavePaymentMethodTranslation")
            .RequirePermission("catalog.manage");

        api.MapGet("/brands", async (KiryanaDbContext db, HttpContext http, CancellationToken ct) =>
            {
                var user = (User)http.Items[typeof(User)]!;
                var rows = await db.Brands.Where(item => item.StoreId == user.StoreId && !item.IsDeleted)
                    .OrderBy(item => item.Name)
                    .Select(item => new CatalogLabelDto(item.Id, item.Code, item.Name, item.Description, item.IsActive))
                    .ToListAsync(ct);
                return Results.Ok(rows);
            }).WithTags("Catalog").RequirePermission("catalog.view");

        api.MapPost("/brands", async (SaveCatalogLabelRequest request, KiryanaDbContext db, HttpContext http, CancellationToken ct) =>
            await SaveCatalogLabelAsync(request, db, http, ct, category: false))
            .WithTags("Catalog").RequirePermission("catalog.manage");

        api.MapGet("/products", async (ICatalogService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                var products = await service.GetProductsAsync(ct);
                if (http.Items["IsOwner"] is true) return Results.Ok(products);
                var canViewStock = await SecurityApi.HasCurrentUserPermissionAsync(http, db, "inventory.view", ct);
                var canViewCost = await SecurityApi.HasCurrentUserPermissionAsync(http, db, "inventory.cost.view", ct);
                return Results.Ok(products.Select(product => product with
                {
                    AverageCostPaisa = canViewCost ? product.AverageCostPaisa : 0,
                    StockQuantityMilli = canViewStock ? product.StockQuantityMilli : 0,
                    StockValuePaisa = canViewCost ? product.StockValuePaisa : 0,
                    IsLowStock = canViewStock && product.IsLowStock
                }).ToArray());
            })
            .WithTags("Catalog")
            .WithName("GetProducts")
            .RequirePermission("catalog.view");

        api.MapPost("/products", async (SaveProductRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SaveProductAsync(request, ct)))
            .WithTags("Catalog")
            .WithName("SaveProduct")
            .RequirePermission("catalog.manage");

        api.MapGet("/products/{productId:guid}/units", async (Guid productId, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetProductUnitsAsync(productId, ct)))
            .WithTags("Catalog")
            .WithName("GetProductUnits")
            .RequirePermission("catalog.view");

        api.MapGet("/products/barcode/{barcode}", async (string barcode, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.FindProductByBarcodeAsync(barcode, ct)))
            .WithTags("Catalog")
            .WithName("FindProductByBarcode")
            .RequirePermission("catalog.view");

        api.MapPost("/products/{productId:guid}/units", async (Guid productId, SaveProductUnitRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SaveProductUnitAsync(productId, request, ct)))
            .WithTags("Catalog")
            .WithName("SaveProductUnit")
            .RequirePermission("catalog.manage");

        api.MapGet("/products/{productId:guid}/units/{productUnitId:guid}/barcodes", async (Guid productId, Guid productUnitId, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetProductBarcodesAsync(productId, productUnitId, ct)))
            .WithTags("Catalog")
            .WithName("GetProductBarcodes")
            .RequirePermission("catalog.view");

        api.MapPost("/products/{productId:guid}/barcodes", async (Guid productId, SaveProductBarcodeRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SaveProductBarcodeAsync(productId, request, ct)))
            .WithTags("Catalog")
            .WithName("SaveProductBarcode")
            .RequirePermission("catalog.manage");

        api.MapGet("/products/{productId:guid}/prices", async (Guid productId, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetProductPricesAsync(productId, ct)))
            .WithTags("Catalog")
            .WithName("GetProductPrices")
            .RequirePermission("catalog.view");

        api.MapPost("/products/{productId:guid}/prices", async (Guid productId, SaveProductPriceRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SaveProductPriceAsync(productId, request, ct)))
            .WithTags("Catalog")
            .WithName("SaveProductPrice")
            .RequirePermission("catalog.manage");

        api.MapGet("/products/{productId:guid}/images", async (Guid productId, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetProductImagesAsync(productId, ct)))
            .WithTags("Catalog")
            .WithName("GetProductImages")
            .RequirePermission("catalog.view");

        api.MapGet("/products/{productId:guid}/images/{imageId:guid}/content", async (Guid productId, Guid imageId, ICatalogService service, CancellationToken ct) =>
            {
                var content = await service.GetProductImageContentAsync(productId, imageId, ct);
                return Results.File(content.Content, content.ContentType);
            })
            .WithTags("Catalog")
            .WithName("GetProductImageContent")
            .RequirePermission("catalog.view");

        api.MapPost("/products/{productId:guid}/images", async (Guid productId, SaveProductImageRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Created("/api/products/" + productId + "/images", await service.SaveProductImageAsync(productId, request, ct)))
            .WithTags("Catalog")
            .WithName("SaveProductImage")
            .RequirePermission("catalog.manage");

        api.MapPost("/products/{productId:guid}/images/{imageId:guid}/primary", async (Guid productId, Guid imageId, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SetPrimaryProductImageAsync(productId, imageId, ct)))
            .WithTags("Catalog")
            .WithName("SetPrimaryProductImage")
            .RequirePermission("catalog.manage");

        api.MapDelete("/products/{productId:guid}/images/{imageId:guid}", async (Guid productId, Guid imageId, ICatalogService service, CancellationToken ct) =>
            {
                await service.DeleteProductImageAsync(productId, imageId, ct);
                return Results.NoContent();
            })
            .WithTags("Catalog")
            .WithName("DeleteProductImage")
            .RequirePermission("catalog.manage");
    }

    private static async Task<IResult> SaveCatalogLabelAsync(SaveCatalogLabelRequest request, KiryanaDbContext db, HttpContext http, CancellationToken ct, bool category)
    {
        var user = (User)http.Items[typeof(User)]!;
        var code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (request.Name ?? string.Empty).Trim();
        if (code.Length is < 1 or > 32 || name.Length is < 1 or > 128 || request.Description?.Length > 512)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Code and name are required and must fit their limits."] });

        if (category)
        {
            var duplicate = await db.Categories.AnyAsync(item => item.StoreId == user.StoreId && !item.IsDeleted && item.Code == code && item.Id != request.Id, ct);
            if (duplicate) return Results.Conflict(new { code = "catalog_code_duplicate", message = "That category code is already in use." });
            var entity = request.Id is { } id
                ? await db.Categories.FirstOrDefaultAsync(item => item.Id == id && item.StoreId == user.StoreId && !item.IsDeleted, ct)
                : null;
            if (request.Id is not null && entity is null) return Results.NotFound();
            var isNewCategory = entity is null;
            var categoryBefore = entity is null ? null : JsonSerializer.Serialize(new { entity.Code, entity.Name, entity.Description, entity.IsActive });
            entity ??= new Category { StoreId = user.StoreId, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedByUserId = user.Id, RowVersion = 1 };
            entity.Code = code; entity.Name = name; entity.Description = request.Description?.Trim(); entity.IsActive = request.IsActive; entity.UpdatedAtUtc = DateTimeOffset.UtcNow; entity.UpdatedByUserId = user.Id;
            if (isNewCategory) db.Categories.Add(entity);
            var categoryAfter = JsonSerializer.Serialize(new { entity.Code, entity.Name, entity.Description, entity.IsActive });
            AddAdminAudit(db, user, http, isNewCategory ? "catalog.category_created" : "catalog.category_updated", entity.Id, code, categoryBefore, categoryAfter);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new CatalogLabelDto(entity.Id, entity.Code, entity.Name, entity.Description, entity.IsActive));
        }

        var brandDuplicate = await db.Brands.AnyAsync(item => item.StoreId == user.StoreId && !item.IsDeleted && item.Code == code && item.Id != request.Id, ct);
        if (brandDuplicate) return Results.Conflict(new { code = "catalog_code_duplicate", message = "That brand code is already in use." });
        var brand = request.Id is { } brandId
            ? await db.Brands.FirstOrDefaultAsync(item => item.Id == brandId && item.StoreId == user.StoreId && !item.IsDeleted, ct)
            : null;
        if (request.Id is not null && brand is null) return Results.NotFound();
        var isNewBrand = brand is null;
        var brandBefore = brand is null ? null : JsonSerializer.Serialize(new { brand.Code, brand.Name, brand.Description, brand.IsActive });
        brand ??= new Brand { StoreId = user.StoreId, CreatedAtUtc = DateTimeOffset.UtcNow, CreatedByUserId = user.Id, RowVersion = 1 };
        brand.Code = code; brand.Name = name; brand.Description = request.Description?.Trim(); brand.IsActive = request.IsActive; brand.UpdatedAtUtc = DateTimeOffset.UtcNow; brand.UpdatedByUserId = user.Id;
        if (isNewBrand) db.Brands.Add(brand);
        var brandAfter = JsonSerializer.Serialize(new { brand.Code, brand.Name, brand.Description, brand.IsActive });
        AddAdminAudit(db, user, http, isNewBrand ? "catalog.brand_created" : "catalog.brand_updated", brand.Id, code, brandBefore, brandAfter);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new CatalogLabelDto(brand.Id, brand.Code, brand.Name, brand.Description, brand.IsActive));
    }

    private static void MapStoreSettings(IEndpointRouteBuilder api)
    {
        api.MapGet("/settings/store", async (KiryanaDbContext db, HttpContext http, CancellationToken ct) =>
            {
                var user = (User)http.Items[typeof(User)]!;
                var store = await db.Stores.FirstAsync(item => item.Id == user.StoreId, ct);
                var settings = await db.AppSettings.Where(item => item.StoreId == user.StoreId && item.BranchId == null)
                    .ToDictionaryAsync(item => item.SettingKey, item => item.SettingValue ?? string.Empty, ct);
                return Results.Ok(new StoreSettingsDto(store.Name, store.AddressLine1, store.AddressLine2, store.City, store.Province, store.Phone, store.Email, store.DefaultLanguageCode, settings.GetValueOrDefault("receipt.header", string.Empty), settings.GetValueOrDefault("receipt.footer", string.Empty)));
            }).WithTags("Settings").RequirePermission("settings.manage");

        api.MapPut("/settings/store", async (SaveStoreSettingsRequest request, KiryanaDbContext db, HttpContext http, CancellationToken ct) =>
            {
                var user = (User)http.Items[typeof(User)]!;
                var name = (request.StoreName ?? string.Empty).Trim();
                if (name.Length is < 1 or > 200 || request.DefaultLanguageCode is not ("en" or "ur" or "sd")
                    || request.Phone?.Length > 32 || request.Email?.Length > 256
                    || request.AddressLine1?.Length > 256 || request.AddressLine2?.Length > 256
                    || request.City?.Length > 100 || request.Province?.Length > 100
                    || request.ReceiptHeader?.Length > 4000 || request.ReceiptFooter?.Length > 4000)
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["storeName"] = ["Store name is required and language must be en, ur or sd."] });
                var store = await db.Stores.FirstAsync(item => item.Id == user.StoreId, ct);
                var storeBefore = JsonSerializer.Serialize(new { store.Name, store.AddressLine1, store.AddressLine2, store.City, store.Province, store.Phone, store.Email, store.DefaultLanguageCode });
                store.Name = name; store.AddressLine1 = request.AddressLine1?.Trim(); store.AddressLine2 = request.AddressLine2?.Trim(); store.City = request.City?.Trim(); store.Province = request.Province?.Trim(); store.Phone = request.Phone?.Trim(); store.Email = request.Email?.Trim(); store.DefaultLanguageCode = request.DefaultLanguageCode;
                store.UpdatedAtUtc = DateTimeOffset.UtcNow; store.UpdatedByUserId = user.Id;
                foreach (var (key, value) in new[] { ("receipt.header", request.ReceiptHeader?.Trim() ?? string.Empty), ("receipt.footer", request.ReceiptFooter?.Trim() ?? string.Empty) })
                {
                    var setting = await db.AppSettings.FirstOrDefaultAsync(item => item.StoreId == user.StoreId && item.BranchId == null && item.SettingKey == key, ct);
                    if (setting is null) db.AppSettings.Add(new AppSetting { StoreId = user.StoreId, SettingKey = key, SettingValue = value, ValueType = "String", CreatedAtUtc = DateTimeOffset.UtcNow, CreatedByUserId = user.Id, RowVersion = 1 });
                    else { setting.SettingValue = value; setting.UpdatedAtUtc = DateTimeOffset.UtcNow; setting.UpdatedByUserId = user.Id; }
                }
                var storeAfter = JsonSerializer.Serialize(new { store.Name, store.AddressLine1, store.AddressLine2, store.City, store.Province, store.Phone, store.Email, store.DefaultLanguageCode });
                AddAdminAudit(db, user, http, "settings.store_updated", store.Id, "Store profile and receipt settings updated.", storeBefore, storeAfter);
                await db.SaveChangesAsync(ct);
                return Results.NoContent();
            }).WithTags("Settings").RequirePermission("settings.manage");
    }

    private static void AddAdminAudit(
        KiryanaDbContext db,
        User user,
        HttpContext http,
        string action,
        Guid entityId,
        string details,
        string? beforeJson = null,
        string? afterJson = null)
    {
        var correlationId = db.CurrentCorrelationId
            ?? (Guid.TryParse(http.TraceIdentifier, out var parsedCorrelation) ? parsedCorrelation : null);
        db.AuditLogs.Add(new AuditLog
        {
            StoreId = user.StoreId,
            BranchId = user.HomeBranchId,
            UserId = user.Id,
            DeviceRegistrationId = db.CurrentDeviceRegistrationId,
            OccurredAtUtc = DateTimeOffset.UtcNow,
            Action = action,
            EntityType = "StoreAdministration",
            EntityId = entityId.ToString("D"),
            CorrelationId = correlationId,
            HttpMethod = http.Request.Method,
            Path = http.Request.Path,
            IpAddress = http.Connection.RemoteIpAddress?.ToString(),
            Outcome = "Success",
            Details = details,
            BeforeJson = beforeJson,
            AfterJson = afterJson
        });
    }

    private static void MapParties(IEndpointRouteBuilder api)
    {
        api.MapGet("/customers", async (IPartyService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "customers.balance.view", ct);
                return Results.Ok(await service.GetCustomersAsync(ct));
            })
            .WithTags("Parties")
            .WithName("GetCustomers")
            .RequirePermission("parties.view");

        api.MapPost("/customers", async (SavePartyRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.SaveCustomerAsync(request, ct)))
            .WithTags("Parties")
            .WithName("SaveCustomer")
            .RequirePermission("parties.manage");

        api.MapPost("/customers/{id:guid}/payments", async (Guid id, PartyPaymentRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.ReceiveCustomerPaymentAsync(request with { PartyId = id }, ct)))
            .WithTags("Parties")
            .WithName("ReceiveCustomerPayment")
            .RequirePermission("customers.payments.collect");

        api.MapGet("/payments", async (IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.GetPaymentsAsync(ct)))
            .WithTags("Parties")
            .WithName("GetPartyPayments")
            .RequirePermission("parties.view");

        api.MapGet("/suppliers", async (IPartyService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "suppliers.balance.view", ct);
                return Results.Ok(await service.GetSuppliersAsync(ct));
            })
            .WithTags("Parties")
            .WithName("GetSuppliers")
            .RequirePermission("suppliers.view");

        api.MapPost("/suppliers", async (SavePartyRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.SaveSupplierAsync(request, ct)))
            .WithTags("Parties")
            .WithName("SaveSupplier")
            .RequirePermission("suppliers.manage");

        api.MapPost("/suppliers/{id:guid}/payments", async (Guid id, PartyPaymentRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.PaySupplierAsync(request with { PartyId = id }, ct)))
            .WithTags("Parties")
            .WithName("PaySupplier")
            .RequirePermission("suppliers.payments.make");

        api.MapPost("/payments/{id:guid}/reverse", async (Guid id, ReversePaymentRequest request, IPartyService service, CancellationToken ct) =>
                Results.Created("", await service.ReversePaymentAsync(id, request, ct)))
            .WithTags("Parties")
            .WithName("ReversePartyPayment")
            .RequirePermission("payments.reverse");
    }

    private static void MapInventory(IEndpointRouteBuilder api)
    {
        api.MapGet("/inventory/movements", async (Guid? productId, IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.GetMovementsAsync(productId, ct)))
            .WithTags("Inventory")
            .WithName("GetStockMovements")
            .RequirePermission("inventory.view");

        api.MapGet("/inventory/batches", async (Guid? productId, bool? includeEmpty, IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.GetBatchesAsync(productId, includeEmpty ?? true, ct)))
            .WithTags("Inventory")
            .WithName("GetProductBatches")
            .RequirePermission("inventory.view");

        api.MapGet("/inventory/batches/report", async (int? withinDays, IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.GetBatchReportAsync(withinDays ?? 30, ct)))
            .WithTags("Inventory")
            .WithName("GetBatchExpiryReport")
            .RequirePermission("inventory.view");

        api.MapPost("/inventory/adjustments", async (CreateStockAdjustmentRequest request, IInventoryService service, CancellationToken ct) =>
                Results.Created("/api/inventory/movements", await service.CreateAdjustmentAsync(request, ct)))
            .WithTags("Inventory")
            .WithName("CreateStockAdjustment")
            .RequirePermission("inventory.adjust");

        api.MapPost("/inventory/counts/reconcile", async (CreateStockCountRequest request, IInventoryService service, CancellationToken ct) =>
                Results.Created("", await service.ReconcileCountAsync(request, ct)))
            .WithTags("Inventory")
            .WithName("ReconcileStockCount")
            .RequirePermission("inventory.adjust");

        api.MapGet("/inventory/transfer-branches", async (IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.GetTransferBranchesAsync(ct)))
            .WithTags("Inventory")
            .WithName("GetTransferBranches")
            .RequirePermission("inventory.transfer");

        api.MapGet("/inventory/transfers", async (IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.GetTransfersAsync(ct)))
            .WithTags("Inventory")
            .WithName("GetStockTransfers")
            .RequirePermission("inventory.transfer");

        api.MapPost("/inventory/transfers", async (CreateStockTransferRequest request, IInventoryService service, CancellationToken ct) =>
                Results.Created("", await service.CreateTransferAsync(request, ct)))
            .WithTags("Inventory")
            .WithName("CreateStockTransfer")
            .RequirePermission("inventory.transfer");

        api.MapPost("/inventory/transfers/{id:guid}/dispatch", async (Guid id, IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.DispatchTransferAsync(id, ct)))
            .WithTags("Inventory")
            .WithName("DispatchStockTransfer")
            .RequirePermission("inventory.transfer");

        api.MapPost("/inventory/transfers/{id:guid}/cancel", async (Guid id, IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.CancelTransferAsync(id, ct)))
            .WithTags("Inventory")
            .WithName("CancelStockTransfer")
            .RequirePermission("inventory.transfer");

        api.MapPost("/inventory/transfers/{id:guid}/receive", async (Guid id, IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.ReceiveTransferAsync(id, ct)))
            .WithTags("Inventory")
            .WithName("ReceiveStockTransfer")
            .RequirePermission("inventory.transfer");

        api.MapPost("/inventory/transfers/{id:guid}/receive-partial", async (Guid id, ReceiveStockTransferRequest request, IInventoryService service, CancellationToken ct) =>
                Results.Ok(await service.ReceiveTransferPartialAsync(id, request, ct)))
            .WithTags("Inventory")
            .WithName("ReceiveStockTransferPartial")
            .RequirePermission("inventory.transfer");
    }

    private static void MapSales(IEndpointRouteBuilder api)
    {
        api.MapGet("/sales", async (ISalesService service, CancellationToken ct) =>
                Results.Ok(await service.GetSalesAsync(ct)))
            .WithTags("Sales")
            .WithName("GetSales")
            .RequirePermission("sales.view.own");

        api.MapGet("/sales/{id:guid}", async (Guid id, ISalesService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                var sale = await service.GetSaleAsync(id, ct);
                if (await SecurityApi.HasCurrentUserPermissionAsync(http, db, "inventory.cost.view", ct)) return Results.Ok(sale);
                return Results.Ok(sale with
                {
                    CostOfGoodsSoldPaisa = 0,
                    Items = sale.Items.Select(item => item with { UnitCostMicroPaisa = 0, CostOfGoodsSoldPaisa = 0 }).ToArray()
                });
            })
            .WithTags("Sales")
            .WithName("GetSale")
            .RequirePermission("sales.view.own");

        api.MapPost("/sales", async (CreateSaleRequest request, ISalesService service, CancellationToken ct) =>
            {
                var sale = await service.CreateSaleAsync(request, ct);
                return Results.Created($"/api/sales/{sale.Id}", sale);
            })
            .WithTags("Sales")
            .WithName("CreateSale")
            .RequirePermission("sales.create");

        api.MapGet("/sales/holds", async (ISalesService service, CancellationToken ct) =>
                Results.Ok(await service.GetHeldSalesAsync(ct)))
            .WithTags("Sales")
            .WithName("GetHeldSales")
            .RequirePermission("sales.view.own");

        api.MapPost("/sales/holds", async (CreateHeldSaleRequest request, ISalesService service, CancellationToken ct) =>
                Results.Created("", await service.HoldSaleAsync(request, ct)))
            .WithTags("Sales")
            .WithName("HoldSale")
            .RequirePermission("sales.hold");

        api.MapPost("/sales/holds/{id:guid}/resume", async (Guid id, ISalesService service, CancellationToken ct) =>
                Results.Ok(await service.ResumeHeldSaleAsync(id, ct)))
            .WithTags("Sales")
            .WithName("ResumeHeldSale")
            .RequirePermission("sales.hold");

        api.MapDelete("/sales/holds/{id:guid}", async (Guid id, ISalesService service, CancellationToken ct) =>
            {
                await service.VoidHeldSaleAsync(id, ct);
                return Results.NoContent();
            })
            .WithTags("Sales")
            .WithName("VoidHeldSale")
            .RequirePermission("sales.hold");

        api.MapPost("/sales/{id:guid}/returns", async (Guid id, CreateSaleReturnRequest request, ISalesService service, CancellationToken ct) =>
            {
                var result = await service.CreateSaleReturnAsync(request with { SaleId = id }, ct);
                return Results.Created($"/api/sales/{id}", result);
            })
            .WithTags("Sales")
            .WithName("CreateSaleReturn")
            .RequirePermission("sales.return");

        api.MapPost("/sales/{id:guid}/reverse", async (Guid id, ReverseSaleRequest request, ISalesService service, CancellationToken ct) =>
                Results.Created($"/api/sales/{id}", await service.ReverseSaleAsync(id, request, ct)))
            .WithTags("Sales")
            .WithName("ReverseSale")
            .RequirePermission("sales.cancel");
    }

    private static void MapPurchases(IEndpointRouteBuilder api)
    {
        api.MapGet("/purchases", async (IPurchasingService service, CancellationToken ct) =>
                Results.Ok(await service.GetPurchasesAsync(ct)))
            .WithTags("Purchases")
            .WithName("GetPurchases")
            .RequirePermission("purchases.view");

        api.MapGet("/purchases/{id:guid}", async (Guid id, IPurchasingService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "purchases.cost.view", ct);
                return Results.Ok(await service.GetPurchaseAsync(id, ct));
            })
            .WithTags("Purchases")
            .WithName("GetPurchase")
            .RequirePermission("purchases.view");

        api.MapPost("/purchases", async (CreatePurchaseRequest request, IPurchasingService service, CancellationToken ct) =>
            {
                var purchase = await service.CreatePurchaseAsync(request, ct);
                return Results.Created($"/api/purchases/{purchase.Id}", purchase);
            })
            .WithTags("Purchases")
            .WithName("CreatePurchase")
            .RequirePermission("purchases.create");

        api.MapPost("/purchases/{id:guid}/returns", async (Guid id, CreatePurchaseReturnRequest request, IPurchasingService service, CancellationToken ct) =>
                Results.Created($"/api/purchases/{id}", await service.CreatePurchaseReturnAsync(request with { PurchaseId = id }, ct)))
            .WithTags("Purchases")
            .WithName("CreatePurchaseReturn")
            .RequirePermission("purchases.return");

        api.MapGet("/purchase-returns", async (IPurchasingService service, CancellationToken ct) =>
                Results.Ok(await service.GetPurchaseReturnsAsync(ct)))
            .WithTags("Purchases")
            .WithName("GetPurchaseReturns")
            .RequirePermission("purchases.return");

        api.MapPost("/purchase-returns/{id:guid}/reverse", async (Guid id, ReversePurchaseReturnRequest request, IPurchasingService service, CancellationToken ct) =>
                Results.Created("", await service.ReversePurchaseReturnAsync(id, request, ct)))
            .WithTags("Purchases")
            .WithName("ReversePurchaseReturn")
            .RequirePermission("purchases.return.reverse");
    }

    private static void MapCash(IEndpointRouteBuilder api)
    {
        api.MapGet("/cash/status", async (ICashService service, CancellationToken ct) =>
                Results.Ok(await service.GetCashStatusAsync(ct)))
            .WithTags("Cash")
            .WithName("GetCashStatus")
            .RequirePermission("cash.view.own");

        api.MapPost("/cash/open", async (OpenCashSessionRequest request, ICashService service, CancellationToken ct) =>
                Results.Ok(await service.OpenSessionAsync(request, ct)))
            .WithTags("Cash")
            .WithName("OpenCashSession")
            .RequirePermission("cash.session.open");

        api.MapPost("/cash/close", async (CloseCashSessionRequest request, ICashService service, CancellationToken ct) =>
                Results.Ok(await service.CloseSessionAsync(request, ct)))
            .WithTags("Cash")
            .WithName("CloseCashSession")
            .RequirePermission("cash.session.close");

        api.MapPost("/expenses", async (CreateExpenseRequest request, ICashService service, CancellationToken ct) =>
            {
                var expense = await service.CreateExpenseAsync(request, ct);
                return Results.Created($"/api/expenses/{expense.Id}", expense);
            })
            .WithTags("Cash")
            .WithName("CreateExpense")
            .RequirePermission("expenses.create");

        api.MapPost("/expenses/{id:guid}/reverse", async (Guid id, ReverseExpenseRequest request, ICashService service, CancellationToken ct) =>
                Results.Created("", await service.ReverseExpenseAsync(id, request, ct)))
            .WithTags("Cash")
            .WithName("ReverseExpense")
            .RequirePermission("expenses.reverse");
    }

    private static void MapSystemManagement(IEndpointRouteBuilder api)
    {
        api.MapGet("/devices", async (ISystemManagementService service, CancellationToken ct) =>
                Results.Ok(await service.GetDevicesAsync(ct)))
            .WithTags("System")
            .WithName("GetDevices")
            .RequirePermission("settings.manage");

        api.MapPost("/devices", async (RegisterDeviceRequest request, ISystemManagementService service, CancellationToken ct) =>
                Results.Created("/api/devices", await service.RegisterDeviceAsync(request, ct)))
            .WithTags("System")
            .WithName("RegisterDevice")
            .RequirePermission("settings.manage");

        api.MapPost("/devices/{id:guid}/revoke", async (Guid id, ISystemManagementService service, CancellationToken ct) =>
                Results.Ok(await service.RevokeDeviceAsync(id, ct)))
            .WithTags("System")
            .WithName("RevokeDevice")
            .RequirePermission("settings.manage");

        api.MapGet("/notifications", async (int? limit, bool? unreadOnly, ISystemManagementService service, CancellationToken ct) =>
                Results.Ok(await service.GetNotificationsAsync(limit ?? 100, unreadOnly ?? false, ct)))
            .WithTags("System")
            .WithName("GetNotifications")
            .RequirePermission("auth.session");

        api.MapPost("/notifications", async (CreateNotificationRequest request, ISystemManagementService service, CancellationToken ct) =>
                Results.Created("/api/notifications", await service.CreateNotificationAsync(request, ct)))
            .WithTags("System")
            .WithName("CreateNotification")
            .RequirePermission("settings.manage");

        api.MapPost("/notifications/{id:guid}/read", async (Guid id, ISystemManagementService service, CancellationToken ct) =>
                Results.Ok(await service.MarkNotificationReadAsync(id, ct)))
            .WithTags("System")
            .WithName("MarkNotificationRead")
            .RequirePermission("auth.session");

        api.MapGet("/localization/overrides", async (ISystemManagementService service, CancellationToken ct) =>
                Results.Ok(await service.GetActiveLocalizedResourcesAsync(ct)))
            .WithTags("System")
            .WithName("GetActiveLocalizedResources")
            .RequirePermission("auth.session");

        api.MapGet("/localization/resources", async (ISystemManagementService service, CancellationToken ct) =>
                Results.Ok(await service.GetLocalizedResourcesAsync(ct)))
            .WithTags("System")
            .WithName("GetLocalizedResources")
            .RequirePermission("settings.manage");

        api.MapPost("/localization/resources", async (SaveLocalizedResourceRequest request, ISystemManagementService service, CancellationToken ct) =>
                Results.Ok(await service.SaveLocalizedResourceAsync(request, ct)))
            .WithTags("System")
            .WithName("SaveLocalizedResource")
            .RequirePermission("settings.manage");
    }

    private static void MapReports(IEndpointRouteBuilder api)
    {
        api.MapGet("/reports/dashboard", async (IReportService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.profit", ct);
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.parties", ct);
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "inventory.cost.view", ct);
                return Results.Ok(await service.GetDashboardAsync(ct));
            })
            .WithTags("Reports")
            .WithName("GetDashboard")
            .RequirePermission("reports.dashboard");

        api.MapGet("/reports/overview", async (string? from, string? to, IReportService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.profit", ct);
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.parties", ct);
                if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fromDate)
                    || !DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var toDate))
                {
                    throw AppException.Validation("date_invalid", "Use dates in yyyy-MM-dd format.");
                }

                return Results.Ok(await service.GetReportAsync(fromDate, toDate, ct));
            })
            .WithTags("Reports")
            .WithName("GetReportOverview")
            .RequirePermission("reports.profit");

        api.MapGet("/reports/stock", async (IReportService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.profit", ct);
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "inventory.cost.view", ct);
                return Results.Ok(await service.GetStockReportAsync(ct));
            })
            .WithTags("Reports")
            .WithName("GetStockReport")
            .RequirePermission("reports.profit");

        api.MapGet("/reports/slow-moving", async (int? days, IReportService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.profit", ct);
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "inventory.cost.view", ct);
                return Results.Ok(await service.GetSlowMovingStockReportAsync(days ?? 90, ct));
            })
            .WithTags("Reports")
            .WithName("GetSlowMovingStockReport")
            .RequirePermission("reports.profit");

        api.MapGet("/reports/expiry", async (int? withinDays, IInventoryService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.profit", ct);
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "inventory.view", ct);
                return Results.Ok(await service.GetBatchReportAsync(withinDays ?? 30, ct));
            })
            .WithTags("Reports")
            .WithName("GetExpiryReport")
            .RequirePermission("reports.profit");

        api.MapGet("/reports/customers/{customerId:guid}/statement", async (Guid customerId, string? from, string? to,
                IReportService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.parties", ct);
                var (fromDate, toDate) = ParseReportRange(from, to);
                return Results.Ok(await service.GetCustomerStatementAsync(customerId, fromDate, toDate, ct));
            })
            .WithTags("Reports")
            .WithName("GetCustomerStatement")
            .RequirePermission("reports.parties");

        api.MapGet("/reports/suppliers/{supplierId:guid}/statement", async (Guid supplierId, string? from, string? to,
                IReportService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.parties", ct);
                var (fromDate, toDate) = ParseReportRange(from, to);
                return Results.Ok(await service.GetSupplierStatementAsync(supplierId, fromDate, toDate, ct));
            })
            .WithTags("Reports")
            .WithName("GetSupplierStatement")
            .RequirePermission("reports.parties");

        api.MapGet("/reports/end-of-day", async (string? date, IReportService service, HttpContext http, KiryanaDbContext db, CancellationToken ct) =>
            {
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "reports.parties", ct);
                await SecurityApi.RequireCurrentUserPermissionAsync(http, db, "inventory.cost.view", ct);
                if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var businessDate))
                {
                    throw AppException.Validation("date_invalid", "Use a business date in yyyy-MM-dd format.");
                }

                return Results.Ok(await service.GetEndOfDayReportAsync(businessDate, ct));
            })
            .WithTags("Reports")
            .WithName("GetEndOfDayReport")
            .RequirePermission("reports.profit");
    }

    private static (DateOnly From, DateOnly To) ParseReportRange(string? from, string? to)
    {
        if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fromDate)
            || !DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var toDate))
        {
            throw AppException.Validation("date_invalid", "Use dates in yyyy-MM-dd format.");
        }

        return (fromDate, toDate);
    }

    private static void MapFinance(IEndpointRouteBuilder api)
    {
        api.MapGet("/finance/accounts", async (IFinanceAdminService service, CancellationToken ct) =>
                Results.Ok(await service.GetAccountsAsync(ct)))
            .WithTags("Finance")
            .WithName("GetAccounts")
            .RequirePermission("finance.manage");

        api.MapPost("/finance/accounts", async (SaveAccountRequest request, IFinanceAdminService service, CancellationToken ct) =>
                Results.Ok(await service.SaveAccountAsync(request, ct)))
            .WithTags("Finance")
            .WithName("SaveAccount")
            .RequirePermission("finance.manage");

        api.MapGet("/finance/fiscal-periods", async (IFinanceAdminService service, CancellationToken ct) =>
                Results.Ok(await service.GetFiscalPeriodsAsync(ct)))
            .WithTags("Finance")
            .WithName("GetFiscalPeriods")
            .RequirePermission("finance.manage");

        api.MapPost("/finance/fiscal-periods", async (SaveFiscalPeriodRequest request, IFinanceAdminService service, CancellationToken ct) =>
                Results.Ok(await service.SaveFiscalPeriodAsync(request, ct)))
            .WithTags("Finance")
            .WithName("SaveFiscalPeriod")
            .RequirePermission("finance.manage");

        api.MapPost("/finance/fiscal-periods/{id:guid}/close", async (Guid id, IFinanceAdminService service, CancellationToken ct) =>
                Results.Ok(await service.CloseFiscalPeriodAsync(id, ct)))
            .WithTags("Finance")
            .WithName("CloseFiscalPeriod")
            .RequirePermission("finance.manage");

        api.MapPost("/finance/fiscal-periods/{id:guid}/reopen", async (Guid id, IFinanceAdminService service, CancellationToken ct) =>
                Results.Ok(await service.ReopenFiscalPeriodAsync(id, ct)))
            .WithTags("Finance")
            .WithName("ReopenFiscalPeriod")
            .RequirePermission("finance.manage");
    }

    private static void MapPrinting(IEndpointRouteBuilder api)
    {
        api.MapGet("/print/templates", async (IPrintService service, CancellationToken ct) =>
                Results.Ok(await service.GetTemplatesAsync(ct)))
            .WithTags("Printing")
            .WithName("GetReceiptTemplates")
            .RequirePermission("settings.manage");

        api.MapPost("/print/templates", async (SaveReceiptTemplateRequest request, IPrintService service, CancellationToken ct) =>
                Results.Ok(await service.SaveTemplateAsync(request, ct)))
            .WithTags("Printing")
            .WithName("SaveReceiptTemplate")
            .RequirePermission("settings.manage");

        api.MapDelete("/print/templates/{id:guid}", async (Guid id, IPrintService service, CancellationToken ct) =>
            {
                await service.DeleteTemplateAsync(id, ct);
                return Results.NoContent();
            })
            .WithTags("Printing")
            .WithName("DeleteReceiptTemplate")
            .RequirePermission("settings.manage");

        api.MapPost("/print/jobs", async (CreatePrintJobRequest request, IPrintService service, CancellationToken ct) =>
                Results.Created("", await service.CreatePrintJobAsync(request, ct)))
            .WithTags("Printing")
            .WithName("CreatePrintJob")
            .RequirePermission("auth.session");

        api.MapGet("/print/jobs", async (Guid? documentId, string? status, int? limit, IPrintService service, CancellationToken ct) =>
                Results.Ok(await service.GetPrintJobsAsync(documentId, status, limit ?? 100, ct)))
            .WithTags("Printing")
            .WithName("GetPrintJobs")
            .RequirePermission("auth.session");

        api.MapPost("/print/jobs/{id:guid}/status", async (Guid id, UpdatePrintJobStatusRequest request, IPrintService service, CancellationToken ct) =>
                Results.Ok(await service.UpdatePrintJobStatusAsync(id, request, ct)))
            .WithTags("Printing")
            .WithName("UpdatePrintJobStatus")
            .RequirePermission("auth.session");
    }

    private static void MapBackups(IEndpointRouteBuilder api)
    {
        api.MapGet("/backups", async (IBackupService service, CancellationToken ct) =>
                Results.Ok(await service.GetBackupsAsync(ct)))
            .WithTags("Backup")
            .WithName("GetBackups")
            .RequirePermission("backup.manage");

        api.MapGet("/backups/policy", async (IBackupService service, CancellationToken ct) =>
                Results.Ok(await service.GetBackupPolicyAsync(ct)))
            .WithTags("Backup")
            .WithName("GetBackupPolicy")
            .RequirePermission("backup.manage");

        api.MapPost("/backups", async (IBackupService service, CancellationToken ct) =>
                Results.Created("", await service.CreateBackupAsync(ct)))
            .WithTags("Backup")
            .WithName("CreateBackup")
            .RequirePermission("backup.manage");

        api.MapPost("/backups/scheduled/run", async (IBackupService service, CancellationToken ct) =>
            {
                var created = await service.CreateScheduledBackupIfDueAsync(ct);
                return created is null ? Results.NoContent() : Results.Created("", created);
            })
            .WithTags("Backup")
            .WithName("RunScheduledBackupIfDue")
            .RequirePermission("backup.manage");

        api.MapPost("/backups/{id:guid}/restore", async (Guid id, IBackupService service, CancellationToken ct) =>
                Results.Ok(await service.RestoreBackupAsync(id, ct)))
            .WithTags("Backup")
            .WithName("RestoreBackup")
            .RequirePermission("backup.manage");
    }
}
