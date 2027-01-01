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

namespace KiryanaPOS.Application.Abstractions;

public interface IStoreSetupService
{
    Task EnsureSeededAsync(CancellationToken cancellationToken = default);
}

public interface ICatalogService
{
    Task<BootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken = default);

    Task<SaveProductResultDto> SaveProductAsync(SaveProductRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductUnitAdminDto>> GetProductUnitsAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductBarcodeLookupDto> FindProductByBarcodeAsync(string barcode, CancellationToken cancellationToken = default);

    Task<ProductUnitAdminDto> SaveProductUnitAsync(Guid productId, SaveProductUnitRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductBarcodeDto>> GetProductBarcodesAsync(Guid productId, Guid productUnitId, CancellationToken cancellationToken = default);

    Task<ProductBarcodeDto> SaveProductBarcodeAsync(Guid productId, SaveProductBarcodeRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductPriceDto>> GetProductPricesAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductPriceDto> SaveProductPriceAsync(Guid productId, SaveProductPriceRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductImageDto>> GetProductImagesAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductImageDto> SaveProductImageAsync(Guid productId, SaveProductImageRequest request, CancellationToken cancellationToken = default);

    Task<ProductImageContentDto> GetProductImageContentAsync(Guid productId, Guid imageId, CancellationToken cancellationToken = default);

    Task<ProductImageDto> SetPrimaryProductImageAsync(Guid productId, Guid imageId, CancellationToken cancellationToken = default);

    Task DeleteProductImageAsync(Guid productId, Guid imageId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EntityTranslationDto>> GetCategoryTranslationsAsync(Guid categoryId, CancellationToken cancellationToken = default);

    Task<EntityTranslationDto> SaveCategoryTranslationAsync(Guid categoryId, SaveEntityTranslationRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EntityTranslationDto>> GetPaymentMethodTranslationsAsync(Guid paymentMethodId, CancellationToken cancellationToken = default);

    Task<EntityTranslationDto> SavePaymentMethodTranslationAsync(Guid paymentMethodId, SaveEntityTranslationRequest request, CancellationToken cancellationToken = default);
}

public interface IInventoryService
{
    Task<IReadOnlyList<StockMovementDto>> GetMovementsAsync(Guid? productId, CancellationToken cancellationToken = default);
    Task<StockAdjustmentResultDto> CreateAdjustmentAsync(CreateStockAdjustmentRequest request, CancellationToken cancellationToken = default);
    Task<StockCountResultDto> ReconcileCountAsync(CreateStockCountRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockTransferDto>> GetTransfersAsync(CancellationToken cancellationToken = default);
    Task<StockTransferResultDto> CreateTransferAsync(CreateStockTransferRequest request, CancellationToken cancellationToken = default);
    Task<StockTransferResultDto> DispatchTransferAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StockTransferResultDto> CancelTransferAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StockTransferResultDto> ReceiveTransferAsync(Guid id, CancellationToken cancellationToken = default);

    Task<StockTransferResultDto> ReceiveTransferPartialAsync(Guid id, ReceiveStockTransferRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BranchOptionDto>> GetTransferBranchesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductBatchDto>> GetBatchesAsync(Guid? productId, bool includeEmpty = true, CancellationToken cancellationToken = default);
    Task<InventoryBatchReportDto> GetBatchReportAsync(int withinDays = 30, CancellationToken cancellationToken = default);
}

public interface IPartyService
{
    Task<IReadOnlyList<PaymentListItemDto>> GetPaymentsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken = default);

    Task<CustomerDto> SaveCustomerAsync(SavePartyRequest request, CancellationToken cancellationToken = default);

    Task<PartyPaymentResultDto> ReceiveCustomerPaymentAsync(PartyPaymentRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken cancellationToken = default);

    Task<SupplierDto> SaveSupplierAsync(SavePartyRequest request, CancellationToken cancellationToken = default);

    Task<PartyPaymentResultDto> PaySupplierAsync(PartyPaymentRequest request, CancellationToken cancellationToken = default);

    Task<PartyPaymentReversalResultDto> ReversePaymentAsync(Guid paymentId, ReversePaymentRequest request, CancellationToken cancellationToken = default);
}

public interface ISalesService
{
    Task<IReadOnlyList<SaleListItemDto>> GetSalesAsync(CancellationToken cancellationToken = default);

    Task<SaleDetailDto> GetSaleAsync(Guid id, CancellationToken cancellationToken = default);

    Task<SaleDetailDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HeldSaleListItemDto>> GetHeldSalesAsync(CancellationToken cancellationToken = default);

    Task<HeldSaleDetailDto> HoldSaleAsync(CreateHeldSaleRequest request, CancellationToken cancellationToken = default);

    Task<HeldSaleDetailDto> ResumeHeldSaleAsync(Guid id, CancellationToken cancellationToken = default);

    Task VoidHeldSaleAsync(Guid id, CancellationToken cancellationToken = default);

    Task<SaleReturnResultDto> CreateSaleReturnAsync(CreateSaleReturnRequest request, CancellationToken cancellationToken = default);

    Task<SaleReturnResultDto> ReverseSaleAsync(Guid id, ReverseSaleRequest request, CancellationToken cancellationToken = default);
}

public interface IPurchasingService
{
    Task<IReadOnlyList<PurchaseListItemDto>> GetPurchasesAsync(CancellationToken cancellationToken = default);

    Task<PurchaseDetailDto> GetPurchaseAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseDetailDto> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default);

    Task<PurchaseReturnResultDto> CreatePurchaseReturnAsync(CreatePurchaseReturnRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PurchaseReturnListItemDto>> GetPurchaseReturnsAsync(CancellationToken cancellationToken = default);

    Task<PurchaseReturnResultDto> ReversePurchaseReturnAsync(Guid id, ReversePurchaseReturnRequest request, CancellationToken cancellationToken = default);
}

public interface ICashService
{
    Task<CashStatusDto> GetCashStatusAsync(CancellationToken cancellationToken = default);

    Task<CashStatusDto> OpenSessionAsync(OpenCashSessionRequest request, CancellationToken cancellationToken = default);

    Task<CashStatusDto> CloseSessionAsync(CloseCashSessionRequest request, CancellationToken cancellationToken = default);

    Task<ExpenseDto> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default);

    Task<ExpenseDto> ReverseExpenseAsync(Guid id, ReverseExpenseRequest request, CancellationToken cancellationToken = default);
}

public interface IReportService
{
    Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default);

    Task<ReportOverviewDto> GetReportAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default);

    Task<StockReportDto> GetStockReportAsync(CancellationToken cancellationToken = default);

    Task<SlowMovingStockReportDto> GetSlowMovingStockReportAsync(int days = 90, CancellationToken cancellationToken = default);

    Task<PartyStatementDto> GetCustomerStatementAsync(Guid customerId, DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default);

    Task<PartyStatementDto> GetSupplierStatementAsync(Guid supplierId, DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default);

    Task<EndOfDayReportDto> GetEndOfDayReportAsync(DateOnly businessDate, CancellationToken cancellationToken = default);
}

public interface IFinanceAdminService
{
    Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken cancellationToken = default);

    Task<AccountDto> SaveAccountAsync(SaveAccountRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FiscalPeriodDto>> GetFiscalPeriodsAsync(CancellationToken cancellationToken = default);

    Task<FiscalPeriodDto> SaveFiscalPeriodAsync(SaveFiscalPeriodRequest request, CancellationToken cancellationToken = default);

    Task<FiscalPeriodDto> CloseFiscalPeriodAsync(Guid id, CancellationToken cancellationToken = default);

    Task<FiscalPeriodDto> ReopenFiscalPeriodAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface ISystemManagementService
{
    Task<IReadOnlyList<DeviceRegistrationDto>> GetDevicesAsync(CancellationToken cancellationToken = default);

    Task<DeviceRegistrationDto> RegisterDeviceAsync(RegisterDeviceRequest request, CancellationToken cancellationToken = default);

    Task<DeviceRegistrationDto> RevokeDeviceAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationLogDto>> GetNotificationsAsync(int limit = 100, bool unreadOnly = false, CancellationToken cancellationToken = default);

    Task<NotificationLogDto> CreateNotificationAsync(CreateNotificationRequest request, CancellationToken cancellationToken = default);

    Task<NotificationLogDto> MarkNotificationReadAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LocalizedResourceDto>> GetLocalizedResourcesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LocalizedResourceDto>> GetActiveLocalizedResourcesAsync(CancellationToken cancellationToken = default);

    Task<LocalizedResourceDto> SaveLocalizedResourceAsync(SaveLocalizedResourceRequest request, CancellationToken cancellationToken = default);
}

public interface IPrintService
{
    Task<IReadOnlyList<ReceiptTemplateDto>> GetTemplatesAsync(CancellationToken cancellationToken = default);

    Task<ReceiptTemplateDto> SaveTemplateAsync(SaveReceiptTemplateRequest request, CancellationToken cancellationToken = default);

    Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PrintJobDto> CreatePrintJobAsync(CreatePrintJobRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PrintJobDto>> GetPrintJobsAsync(Guid? documentId = null, string? status = null, int limit = 100, CancellationToken cancellationToken = default);

    Task<PrintJobDto> UpdatePrintJobStatusAsync(Guid id, UpdatePrintJobStatusRequest request, CancellationToken cancellationToken = default);
}

public interface IBackupService
{
    Task<IReadOnlyList<BackupHistoryDto>> GetBackupsAsync(CancellationToken cancellationToken = default);

    Task<BackupHistoryDto> CreateBackupAsync(CancellationToken cancellationToken = default);

    Task<BackupPolicyDto> GetBackupPolicyAsync(CancellationToken cancellationToken = default);

    Task<BackupHistoryDto?> CreateScheduledBackupIfDueAsync(CancellationToken cancellationToken = default);

    Task<BackupRestoreResultDto> RestoreBackupAsync(Guid backupId, CancellationToken cancellationToken = default);
}
