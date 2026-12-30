using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;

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
}

public interface IPartyService
{
    Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken = default);

    Task<CustomerDto> SaveCustomerAsync(SavePartyRequest request, CancellationToken cancellationToken = default);

    Task<PartyPaymentResultDto> ReceiveCustomerPaymentAsync(PartyPaymentRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken cancellationToken = default);

    Task<SupplierDto> SaveSupplierAsync(SavePartyRequest request, CancellationToken cancellationToken = default);

    Task<PartyPaymentResultDto> PaySupplierAsync(PartyPaymentRequest request, CancellationToken cancellationToken = default);
}

public interface ISalesService
{
    Task<IReadOnlyList<SaleListItemDto>> GetSalesAsync(CancellationToken cancellationToken = default);

    Task<SaleDetailDto> GetSaleAsync(Guid id, CancellationToken cancellationToken = default);

    Task<SaleDetailDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken = default);

    Task<SaleReturnResultDto> CreateSaleReturnAsync(CreateSaleReturnRequest request, CancellationToken cancellationToken = default);
}

public interface IPurchasingService
{
    Task<IReadOnlyList<PurchaseListItemDto>> GetPurchasesAsync(CancellationToken cancellationToken = default);

    Task<PurchaseDetailDto> GetPurchaseAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PurchaseDetailDto> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default);
}

public interface ICashService
{
    Task<CashStatusDto> GetCashStatusAsync(CancellationToken cancellationToken = default);

    Task<CashStatusDto> OpenSessionAsync(OpenCashSessionRequest request, CancellationToken cancellationToken = default);

    Task<CashStatusDto> CloseSessionAsync(CloseCashSessionRequest request, CancellationToken cancellationToken = default);

    Task<ExpenseDto> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default);
}

public interface IReportService
{
    Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default);

    Task<ReportOverviewDto> GetReportAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default);
}
