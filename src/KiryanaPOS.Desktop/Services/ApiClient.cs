using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Net.Http.Headers;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Finance;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Printing;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Contracts.System;

namespace KiryanaPOS.Desktop.Services;

/// <summary>
/// Thin HTTP gateway to the local host API. The desktop never opens SQLite directly; every
/// durable read and write goes through the API so single-PC and future LAN modes share one path.
/// </summary>
public sealed class ApiClient
{
    public const string DefaultBaseUrl = "http://127.0.0.1:5187";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private const int MaxTransportAttempts = 3;
    private readonly HttpClient _http;
    private readonly TimeSpan _retryDelay;

    public ApiClient(string? baseUrl = null)
        : this(baseUrl, handler: null, retryDelay: null)
    {
    }

    /// <summary>Test seam for injecting a custom transport handler and short retry delay.</summary>
    public ApiClient(string? baseUrl, HttpMessageHandler? handler, TimeSpan? retryDelay = null)
    {
        var configured = baseUrl
            ?? Environment.GetEnvironmentVariable("KIRYANA_API_URL")
            ?? DefaultBaseUrl;
        _http = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: false);
        _http.BaseAddress = new Uri(configured.TrimEnd('/') + "/");
        _http.Timeout = TimeSpan.FromSeconds(30);
        _retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(150);
    }

    public string BaseAddress => _http.BaseAddress?.ToString() ?? DefaultBaseUrl;

    public Task<AuthSetupStatusDto> GetAuthSetupStatusAsync(CancellationToken cancellationToken = default) =>
        SendAsync<AuthSetupStatusDto>(HttpMethod.Get, "api/auth/setup-status", null, cancellationToken);

    public Task<AuthSetupStatusDto> SetupOwnerAsync(OwnerSetupRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AuthSetupStatusDto>(HttpMethod.Post, "api/auth/setup-owner", request, cancellationToken);

    public Task<LoginResultDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<LoginResultDto>(HttpMethod.Post, "api/auth/login", request, cancellationToken);

    public Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Post, "api/auth/change-password", request, cancellationToken);

    public void SetAccessToken(string? accessToken) =>
        _http.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(accessToken)
            ? null
            : new AuthenticationHeaderValue("Bearer", accessToken);

    public Task LogoutAsync(CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Post, "api/auth/logout", null, cancellationToken);

    public Task<IReadOnlyList<ManagedUserDto>> GetUsersAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ManagedUserDto>>(HttpMethod.Get, "api/auth/users", null, cancellationToken);

    public Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<PermissionDto>>(HttpMethod.Get, "api/auth/permissions", null, cancellationToken);

    public Task<ManagedUserDto> CreateCashierAsync(CreateCashierRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ManagedUserDto>(HttpMethod.Post, "api/auth/users/cashiers", request, cancellationToken);

    public Task<ManagedUserDto> SetCashierPermissionsAsync(Guid userId, CashierPermissionRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ManagedUserDto>(HttpMethod.Put, $"api/auth/users/{userId}/permissions", request, cancellationToken);

    public Task<ManagedUserDto> SetCashierActiveAsync(Guid userId, bool active, CancellationToken cancellationToken = default) =>
        SendAsync<ManagedUserDto>(HttpMethod.Post, $"api/auth/users/{userId}/{(active ? "activate" : "deactivate")}", null, cancellationToken);

    public Task ResetCashierPasswordAsync(Guid userId, ResetCashierPasswordRequest request, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Post, $"api/auth/users/{userId}/reset-password", request, cancellationToken);

    public async Task<BootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default)
    {
        var bootstrap = await SendAsync<BootstrapDto>(HttpMethod.Get, "api/bootstrap", null, cancellationToken);
        return bootstrap with
        {
            Categories = bootstrap.Categories
                .Select(item => item with { Name = LocalizeName(item.Name, item.Translations) })
                .ToArray(),
            PaymentMethods = bootstrap.PaymentMethods
                .Select(item => item with { Name = LocalizeName(item.Name, item.Translations) })
                .ToArray()
        };
    }

    private static string LocalizeName(string fallback, IReadOnlyList<EntityTranslationDto>? translations)
    {
        var language = KiryanaPOS.Desktop.Localization.LocalizationManager.Instance.LanguageCode;
        var match = translations?.FirstOrDefault(item =>
            item.IsActive
            && string.Equals(item.LanguageCode, language, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(item.Name));
        return match?.Name ?? fallback;
    }

    public Task<StoreSettingsDto> GetStoreSettingsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<StoreSettingsDto>(HttpMethod.Get, "api/settings/store", null, cancellationToken);

    public Task<IReadOnlyList<BackupHistoryDto>> GetBackupsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<BackupHistoryDto>>(HttpMethod.Get, "api/backups", null, cancellationToken);

    public Task<BackupHistoryDto> CreateBackupAsync(CancellationToken cancellationToken = default) =>
        SendAsync<BackupHistoryDto>(HttpMethod.Post, "api/backups", null, cancellationToken);

    public Task<BackupPolicyDto> GetBackupPolicyAsync(CancellationToken cancellationToken = default) =>
        SendAsync<BackupPolicyDto>(HttpMethod.Get, "api/backups/policy", null, cancellationToken);

    public Task<BackupRestoreResultDto> RestoreBackupAsync(Guid backupId, CancellationToken cancellationToken = default) =>
        SendAsync<BackupRestoreResultDto>(HttpMethod.Post, $"api/backups/{backupId}/restore", null, cancellationToken);

    public Task<IReadOnlyList<ReceiptTemplateDto>> GetReceiptTemplatesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ReceiptTemplateDto>>(HttpMethod.Get, "api/print/templates", null, cancellationToken);

    public Task<ReceiptTemplateDto> SaveReceiptTemplateAsync(SaveReceiptTemplateRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ReceiptTemplateDto>(HttpMethod.Post, "api/print/templates", request, cancellationToken);

    public Task DeleteReceiptTemplateAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/print/templates/{id}", null, cancellationToken);

    public Task<PrintJobDto> CreatePrintJobAsync(CreatePrintJobRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PrintJobDto>(HttpMethod.Post, "api/print/jobs", request, cancellationToken);

    public Task<IReadOnlyList<PrintJobDto>> GetPrintJobsAsync(Guid? documentId = null, string? status = null, int limit = 100, CancellationToken cancellationToken = default)
    {
        var query = new List<string> { $"limit={limit}" };
        if (documentId is not null) query.Add($"documentId={documentId}");
        if (!string.IsNullOrWhiteSpace(status)) query.Add($"status={Uri.EscapeDataString(status)}");
        return SendAsync<IReadOnlyList<PrintJobDto>>(HttpMethod.Get, "api/print/jobs?" + string.Join("&", query), null, cancellationToken);
    }

    public Task<PrintJobDto> UpdatePrintJobStatusAsync(Guid id, UpdatePrintJobStatusRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PrintJobDto>(HttpMethod.Post, $"api/print/jobs/{id}/status", request, cancellationToken);

    public Task SaveStoreSettingsAsync(SaveStoreSettingsRequest request, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Put, "api/settings/store", request, cancellationToken);

    public Task<IReadOnlyList<CatalogLabelDto>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<CatalogLabelDto>>(HttpMethod.Get, "api/categories", null, cancellationToken);

    public Task<CatalogLabelDto> SaveCategoryAsync(SaveCatalogLabelRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CatalogLabelDto>(HttpMethod.Post, "api/categories", request, cancellationToken);

    public Task<IReadOnlyList<EntityTranslationDto>> GetCategoryTranslationsAsync(Guid categoryId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<EntityTranslationDto>>(HttpMethod.Get, $"api/categories/{categoryId}/translations", null, cancellationToken);

    public Task<EntityTranslationDto> SaveCategoryTranslationAsync(Guid categoryId, SaveEntityTranslationRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<EntityTranslationDto>(HttpMethod.Post, $"api/categories/{categoryId}/translations", request, cancellationToken);

    public Task<IReadOnlyList<EntityTranslationDto>> GetPaymentMethodTranslationsAsync(Guid paymentMethodId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<EntityTranslationDto>>(HttpMethod.Get, $"api/payment-methods/{paymentMethodId}/translations", null, cancellationToken);

    public Task<EntityTranslationDto> SavePaymentMethodTranslationAsync(Guid paymentMethodId, SaveEntityTranslationRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<EntityTranslationDto>(HttpMethod.Post, $"api/payment-methods/{paymentMethodId}/translations", request, cancellationToken);

    public Task<IReadOnlyList<CatalogLabelDto>> GetBrandsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<CatalogLabelDto>>(HttpMethod.Get, "api/brands", null, cancellationToken);

    public Task<CatalogLabelDto> SaveBrandAsync(SaveCatalogLabelRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CatalogLabelDto>(HttpMethod.Post, "api/brands", request, cancellationToken);

    public Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ProductDto>>(HttpMethod.Get, "api/products", null, cancellationToken);

    public Task<SaveProductResultDto> SaveProductAsync(SaveProductRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SaveProductResultDto>(HttpMethod.Post, "api/products", request, cancellationToken);

    public Task<IReadOnlyList<ProductUnitAdminDto>> GetProductUnitsAsync(Guid productId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ProductUnitAdminDto>>(HttpMethod.Get, $"api/products/{productId}/units", null, cancellationToken);

    public Task<ProductBarcodeLookupDto> FindProductByBarcodeAsync(string barcode, CancellationToken cancellationToken = default) =>
        SendAsync<ProductBarcodeLookupDto>(HttpMethod.Get, $"api/products/barcode/{Uri.EscapeDataString(barcode)}", null, cancellationToken);

    public Task<ProductUnitAdminDto> SaveProductUnitAsync(Guid productId, SaveProductUnitRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ProductUnitAdminDto>(HttpMethod.Post, $"api/products/{productId}/units", request, cancellationToken);

    public Task<IReadOnlyList<ProductBarcodeDto>> GetProductBarcodesAsync(Guid productId, Guid productUnitId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ProductBarcodeDto>>(HttpMethod.Get, $"api/products/{productId}/units/{productUnitId}/barcodes", null, cancellationToken);

    public Task<ProductBarcodeDto> SaveProductBarcodeAsync(Guid productId, SaveProductBarcodeRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ProductBarcodeDto>(HttpMethod.Post, $"api/products/{productId}/barcodes", request, cancellationToken);

    public Task<IReadOnlyList<ProductPriceDto>> GetProductPricesAsync(Guid productId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ProductPriceDto>>(HttpMethod.Get, $"api/products/{productId}/prices", null, cancellationToken);

    public Task<ProductPriceDto> SaveProductPriceAsync(Guid productId, SaveProductPriceRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ProductPriceDto>(HttpMethod.Post, $"api/products/{productId}/prices", request, cancellationToken);

    public Task<IReadOnlyList<ProductImageDto>> GetProductImagesAsync(Guid productId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ProductImageDto>>(HttpMethod.Get, $"api/products/{productId}/images", null, cancellationToken);

    public Task<ProductImageDto> SaveProductImageAsync(Guid productId, SaveProductImageRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ProductImageDto>(HttpMethod.Post, $"api/products/{productId}/images", request, cancellationToken);

    public Task<ProductImageDto> SetPrimaryProductImageAsync(Guid productId, Guid imageId, CancellationToken cancellationToken = default) =>
        SendAsync<ProductImageDto>(HttpMethod.Post, $"api/products/{productId}/images/{imageId}/primary", null, cancellationToken);

    public Task DeleteProductImageAsync(Guid productId, Guid imageId, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/products/{productId}/images/{imageId}", null, cancellationToken);

    public async Task<byte[]> GetProductImageContentAsync(Guid productId, Guid imageId, CancellationToken cancellationToken = default)
    {
        using var response = await SendWithRetryAsync(
            HttpMethod.Get,
            $"api/products/{productId}/images/{imageId}/content",
            null,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await BuildExceptionAsync(response, cancellationToken);
        }

        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public Task<IReadOnlyList<StockMovementDto>> GetStockMovementsAsync(Guid? productId = null, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<StockMovementDto>>(HttpMethod.Get, productId is null ? "api/inventory/movements" : $"api/inventory/movements?productId={productId}", null, cancellationToken);

    public Task<IReadOnlyList<ProductBatchDto>> GetBatchesAsync(Guid? productId = null, bool includeEmpty = true, CancellationToken cancellationToken = default)
    {
        var query = new List<string> { $"includeEmpty={(includeEmpty ? "true" : "false")}" };
        if (productId is not null) query.Add($"productId={productId}");
        return SendAsync<IReadOnlyList<ProductBatchDto>>(HttpMethod.Get, "api/inventory/batches?" + string.Join("&", query), null, cancellationToken);
    }

    public Task<InventoryBatchReportDto> GetBatchReportAsync(int withinDays = 30, CancellationToken cancellationToken = default) =>
        SendAsync<InventoryBatchReportDto>(HttpMethod.Get, $"api/inventory/batches/report?withinDays={withinDays}", null, cancellationToken);

    public Task<StockAdjustmentResultDto> CreateStockAdjustmentAsync(CreateStockAdjustmentRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<StockAdjustmentResultDto>(HttpMethod.Post, "api/inventory/adjustments", request, cancellationToken);

    public Task<StockCountResultDto> ReconcileStockCountAsync(CreateStockCountRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<StockCountResultDto>(HttpMethod.Post, "api/inventory/counts/reconcile", request, cancellationToken);

    public Task<IReadOnlyList<BranchOptionDto>> GetTransferBranchesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<BranchOptionDto>>(HttpMethod.Get, "api/inventory/transfer-branches", null, cancellationToken);

    public Task<IReadOnlyList<StockTransferDto>> GetStockTransfersAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<StockTransferDto>>(HttpMethod.Get, "api/inventory/transfers", null, cancellationToken);

    public Task<StockTransferResultDto> CreateStockTransferAsync(CreateStockTransferRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<StockTransferResultDto>(HttpMethod.Post, "api/inventory/transfers", request, cancellationToken);

    public Task<StockTransferResultDto> DispatchStockTransferAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<StockTransferResultDto>(HttpMethod.Post, $"api/inventory/transfers/{id}/dispatch", null, cancellationToken);

    public Task<StockTransferResultDto> CancelStockTransferAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<StockTransferResultDto>(HttpMethod.Post, $"api/inventory/transfers/{id}/cancel", null, cancellationToken);

    public Task<StockTransferResultDto> ReceiveStockTransferAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<StockTransferResultDto>(HttpMethod.Post, $"api/inventory/transfers/{id}/receive", null, cancellationToken);

    public Task<StockTransferResultDto> ReceiveStockTransferPartialAsync(
        Guid id,
        ReceiveStockTransferRequest request,
        CancellationToken cancellationToken = default) =>
        SendAsync<StockTransferResultDto>(HttpMethod.Post, $"api/inventory/transfers/{id}/receive-partial", request, cancellationToken);

    public Task<IReadOnlyList<PaymentListItemDto>> GetPaymentsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<PaymentListItemDto>>(HttpMethod.Get, "api/payments", null, cancellationToken);

    public Task<PartyPaymentReversalResultDto> ReversePaymentAsync(Guid paymentId, ReversePaymentRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PartyPaymentReversalResultDto>(HttpMethod.Post, $"api/payments/{paymentId}/reverse", request, cancellationToken);

    public Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<CustomerDto>>(HttpMethod.Get, "api/customers", null, cancellationToken);

    public Task<CustomerDto> SaveCustomerAsync(SavePartyRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CustomerDto>(HttpMethod.Post, "api/customers", request, cancellationToken);

    public Task<PartyPaymentResultDto> ReceiveCustomerPaymentAsync(Guid customerId, PartyPaymentRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PartyPaymentResultDto>(HttpMethod.Post, $"api/customers/{customerId}/payments", request, cancellationToken);

    public Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<SupplierDto>>(HttpMethod.Get, "api/suppliers", null, cancellationToken);

    public Task<SupplierDto> SaveSupplierAsync(SavePartyRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SupplierDto>(HttpMethod.Post, "api/suppliers", request, cancellationToken);

    public Task<PartyPaymentResultDto> PaySupplierAsync(Guid supplierId, PartyPaymentRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PartyPaymentResultDto>(HttpMethod.Post, $"api/suppliers/{supplierId}/payments", request, cancellationToken);

    public Task<IReadOnlyList<SaleListItemDto>> GetSalesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<SaleListItemDto>>(HttpMethod.Get, "api/sales", null, cancellationToken);

    public Task<SaleDetailDto> GetSaleAsync(Guid saleId, CancellationToken cancellationToken = default) =>
        SendAsync<SaleDetailDto>(HttpMethod.Get, $"api/sales/{saleId}", null, cancellationToken);

    public Task<SaleDetailDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SaleDetailDto>(HttpMethod.Post, "api/sales", request, cancellationToken);

    public Task<IReadOnlyList<HeldSaleListItemDto>> GetHeldSalesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<HeldSaleListItemDto>>(HttpMethod.Get, "api/sales/holds", null, cancellationToken);

    public Task<HeldSaleDetailDto> HoldSaleAsync(CreateHeldSaleRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<HeldSaleDetailDto>(HttpMethod.Post, "api/sales/holds", request, cancellationToken);

    public Task<HeldSaleDetailDto> ResumeHeldSaleAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<HeldSaleDetailDto>(HttpMethod.Post, $"api/sales/holds/{id}/resume", null, cancellationToken);

    public Task VoidHeldSaleAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"api/sales/holds/{id}", null, cancellationToken);

    public Task<SaleReturnResultDto> CreateSaleReturnAsync(Guid saleId, CreateSaleReturnRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SaleReturnResultDto>(HttpMethod.Post, $"api/sales/{saleId}/returns", request, cancellationToken);

    public Task<SaleReturnResultDto> ReverseSaleAsync(Guid saleId, ReverseSaleRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SaleReturnResultDto>(HttpMethod.Post, $"api/sales/{saleId}/reverse", request, cancellationToken);

    public Task<IReadOnlyList<PurchaseListItemDto>> GetPurchasesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<PurchaseListItemDto>>(HttpMethod.Get, "api/purchases", null, cancellationToken);

    public Task<PurchaseDetailDto> GetPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default) =>
        SendAsync<PurchaseDetailDto>(HttpMethod.Get, $"api/purchases/{purchaseId}", null, cancellationToken);

    public Task<PurchaseDetailDto> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PurchaseDetailDto>(HttpMethod.Post, "api/purchases", request, cancellationToken);

    public Task<PurchaseReturnResultDto> CreatePurchaseReturnAsync(Guid purchaseId, CreatePurchaseReturnRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PurchaseReturnResultDto>(HttpMethod.Post, $"api/purchases/{purchaseId}/returns", request, cancellationToken);

    public Task<IReadOnlyList<PurchaseReturnListItemDto>> GetPurchaseReturnsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<PurchaseReturnListItemDto>>(HttpMethod.Get, "api/purchase-returns", null, cancellationToken);

    public Task<PurchaseReturnResultDto> ReversePurchaseReturnAsync(Guid returnId, ReversePurchaseReturnRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PurchaseReturnResultDto>(HttpMethod.Post, $"api/purchase-returns/{returnId}/reverse", request, cancellationToken);

    public Task<CashStatusDto> GetCashStatusAsync(CancellationToken cancellationToken = default) =>
        SendAsync<CashStatusDto>(HttpMethod.Get, "api/cash/status", null, cancellationToken);

    public Task<CashStatusDto> OpenCashSessionAsync(OpenCashSessionRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CashStatusDto>(HttpMethod.Post, "api/cash/open", request, cancellationToken);

    public Task<CashStatusDto> CloseCashSessionAsync(CloseCashSessionRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CashStatusDto>(HttpMethod.Post, "api/cash/close", request, cancellationToken);

    public Task<ExpenseDto> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ExpenseDto>(HttpMethod.Post, "api/expenses", request, cancellationToken);

    public Task<ExpenseDto> ReverseExpenseAsync(Guid expenseId, ReverseExpenseRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ExpenseDto>(HttpMethod.Post, $"api/expenses/{expenseId}/reverse", request, cancellationToken);

    public Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default) =>
        SendAsync<DashboardDto>(HttpMethod.Get, "api/reports/dashboard", null, cancellationToken);

    public Task<ReportOverviewDto> GetReportAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default) =>
        SendAsync<ReportOverviewDto>(
            HttpMethod.Get,
            $"api/reports/overview?from={fromDate:yyyy-MM-dd}&to={toDate:yyyy-MM-dd}",
            null,
            cancellationToken);

    public Task<StockReportDto> GetStockReportAsync(CancellationToken cancellationToken = default) =>
        SendAsync<StockReportDto>(HttpMethod.Get, "api/reports/stock", null, cancellationToken);

    public Task<SlowMovingStockReportDto> GetSlowMovingStockReportAsync(int days = 90, CancellationToken cancellationToken = default) =>
        SendAsync<SlowMovingStockReportDto>(HttpMethod.Get, $"api/reports/slow-moving?days={days}", null, cancellationToken);

    public Task<InventoryBatchReportDto> GetExpiryReportAsync(int withinDays = 30, CancellationToken cancellationToken = default) =>
        SendAsync<InventoryBatchReportDto>(HttpMethod.Get, $"api/reports/expiry?withinDays={withinDays}", null, cancellationToken);

    public Task<PartyStatementDto> GetCustomerStatementAsync(Guid customerId, DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default) =>
        SendAsync<PartyStatementDto>(HttpMethod.Get, $"api/reports/customers/{customerId}/statement?from={fromDate:yyyy-MM-dd}&to={toDate:yyyy-MM-dd}", null, cancellationToken);

    public Task<PartyStatementDto> GetSupplierStatementAsync(Guid supplierId, DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default) =>
        SendAsync<PartyStatementDto>(HttpMethod.Get, $"api/reports/suppliers/{supplierId}/statement?from={fromDate:yyyy-MM-dd}&to={toDate:yyyy-MM-dd}", null, cancellationToken);

    public Task<EndOfDayReportDto> GetEndOfDayReportAsync(DateOnly businessDate, CancellationToken cancellationToken = default) =>
        SendAsync<EndOfDayReportDto>(HttpMethod.Get, $"api/reports/end-of-day?date={businessDate:yyyy-MM-dd}", null, cancellationToken);

    public Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<AccountDto>>(HttpMethod.Get, "api/finance/accounts", null, cancellationToken);

    public Task<AccountDto> SaveAccountAsync(SaveAccountRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AccountDto>(HttpMethod.Post, "api/finance/accounts", request, cancellationToken);

    public Task<IReadOnlyList<FiscalPeriodDto>> GetFiscalPeriodsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<FiscalPeriodDto>>(HttpMethod.Get, "api/finance/fiscal-periods", null, cancellationToken);

    public Task<FiscalPeriodDto> SaveFiscalPeriodAsync(SaveFiscalPeriodRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<FiscalPeriodDto>(HttpMethod.Post, "api/finance/fiscal-periods", request, cancellationToken);

    public Task<FiscalPeriodDto> CloseFiscalPeriodAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<FiscalPeriodDto>(HttpMethod.Post, $"api/finance/fiscal-periods/{id}/close", null, cancellationToken);

    public Task<FiscalPeriodDto> ReopenFiscalPeriodAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<FiscalPeriodDto>(HttpMethod.Post, $"api/finance/fiscal-periods/{id}/reopen", null, cancellationToken);

    public async Task<IReadOnlyList<DeviceRegistrationDto>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        var devices = await SendAsync<IReadOnlyList<DeviceRegistrationDto>>(HttpMethod.Get, "api/devices", null, cancellationToken);
        var current = DeviceIdentity.CurrentDeviceRegistrationId;
        if (current is null || devices.All(item => item.Id != current || !item.IsActive))
        {
            var local = devices.FirstOrDefault(item =>
                item.IsActive
                && string.Equals(item.DeviceCode, DeviceIdentity.MachineDeviceCode(), StringComparison.OrdinalIgnoreCase));
            if (local is not null)
            {
                DeviceIdentity.SetCurrent(local.Id);
            }
            else if (current is not null)
            {
                DeviceIdentity.Clear();
            }
        }

        return devices;
    }

    public async Task<DeviceRegistrationDto> RegisterDeviceAsync(RegisterDeviceRequest request, CancellationToken cancellationToken = default)
    {
        var device = await SendAsync<DeviceRegistrationDto>(HttpMethod.Post, "api/devices", request, cancellationToken);
        DeviceIdentity.SetCurrent(device.Id);
        return device;
    }

    public async Task<DeviceRegistrationDto> RevokeDeviceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var device = await SendAsync<DeviceRegistrationDto>(HttpMethod.Post, $"api/devices/{id}/revoke", null, cancellationToken);
        if (DeviceIdentity.CurrentDeviceRegistrationId == id)
        {
            DeviceIdentity.Clear();
        }

        return device;
    }

    public Task<IReadOnlyList<NotificationLogDto>> GetNotificationsAsync(int limit = 100, bool unreadOnly = false, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<NotificationLogDto>>(HttpMethod.Get, $"api/notifications?limit={limit}&unreadOnly={(unreadOnly ? "true" : "false")}", null, cancellationToken);

    public Task<NotificationLogDto> CreateNotificationAsync(CreateNotificationRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<NotificationLogDto>(HttpMethod.Post, "api/notifications", request, cancellationToken);

    public Task<NotificationLogDto> MarkNotificationReadAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendAsync<NotificationLogDto>(HttpMethod.Post, $"api/notifications/{id}/read", null, cancellationToken);

    public Task<IReadOnlyList<LocalizedResourceDto>> GetActiveLocalizedResourcesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<LocalizedResourceDto>>(HttpMethod.Get, "api/localization/overrides", null, cancellationToken);

    public Task<IReadOnlyList<LocalizedResourceDto>> GetLocalizedResourcesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<LocalizedResourceDto>>(HttpMethod.Get, "api/localization/resources", null, cancellationToken);

    public Task<LocalizedResourceDto> SaveLocalizedResourceAsync(SaveLocalizedResourceRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<LocalizedResourceDto>(HttpMethod.Post, "api/localization/resources", request, cancellationToken);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await SendWithRetryAsync(method, path, body, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await BuildExceptionAsync(response, cancellationToken);
        }

        try
        {
            var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
            return result ?? throw new PosApiException("invalid_response", (int)response.StatusCode, "The API returned an empty response.");
        }
        catch (JsonException exception)
        {
            throw new PosApiException("invalid_response", (int)response.StatusCode, exception.Message, exception);
        }
    }

    private async Task SendNoContentAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var response = await SendWithRetryAsync(method, path, body, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await BuildExceptionAsync(response, cancellationToken);
        }
    }

    /// <summary>
    /// Builds one stable idempotency key per logical command and reuses it for every
    /// transport retry. An explicit user retry is a new logical command and therefore a new key.
    /// </summary>
    private async Task<HttpResponseMessage> SendWithRetryAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        var payload = body is null ? null : JsonSerializer.Serialize(body, JsonOptions);
        string? idempotencyKey = IsMutating(method) ? Guid.NewGuid().ToString("N") : null;
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(method, path);
            if (payload is not null)
            {
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
            }

            if (idempotencyKey is not null)
            {
                request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
            }

            if (DeviceIdentity.CurrentDeviceRegistrationId is { } deviceRegistrationId)
            {
                request.Headers.TryAddWithoutValidation("X-Device-Registration-Id", deviceRegistrationId.ToString("D"));
            }

            try
            {
                return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested && attempt < MaxTransportAttempts)
            {
                await DelayBeforeRetryAsync(attempt, cancellationToken);
                _ = exception;
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new PosApiException("api_timeout", 0, "The local API did not respond in time.", exception);
            }
            catch (HttpRequestException exception) when (attempt < MaxTransportAttempts)
            {
                await DelayBeforeRetryAsync(attempt, cancellationToken);
                _ = exception;
            }
            catch (HttpRequestException exception)
            {
                throw new PosApiException("api_unreachable", 0, exception.Message, exception);
            }
        }
    }

    private async Task DelayBeforeRetryAsync(int attempt, CancellationToken cancellationToken)
    {
        var delay = TimeSpan.FromMilliseconds(_retryDelay.TotalMilliseconds * attempt);
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken);
        }
    }

    private static bool IsMutating(HttpMethod method) =>
        method == HttpMethod.Post || method == HttpMethod.Put || method == HttpMethod.Patch || method == HttpMethod.Delete;

    private static async Task<PosApiException> BuildExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var statusCode = (int)response.StatusCode;
        string? code = null;
        string? detail = null;
        try
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(text))
            {
                using var document = JsonDocument.Parse(text);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (document.RootElement.TryGetProperty("code", out var codeElement) && codeElement.ValueKind == JsonValueKind.String)
                    {
                        code = codeElement.GetString();
                    }

                    if (document.RootElement.TryGetProperty("detail", out var detailElement) && detailElement.ValueKind == JsonValueKind.String)
                    {
                        detail = detailElement.GetString();
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Non-JSON error bodies still map to a generic HTTP error code.
        }

        code ??= statusCode switch
        {
            400 => "invalid_request",
            404 => "not_found",
            409 => "conflict",
            >= 500 => "server_error",
            _ => "http_error"
        };
        detail ??= response.ReasonPhrase;
        return new PosApiException(code, statusCode, detail);
    }
}
