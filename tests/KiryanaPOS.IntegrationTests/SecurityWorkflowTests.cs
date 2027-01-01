using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using KiryanaPOS.Api;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Finance;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.System;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.Infrastructure.Services;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KiryanaPOS.IntegrationTests;

public sealed class SecurityWorkflowTests
{
    [Fact]
    public async Task Cashier_discount_limit_is_enforced_by_sales_service()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var categoryId = bootstrap.Categories.First().Id;
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var product = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(null,
            "CAP-TEST", "Discount cap test", categoryId, unit.Id, 15_000, 0, 0, true, 5_000, 10_000)));
        Guid cashierId;
        Guid productUnitId;
        await using (var db = host.CreateContext())
        {
            var storeId = await db.Stores.Select(item => item.Id).SingleAsync();
            var cashierRole = await db.Roles.SingleAsync(item => item.NormalizedName == "CASHIER");
            var cashier = new User
            {
                StoreId = storeId,
                UserName = "limited-cashier",
                NormalizedUserName = "LIMITED-CASHIER",
                FullName = "Limited Cashier",
                PasswordHash = "test-only",
                MaximumDiscountPercent = 5,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                RowVersion = 1
            };
            db.Users.Add(cashier);
            db.UserRoles.Add(new UserRole { UserId = cashier.Id, RoleId = cashierRole.Id });
            var discountPermissionId = await db.Permissions.Where(item => item.Code == "sales.discount.bill")
                .Select(item => item.Id).SingleAsync();
            db.UserPermissionOverrides.Add(new UserPermissionOverride
            {
                UserId = cashier.Id, PermissionId = discountPermissionId, IsGranted = true
            });
            productUnitId = await db.ProductUnits.Where(item => item.ProductId == product.Id)
                .Select(item => item.Id).SingleAsync();
            cashierId = cashier.Id;
            await db.SaveChangesAsync();
        }

        var bank = bootstrap.PaymentMethods.First(item => !item.IsCashDrawer);
        async Task<SaleDetailDto> PostSaleAsync(long discount, long amount, string reference)
        {
            await using var db = host.CreateContext();
            db.CurrentUserId = cashierId;
            return await new SalesService(db, new NumberSequenceAllocator(db)).CreateSaleAsync(new CreateSaleRequest(null,
                [new SaleLineRequest(product.Id, productUnitId, 1_000, null, 0)], discount,
                [new TenderRequest(bank.Id, amount, null, reference)], null));
        }
        async Task<HeldSaleDetailDto> HoldAsync(long discount, string notes)
        {
            await using var db = host.CreateContext();
            db.CurrentUserId = cashierId;
            return await new SalesService(db, new NumberSequenceAllocator(db)).HoldSaleAsync(new CreateHeldSaleRequest(null,
                [new SaleLineRequest(product.Id, productUnitId, 1_000, null, 0)], discount, notes));
        }

        var allowed = await PostSaleAsync(750, 14_250, "TEST-REF-1");
        Assert.Equal(14_250, allowed.GrandTotalPaisa);

        var failure = await Assert.ThrowsAsync<AppException>(() => PostSaleAsync(751, 14_249, "TEST-REF-2"));
        Assert.Equal("discount_limit_exceeded", failure.Code);

        var held = await HoldAsync(750, "Within cashier limit");
        Assert.Equal(14_250, held.GrandTotalPaisa);
        var heldFailure = await Assert.ThrowsAsync<AppException>(() => HoldAsync(751, "Over cashier limit"));
        Assert.Equal("discount_limit_exceeded", heldFailure.Code);
    }

    [Fact]
    public async Task Sales_service_rechecks_discount_permission_inside_the_posting_boundary()
    {
        await using var host = await PosTestHost.CreateAsync();
        Guid cashierId;
        await using (var db = host.CreateContext())
        {
            var storeId = await db.Stores.Select(x => x.Id).SingleAsync();
            var cashierRole = await db.Roles.SingleAsync(x => x.NormalizedName == "CASHIER");
            var cashier = new User
            {
                StoreId = storeId,
                UserName = "discount-cashier",
                NormalizedUserName = "DISCOUNT-CASHIER",
                FullName = "Discount Cashier",
                PasswordHash = "test-only",
                CreatedAtUtc = DateTimeOffset.UtcNow,
                RowVersion = 1
            };
            db.Users.Add(cashier);
            db.UserRoles.Add(new UserRole { UserId = cashier.Id, RoleId = cashierRole.Id });
            await db.SaveChangesAsync();
            cashierId = cashier.Id;
        }

        await using (var db = host.CreateContext())
        {
            db.CurrentUserId = cashierId;
            var cash = await new CashService(db, new NumberSequenceAllocator(db)).GetCashStatusAsync();
            Assert.True(cash.IsOpen);
            Assert.Null(cash.SessionId);
            Assert.Equal(0, cash.ExpectedCashPaisa);
            Assert.Empty(cash.Transactions);

            var service = new SalesService(db, new NumberSequenceAllocator(db));
            var failure = await Assert.ThrowsAsync<AppException>(() => service.CreateSaleAsync(
                new CreateSaleRequest(null, [new SaleLineRequest(Guid.CreateVersion7(), null, 1_000, null, 100)], 0, [], null)));
            Assert.Equal("permission_denied", failure.Code);
            Assert.Empty(await db.Sales.ToListAsync());
        }
    }

    [Fact]
    public async Task Owner_setup_login_logout_and_permission_changes_are_enforced_by_the_api()
    {
        await using var seeded = await PosTestHost.CreateAsync();
        await using var server = await SecurityTestServer.StartAsync(seeded.DatabasePath);
        using var client = server.Client;

        var statusResponse = await client.GetAsync("api/auth/setup-status");
        var setupStatusContent = await statusResponse.Content.ReadAsStringAsync();
        Assert.True(statusResponse.IsSuccessStatusCode, $"Setup status failed: {setupStatusContent}");
        var status = System.Text.Json.JsonSerializer.Deserialize<AuthSetupStatusDto>(setupStatusContent,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.True(status!.IsOwnerSetupRequired);

        var setup = await client.PostAsJsonAsync("api/auth/setup-owner", new OwnerSetupRequest("owner", "Shop Owner", "a-strong-owner-password-123"));
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("api/auth/setup-owner", new OwnerSetupRequest("owner", "Shop Owner", "another-strong-password-123"))).StatusCode);

        var owner = await LoginAsync(client, "owner", "a-strong-owner-password-123");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("api/test/profit")).StatusCode);

        var categoryResponse = await client.PostAsJsonAsync("api/categories", new SaveCatalogLabelRequest(null, "DRINKS", "Drinks", "Cold and hot drinks"));
        Assert.Equal(HttpStatusCode.OK, categoryResponse.StatusCode);
        var category = (await categoryResponse.Content.ReadFromJsonAsync<CatalogLabelDto>())!;
        Assert.Equal("Drinks", category.Name);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("api/categories", new SaveCatalogLabelRequest(null, "DRINKS", "Duplicate", null))).StatusCode);

        var brandResponse = await client.PostAsJsonAsync("api/brands", new SaveCatalogLabelRequest(null, "LOCAL", "Local Brand", null));
        Assert.Equal(HttpStatusCode.OK, brandResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("api/settings/store", new SaveStoreSettingsRequest("Corner Shop", "Main Road", null, "Hyderabad", "Sindh", "03000000000", null, "ur", "Welcome", "Thank you"))).StatusCode);
        var storeSettings = await client.GetFromJsonAsync<StoreSettingsDto>("api/settings/store");
        Assert.Equal("Corner Shop", storeSettings!.StoreName);
        Assert.Equal("Welcome", storeSettings.ReceiptHeader);

        var bootstrap = await client.GetFromJsonAsync<BootstrapDto>("api/bootstrap");
        var each = bootstrap!.Units.Single(unit => unit.Code == "PC");
        var dozen = bootstrap.Units.Single(unit => unit.Code == "DOZEN");
        var kg = bootstrap.Units.Single(unit => unit.Code == "KG");
        var productResponse = await client.PostAsJsonAsync("api/products", new SaveProductRequest(null, "BISCUIT-1", "Biscuit", category.Id, each.Id, 300, 0, 0, true, Barcode: "890000000001"));
        Assert.Equal(HttpStatusCode.OK, productResponse.StatusCode);
        var product = (await productResponse.Content.ReadFromJsonAsync<SaveProductResultDto>())!;
        var packageResponse = await client.PostAsJsonAsync($"api/products/{product.Id}/units", new SaveProductUnitRequest(null, dozen.Id, 12, 1, true, true, 3_600, "890000000012", "Internal"));
        Assert.Equal(HttpStatusCode.OK, packageResponse.StatusCode);
        var package = (await packageResponse.Content.ReadFromJsonAsync<ProductUnitAdminDto>())!;
        Assert.Equal(12, package.ConversionNumerator);
        Assert.Equal("890000000012", package.Barcode);
        var secondaryBarcode = await client.PostAsJsonAsync($"api/products/{product.Id}/barcodes", new SaveProductBarcodeRequest(null, package.Id, "890000000013", "Internal", false));
        Assert.Equal(HttpStatusCode.OK, secondaryBarcode.StatusCode);
        Assert.Equal(2, (await client.GetFromJsonAsync<IReadOnlyList<ProductBarcodeDto>>($"api/products/{product.Id}/units/{package.Id}/barcodes"))!.Count);
        var barcodeMatch = await client.GetFromJsonAsync<ProductBarcodeLookupDto>("api/products/barcode/890000000013");
        Assert.Equal(product.Id, barcodeMatch!.Product.Id);
        Assert.Equal(package.Id, barcodeMatch.Unit.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"api/products/{product.Id}/barcodes", new SaveProductBarcodeRequest(null, package.Id, "890000000012", "Internal", false))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"api/products/{product.Id}/units", new SaveProductUnitRequest(null, kg.Id, 1, 1, false, false, 300, null, null))).StatusCode);
        var increase = await client.PostAsJsonAsync("api/inventory/adjustments", new CreateStockAdjustmentRequest("Increase", "Opening backroom stock", [new StockAdjustmentLineRequest(product.Id, 2_500, 100)]));
        Assert.Equal(HttpStatusCode.Created, increase.StatusCode);
        var afterIncrease = (await client.GetFromJsonAsync<IReadOnlyList<ProductDto>>("api/products"))!.Single(item => item.Id == product.Id);
        Assert.Equal(2_500, afterIncrease.StockQuantityMilli);
        var decrease = await client.PostAsJsonAsync("api/inventory/adjustments", new CreateStockAdjustmentRequest("Damage", "Broken package", [new StockAdjustmentLineRequest(product.Id, 500)]));
        Assert.Equal(HttpStatusCode.Created, decrease.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("api/inventory/adjustments", new CreateStockAdjustmentRequest("Decrease", "Count correction", [new StockAdjustmentLineRequest(product.Id, 3_000)]))).StatusCode);
        var movements = await client.GetFromJsonAsync<IReadOnlyList<StockMovementDto>>($"api/inventory/movements?productId={product.Id}");
        Assert.Equal(2, movements!.Count);
        var countResponse = await client.PostAsJsonAsync("api/inventory/counts/reconcile",
            new CreateStockCountRequest("Closing shelf count", [new StockCountLineRequest(product.Id, 2_300)]));
        Assert.Equal(HttpStatusCode.Created, countResponse.StatusCode);
        var countResult = (await countResponse.Content.ReadFromJsonAsync<StockCountResultDto>())!;
        Assert.Equal(1, countResult.VarianceCount);
        Assert.Equal(30, countResult.GainValuePaisa);
        Assert.Equal(2_300, (await client.GetFromJsonAsync<IReadOnlyList<ProductDto>>("api/products"))!.Single(item => item.Id == product.Id).StockQuantityMilli);
        var heldResponse = await client.PostAsJsonAsync("api/sales/holds", new CreateHeldSaleRequest(null,
            [new SaleLineRequest(product.Id, null, 500, null, 10)], 20, "Customer returning shortly"));
        Assert.Equal(HttpStatusCode.Created, heldResponse.StatusCode);
        var held = (await heldResponse.Content.ReadFromJsonAsync<HeldSaleDetailDto>())!;
        Assert.Equal(30, held.InvoiceDiscountPaisa + held.Items.Single().LineDiscountPaisa);
        Assert.Equal("Held", held.Status);
        var heldListResponse = await client.GetAsync("api/sales/holds");
        var heldListContent = await heldListResponse.Content.ReadAsStringAsync();
        Assert.True(heldListResponse.IsSuccessStatusCode, $"Held list request failed: {heldListContent}");
        Assert.Contains((await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<IReadOnlyList<HeldSaleListItemDto>>(heldListResponse.Content))!, item => item.Id == held.Id);
        var resumed = await client.PostAsJsonAsync($"api/sales/holds/{held.Id}/resume", new { });
        Assert.Equal(HttpStatusCode.OK, resumed.StatusCode);
        Assert.Equal("Resumed", (await resumed.Content.ReadFromJsonAsync<HeldSaleDetailDto>())!.Status);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"api/sales/holds/{held.Id}")).StatusCode);

        var customerResponse = await client.PostAsJsonAsync("api/customers",
            new SavePartyRequest(null, null, "Reversal Customer", null, null, 1_000_000, true));
        Assert.Equal(HttpStatusCode.OK, customerResponse.StatusCode);
        var customer = (await customerResponse.Content.ReadFromJsonAsync<CustomerDto>())!;
        var saleResponse = await client.PostAsJsonAsync("api/sales", new CreateSaleRequest(customer.Id,
            [new SaleLineRequest(product.Id, (await client.GetFromJsonAsync<IReadOnlyList<ProductUnitAdminDto>>($"api/products/{product.Id}/units"))!.Single(item => item.UnitId == each.Id).Id, 1_000, null, 0)],
            0, [], "Reversal test"));
        var saleContent = await saleResponse.Content.ReadAsStringAsync();
        Assert.True(saleResponse.StatusCode == HttpStatusCode.Created, $"Sale creation failed: {saleContent}");
        var sale = (await saleResponse.Content.ReadFromJsonAsync<SaleDetailDto>())!;
        var reversedResponse = await client.PostAsJsonAsync($"api/sales/{sale.Id}/reverse",
            new ReverseSaleRequest("Entered against wrong customer", null, null, null));
        Assert.Equal(HttpStatusCode.Created, reversedResponse.StatusCode);
        Assert.Equal(sale.GrandTotalPaisa, (await reversedResponse.Content.ReadFromJsonAsync<SaleReturnResultDto>())!.CreditPaisa);
        Assert.Equal("Reversed", (await client.GetFromJsonAsync<SaleDetailDto>($"api/sales/{sale.Id}"))!.Status);

        var cashierResponse = await client.PostAsJsonAsync("api/auth/users/cashiers", new CreateCashierRequest("cashier1", "Counter Cashier", "a-strong-cashier-password-123"));
        Assert.Equal(HttpStatusCode.Created, cashierResponse.StatusCode);
        var cashier = (await cashierResponse.Content.ReadFromJsonAsync<ManagedUserDto>())!;
        Assert.Equal("Cashier", cashier.Role);
        Assert.DoesNotContain("reports.profit", cashier.GrantedPermissions);

        var cashierLogin = await LoginAsync(client, "cashier1", "a-strong-cashier-password-123");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cashierLogin.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("api/test/profit")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("api/test/own-sales")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("api/auth/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("api/inventory/movements")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("api/inventory/adjustments", new CreateStockAdjustmentRequest("Increase", "test", [new StockAdjustmentLineRequest(Guid.NewGuid(), 1_000, 100)]))).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.AccessToken);
        var update = await client.PutAsJsonAsync($"api/auth/users/{cashier.UserId}/permissions",
            new CashierPermissionRequest(["catalog.view", "sales.create", "sales.view.own", "cash.view.own", "cash.session.open", "cash.session.close", "reports.profit"], 7));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(7, (await update.Content.ReadFromJsonAsync<ManagedUserDto>())!.MaximumDiscountPercent);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"api/auth/users/{cashier.UserId}/permissions",
            new CashierPermissionRequest([], 101))).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cashierLogin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("api/test/profit")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("api/test/own-sales")).StatusCode);
    }

    [Fact]
    public async Task Catalog_prices_translations_and_transfer_cancel_are_exposed_over_http()
    {
        await using var seeded = await PosTestHost.CreateAsync();
        await using var server = await SecurityTestServer.StartAsync(seeded.DatabasePath);
        using var client = server.Client;
        Assert.True((await client.PostAsJsonAsync("api/auth/setup-owner",
            new OwnerSetupRequest("owner", "Shop Owner", "a-strong-owner-password-123"))).IsSuccessStatusCode);
        var login = await LoginAsync(client, "owner", "a-strong-owner-password-123");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var bootstrap = await client.GetFromJsonAsync<BootstrapDto>("api/bootstrap");
        var each = bootstrap!.Units.Single(unit => unit.Code == "PC");
        var categoryId = bootstrap.Categories.First().Id;
        var productResponse = await client.PostAsJsonAsync("api/products", new SaveProductRequest(
            null,
            "HTTP-CLOSE",
            "Closure Product",
            categoryId,
            each.Id,
            500,
            0,
            0,
            true,
            OpeningQuantityMilli: 5_000,
            OpeningUnitCostPaisa: 100,
            Translations: [new SaveProductTranslationRequest("ur", "بندش مصنوع")]));
        var productContent = await productResponse.Content.ReadAsStringAsync();
        Assert.True(productResponse.StatusCode == HttpStatusCode.OK, $"Product creation failed: {productContent}");
        var product = (await productResponse.Content.ReadFromJsonAsync<SaveProductResultDto>())!;

        var listed = (await client.GetFromJsonAsync<IReadOnlyList<ProductDto>>("api/products"))!
            .Single(item => item.Id == product.Id);
        var translation = Assert.Single(listed.Translations!);
        Assert.Equal("ur", translation.LanguageCode);
        Assert.Equal("بندش مصنوع", translation.Name);

        var units = (await client.GetFromJsonAsync<IReadOnlyList<ProductUnitAdminDto>>($"api/products/{product.Id}/units"))!;
        var baseUnit = units.Single(item => item.UnitId == each.Id);
        var priceResponse = await client.PostAsJsonAsync($"api/products/{product.Id}/prices",
            new SaveProductPriceRequest(baseUnit.Id, "Wholesale", 450));
        Assert.Equal(HttpStatusCode.OK, priceResponse.StatusCode);
        var prices = (await client.GetFromJsonAsync<IReadOnlyList<ProductPriceDto>>($"api/products/{product.Id}/prices"))!;
        Assert.Equal(500, prices.Single(item => item.PriceType == "Retail" && item.IsActive).AmountPaisa);
        Assert.Equal(450, prices.Single(item => item.PriceType == "Wholesale" && item.IsActive).AmountPaisa);

        Guid branchId;
        await using (var db = seeded.CreateContext())
        {
            var storeId = await db.Stores.Select(item => item.Id).SingleAsync();
            var branch = new Branch
            {
                StoreId = storeId,
                Code = "HTTP-BR",
                Name = "HTTP Branch",
                IsHeadOffice = false,
                IsActive = true
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        }

        var transferResponse = await client.PostAsJsonAsync("api/inventory/transfers",
            new CreateStockTransferRequest(branchId, [new StockTransferLineRequest(product.Id, 1_000)], "HTTP cancel"));
        Assert.Equal(HttpStatusCode.Created, transferResponse.StatusCode);
        var transfer = (await transferResponse.Content.ReadFromJsonAsync<StockTransferResultDto>())!;
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"api/inventory/transfers/{transfer.Id}/dispatch", null)).StatusCode);
        Assert.Equal(4_000, (await client.GetFromJsonAsync<IReadOnlyList<ProductDto>>("api/products"))!.Single(item => item.Id == product.Id).StockQuantityMilli);

        var cancelResponse = await client.PostAsync($"api/inventory/transfers/{transfer.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        var cancelled = (await cancelResponse.Content.ReadFromJsonAsync<StockTransferResultDto>())!;
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal(5_000, (await client.GetFromJsonAsync<IReadOnlyList<ProductDto>>("api/products"))!.Single(item => item.Id == product.Id).StockQuantityMilli);

        var localizationResponse = await client.PostAsJsonAsync("api/localization/resources",
            new SaveLocalizedResourceRequest("en", "Common", "Pos.Title", "Counter Checkout"));
        Assert.Equal(HttpStatusCode.OK, localizationResponse.StatusCode);
        var overrides = (await client.GetFromJsonAsync<IReadOnlyList<LocalizedResourceDto>>("api/localization/overrides"))!;
        Assert.Equal("Counter Checkout", overrides.Single(item => item.ResourceKey == "Pos.Title").Value);

        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        var imageResponse = await client.PostAsJsonAsync($"api/products/{product.Id}/images",
            new SaveProductImageRequest("pixel.png", "image/png", Convert.ToBase64String(png), "Pixel", true));
        Assert.Equal(HttpStatusCode.Created, imageResponse.StatusCode);
        var image = (await imageResponse.Content.ReadFromJsonAsync<ProductImageDto>())!;
        Assert.True(image.IsPrimary);
        var imageContent = await client.GetByteArrayAsync($"api/products/{product.Id}/images/{image.Id}/content");
        Assert.Equal(png, imageContent);
    }

    [Fact]
    public async Task Login_lockout_and_account_deactivation_block_new_and_existing_sessions()
    {
        await using var seeded = await PosTestHost.CreateAsync();
        await using var server = await SecurityTestServer.StartAsync(seeded.DatabasePath);
        using var client = server.Client;
        await client.PostAsJsonAsync("api/auth/setup-owner", new OwnerSetupRequest("owner", "Shop Owner", "a-strong-owner-password-123"));

        for (var i = 0; i < 4; i++)
        {
            var failedLogin = await client.PostAsJsonAsync("api/auth/login", new LoginRequest("owner", "incorrect-password"));
            var failedLoginContent = await failedLogin.Content.ReadAsStringAsync();
            Assert.True(failedLogin.StatusCode == HttpStatusCode.Unauthorized, $"Failed login returned {failedLogin.StatusCode}: {failedLoginContent}");
        }
        Assert.Equal((HttpStatusCode)423, (await client.PostAsJsonAsync("api/auth/login", new LoginRequest("owner", "incorrect-password"))).StatusCode);
        Assert.Equal((HttpStatusCode)423, (await client.PostAsJsonAsync("api/auth/login", new LoginRequest("owner", "a-strong-owner-password-123"))).StatusCode);

        await using (var db = seeded.CreateContext())
        {
            var owner = await db.Users.SingleAsync();
            owner.IsLocked = false;
            owner.FailedAccessCount = 0;
            owner.LockoutEndUtc = null;
            await db.SaveChangesAsync();
        }

        var ownerLogin = await LoginAsync(client, "owner", "a-strong-owner-password-123");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerLogin.AccessToken);
        var cashierResponse = await client.PostAsJsonAsync("api/auth/users/cashiers", new CreateCashierRequest("cashier1", "Counter Cashier", "a-strong-cashier-password-123"));
        var cashier = (await cashierResponse.Content.ReadFromJsonAsync<ManagedUserDto>())!;
        var cashierLogin = await LoginAsync(client, "cashier1", "a-strong-cashier-password-123");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ownerLogin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"api/auth/users/{cashier.UserId}/deactivate", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cashierLogin.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("api/test/own-sales")).StatusCode);
    }

    [Fact]
    public async Task Idempotency_replays_completed_request_rejects_body_mismatch_and_survives_server_restart()
    {
        await using var seeded = await PosTestHost.CreateAsync();
        var firstServer = await SecurityTestServer.StartAsync(seeded.DatabasePath);
        var accessToken = (await firstServer.Client.PostAsJsonAsync("api/auth/setup-owner",
                new OwnerSetupRequest("owner", "Shop Owner", "a-strong-owner-password-123"))).IsSuccessStatusCode
            ? (await LoginAsync(firstServer.Client, "owner", "a-strong-owner-password-123")).AccessToken
            : throw new InvalidOperationException("Owner setup failed in idempotency workflow.");

        async Task<HttpResponseMessage> SendAsync(SecurityTestServer target, string value, string key = "checkout-retry-001")
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/test/idempotency")
            {
                Content = JsonContent.Create(new IdempotencyProbeRequest(value))
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Add("Idempotency-Key", key);
            return await target.Client.SendAsync(request);
        }

        var first = await SendAsync(firstServer, "sale-one");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstBody = await first.Content.ReadAsStringAsync();
        Assert.Contains("\"calls\":1", firstBody);

        var replay = await SendAsync(firstServer, "sale-one");
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(firstBody, await replay.Content.ReadAsStringAsync());

        var mismatch = await SendAsync(firstServer, "different-sale");
        Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
        Assert.Contains("idempotency_conflict", await mismatch.Content.ReadAsStringAsync());

        var concurrent = await Task.WhenAll(
            SendAsync(firstServer, "sale-two", "checkout-concurrent-001"),
            SendAsync(firstServer, "sale-two", "checkout-concurrent-001"));
        var concurrentSuccesses = concurrent.Where(response => response.StatusCode == HttpStatusCode.OK).ToArray();
        Assert.NotEmpty(concurrentSuccesses);
        foreach (var response in concurrentSuccesses)
            Assert.Contains("\"calls\":2", await response.Content.ReadAsStringAsync());
        Assert.All(concurrent.Where(response => response.StatusCode != HttpStatusCode.OK), response =>
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        await firstServer.DisposeAsync();

        var restartedServer = await SecurityTestServer.StartAsync(seeded.DatabasePath);
        await using (restartedServer)
        {
            var afterRestart = await SendAsync(restartedServer, "sale-one");
            Assert.Equal(HttpStatusCode.OK, afterRestart.StatusCode);
            Assert.Equal(firstBody, await afterRestart.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Idempotency_expires_completed_keys_and_rejects_in_progress_collision()
    {
        await using var seeded = await PosTestHost.CreateAsync();
        await using var server = await SecurityTestServer.StartAsync(seeded.DatabasePath);
        Assert.True((await server.Client.PostAsJsonAsync("api/auth/setup-owner",
            new OwnerSetupRequest("owner", "Shop Owner", "a-strong-owner-password-123"))).IsSuccessStatusCode);
        var login = await LoginAsync(server.Client, "owner", "a-strong-owner-password-123");

        async Task<HttpResponseMessage> SendAsync(string value, string key)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "api/test/idempotency")
            {
                Content = JsonContent.Create(new IdempotencyProbeRequest(value))
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
            request.Headers.Add("Idempotency-Key", key);
            return await server.Client.SendAsync(request);
        }

        var first = await SendAsync("expiry-sale", "expiring-key");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains("\"calls\":1", await first.Content.ReadAsStringAsync());

        await using (var db = seeded.CreateContext())
        {
            var key = await db.IdempotencyKeys.SingleAsync(item => item.IdempotencyKeyValue == "expiring-key");
            key.ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var replayAfterExpiry = await SendAsync("expiry-sale", "expiring-key");
        Assert.Equal(HttpStatusCode.OK, replayAfterExpiry.StatusCode);
        Assert.Contains("\"calls\":2", await replayAfterExpiry.Content.ReadAsStringAsync());

        var inProgressSeed = await SendAsync("busy-sale", "busy-key");
        Assert.Equal(HttpStatusCode.OK, inProgressSeed.StatusCode);
        await using (var db = seeded.CreateContext())
        {
            var key = await db.IdempotencyKeys.SingleAsync(item => item.IdempotencyKeyValue == "busy-key");
            key.Status = IdempotencyStatus.InProgress;
            await db.SaveChangesAsync();
        }

        var collision = await SendAsync("busy-sale", "busy-key");
        Assert.Equal(HttpStatusCode.Conflict, collision.StatusCode);
        Assert.Contains("idempotency_in_progress", await collision.Content.ReadAsStringAsync());
        await using (var db = seeded.CreateContext())
        {
            var key = await db.IdempotencyKeys.SingleAsync(item => item.IdempotencyKeyValue == "busy-key");
            key.Status = IdempotencyStatus.Failed;
            await db.SaveChangesAsync();
        }

        var failedReplay = await SendAsync("busy-sale", "busy-key");
        Assert.Equal(HttpStatusCode.Conflict, failedReplay.StatusCode);
        Assert.Contains("idempotency_failed", await failedReplay.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Completed_workflow_endpoints_are_exposed_to_authenticated_owner()
    {
        await using var seeded = await PosTestHost.CreateAsync();
        await using var server = await SecurityTestServer.StartAsync(seeded.DatabasePath);
        Assert.True((await server.Client.PostAsJsonAsync("api/auth/setup-owner",
            new OwnerSetupRequest("owner", "Shop Owner", "a-strong-owner-password-123"))).IsSuccessStatusCode);
        var login = await LoginAsync(server.Client, "owner", "a-strong-owner-password-123");
        server.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var branchesResponse = await server.Client.GetAsync("api/inventory/transfer-branches");
        Assert.Equal(HttpStatusCode.OK, branchesResponse.StatusCode);
        var branches = await branchesResponse.Content.ReadFromJsonAsync<List<BranchOptionDto>>();
        Assert.Single(branches!);
        Assert.True(branches![0].IsHeadOffice);
        var transfers = await server.Client.GetFromJsonAsync<List<StockTransferDto>>("api/inventory/transfers");
        Assert.Empty(transfers!);
        var payments = await server.Client.GetFromJsonAsync<List<PaymentListItemDto>>("api/payments");
        Assert.Empty(payments!);
        var returns = await server.Client.GetFromJsonAsync<List<KiryanaPOS.Contracts.Purchasing.PurchaseReturnListItemDto>>("api/purchase-returns");
        Assert.Empty(returns!);

        var bootstrap = await server.Client.GetFromJsonAsync<BootstrapDto>("api/bootstrap");
        var category = bootstrap!.Categories.First();
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");

        var initialTranslationsResponse = await server.Client.GetAsync($"api/categories/{category.Id}/translations");
        Assert.Equal(HttpStatusCode.OK, initialTranslationsResponse.StatusCode);
        var initialTranslations = await initialTranslationsResponse.Content.ReadFromJsonAsync<List<EntityTranslationDto>>();
        Assert.Empty(initialTranslations!);

        var deviceResponse = await server.Client.PostAsJsonAsync("api/devices",
            new RegisterDeviceRequest("API-COUNTER", "API Counter", "api-counter-fingerprint"));
        Assert.Equal(HttpStatusCode.Created, deviceResponse.StatusCode);
        var device = await deviceResponse.Content.ReadFromJsonAsync<DeviceRegistrationDto>();
        Assert.NotNull(device);

        var correlationId = Guid.NewGuid();
        using (var translationRequest = new HttpRequestMessage(HttpMethod.Post, $"api/categories/{category.Id}/translations")
               {
                   Content = JsonContent.Create(new SaveEntityTranslationRequest("ur", "API گروسری"))
               })
        {
            translationRequest.Headers.Add("X-Correlation-ID", correlationId.ToString("D"));
            translationRequest.Headers.Add("X-Device-Registration-Id", device!.Id.ToString("D"));
            var translationResponse = await server.Client.SendAsync(translationRequest);
            Assert.Equal(HttpStatusCode.OK, translationResponse.StatusCode);
            var savedTranslation = await translationResponse.Content.ReadFromJsonAsync<EntityTranslationDto>();
            Assert.Equal("API گروسری", savedTranslation!.Name);
        }

        await using (var db = seeded.CreateContext())
        {
            var audit = await db.AuditLogs
                .Where(item => item.Action == "category.translation_saved")
                .OrderByDescending(item => item.OccurredAtUtc)
                .ThenByDescending(item => item.Id)
                .FirstAsync();
            Assert.Equal(correlationId, audit.CorrelationId);
            Assert.Equal(device!.Id, audit.DeviceRegistrationId);
            Assert.Equal("POST", audit.HttpMethod);
            Assert.Contains("/translations", audit.Path);
        }

        var paymentTranslationResponse = await server.Client.PostAsJsonAsync(
            $"api/payment-methods/{bank.Id}/translations",
            new SaveEntityTranslationRequest("ur", "API بینک"));
        Assert.Equal(HttpStatusCode.OK, paymentTranslationResponse.StatusCode);
        var savedPaymentTranslation = await paymentTranslationResponse.Content.ReadFromJsonAsync<EntityTranslationDto>();
        Assert.Equal("API بینک", savedPaymentTranslation!.Name);

        var categoriesAfterTranslation = await server.Client.GetFromJsonAsync<BootstrapDto>("api/bootstrap");
        Assert.Equal("API گروسری",
            categoriesAfterTranslation!.Categories.Single(item => item.Id == category.Id).Translations!.Single().Name);
        Assert.Equal("API بینک",
            categoriesAfterTranslation.PaymentMethods.Single(item => item.Id == bank.Id).Translations!.Single().Name);

        var accounts = await server.Client.GetFromJsonAsync<List<AccountDto>>("api/finance/accounts");
        Assert.NotEmpty(accounts!);
        var fiscalPeriods = await server.Client.GetFromJsonAsync<List<FiscalPeriodDto>>("api/finance/fiscal-periods");
        Assert.NotEmpty(fiscalPeriods!);

        var eod = await server.Client.GetFromJsonAsync<EndOfDayReportDto>(
            $"api/reports/end-of-day?date={bootstrap.Store.BusinessDate}");
        Assert.Equal(bootstrap.Store.BusinessDate, eod!.BusinessDate);

        var customerResponse = await server.Client.PostAsJsonAsync("api/customers",
            new SavePartyRequest(null, null, "API Statement Customer", null, null, 100_000, true));
        Assert.Equal(HttpStatusCode.OK, customerResponse.StatusCode);
        var customer = await customerResponse.Content.ReadFromJsonAsync<CustomerDto>();
        var customerStatement = await server.Client.GetFromJsonAsync<PartyStatementDto>(
            $"api/reports/customers/{customer!.Id}/statement?from={bootstrap.Store.BusinessDate}&to={bootstrap.Store.BusinessDate}");
        Assert.Equal(customer.Id, customerStatement!.PartyId);

        var supplierResponse = await server.Client.PostAsJsonAsync("api/suppliers",
            new SavePartyRequest(null, null, "API Statement Supplier", null, null, 100_000, true));
        Assert.Equal(HttpStatusCode.OK, supplierResponse.StatusCode);
        var supplier = await supplierResponse.Content.ReadFromJsonAsync<SupplierDto>();
        var supplierStatement = await server.Client.GetFromJsonAsync<PartyStatementDto>(
            $"api/reports/suppliers/{supplier!.Id}/statement?from={bootstrap.Store.BusinessDate}&to={bootstrap.Store.BusinessDate}");
        Assert.Equal(supplier.Id, supplierStatement!.PartyId);

        using (var invalidDeviceHeader = new HttpRequestMessage(HttpMethod.Get, "api/notifications"))
        {
            invalidDeviceHeader.Headers.Add("X-Device-Registration-Id", "not-a-guid");
            var response = await server.Client.SendAsync(invalidDeviceHeader);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using (var staleDeviceHeader = new HttpRequestMessage(HttpMethod.Get, "api/notifications"))
        {
            staleDeviceHeader.Headers.Add("X-Device-Registration-Id", Guid.NewGuid().ToString("D"));
            var response = await server.Client.SendAsync(staleDeviceHeader);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    private static async Task<LoginResultDto> LoginAsync(HttpClient client, string userName, string password)
    {
        var response = await client.PostAsJsonAsync("api/auth/login", new LoginRequest(userName, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LoginResultDto>())!;
    }

    private sealed class SecurityTestServer : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private SecurityTestServer(WebApplication app, HttpClient client) { _app = app; Client = client; }
        public HttpClient Client { get; }

        public static async Task<SecurityTestServer> StartAsync(string databasePath)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var connectionString = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                ForeignKeys = true,
                DefaultTimeout = 15,
                Pooling = true
            }.ToString();
            builder.Services.AddDbContext<KiryanaDbContext>(options => options.UseSqlite(connectionString,
                sqlite => sqlite.MigrationsAssembly(typeof(KiryanaDbContext).Assembly.FullName)));
            builder.Services.AddScoped<INumberSequenceAllocator, NumberSequenceAllocator>();
            builder.Services.AddScoped<ICatalogService, CatalogService>();
            builder.Services.AddScoped<IInventoryService, InventoryService>();
            builder.Services.AddScoped<IPartyService, PartyService>();
            builder.Services.AddScoped<ISalesService, SalesService>();
            builder.Services.AddScoped<IPurchasingService, PurchasingService>();
            builder.Services.AddScoped<ICashService, CashService>();
            builder.Services.AddScoped<IReportService, ReportService>();
            builder.Services.AddScoped<IFinanceAdminService, FinanceAdminService>();
            builder.Services.AddScoped<IBackupService, BackupService>();
            builder.Services.AddScoped<IPrintService, PrintService>();
            builder.Services.AddScoped<ISystemManagementService, SystemManagementService>();
            var app = builder.Build();
            app.UseRouting();
            app.Use(async (http, next) =>
            {
                try { await next(); }
                catch (AppException exception)
                {
                    http.Response.StatusCode = exception.StatusCode;
                    await http.Response.WriteAsJsonAsync(new { code = exception.Code, detail = exception.Message });
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine(exception);
                    http.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    await http.Response.WriteAsJsonAsync(new { detail = exception.ToString() });
                }
            });
            app.UseSessionAuthorization();
            app.UsePosRequestContext();
            app.UseIdempotency();
            app.MapSecurityApi();
            app.MapPosApi();
            var idempotencyCalls = 0;
            app.MapPost("/api/test/idempotency", (IdempotencyProbeRequest request) =>
            {
                var calls = ++idempotencyCalls;
                return Results.Ok(new { request.Value, calls });
            }).RequirePermission("sales.create");
            app.MapGet("/api/test/profit", () => Results.Ok()).RequirePermission("reports.profit");
            app.MapGet("/api/test/own-sales", () => Results.Ok()).RequirePermission("sales.view.own");
            await app.StartAsync();
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
            return new SecurityTestServer(app, new HttpClient { BaseAddress = new Uri(addresses.Addresses.Single() + "/") });
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private sealed record IdempotencyProbeRequest(string Value);
}
