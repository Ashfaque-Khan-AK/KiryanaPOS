using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Parties;

namespace KiryanaPOS.Contracts.Setup;

public sealed record StoreOverviewDto(
    Guid StoreId,
    string StoreCode,
    string StoreName,
    Guid BranchId,
    string BranchCode,
    string BranchName,
    string OperatorName,
    string CurrencyCode,
    string TimeZoneId,
    string BusinessDate,
    OpenCashSessionDto? OpenCashSession);

public sealed record OpenCashSessionDto(
    Guid Id,
    string DocumentNumber,
    DateTimeOffset OpenedAtUtc,
    long OpeningFloatPaisa,
    long ExpectedCashPaisa);

public sealed record BootstrapDto(
    StoreOverviewDto Store,
    IReadOnlyList<UnitDto> Units,
    IReadOnlyList<CategoryDto> Categories,
    IReadOnlyList<PaymentMethodDto> PaymentMethods,
    IReadOnlyList<CustomerDto> Customers,
    IReadOnlyList<SupplierDto> Suppliers);
