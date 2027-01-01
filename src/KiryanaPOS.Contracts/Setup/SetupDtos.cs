using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Parties;

namespace KiryanaPOS.Contracts.Setup;

public sealed record BackupHistoryDto(
    Guid Id,
    string BackupType,
    string FileName,
    string RelativePath,
    long SizeBytes,
    string Sha256,
    string Status,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? Error,
    bool IsEncrypted = false);

public sealed record BackupPolicyDto(
    bool ScheduleEnabled,
    int ScheduleIntervalMinutes,
    int RetentionDays,
    int RetentionCount,
    bool EncryptionEnabled);

public sealed record BackupRestoreResultDto(
    bool Restored,
    string FileName,
    BackupHistoryDto PreRestoreBackup,
    DateTimeOffset RestoredAtUtc);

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
    OpenCashSessionDto? OpenCashSession,
    string DefaultLanguageCode = "en");

public sealed record OpenCashSessionDto(
    Guid Id,
    string DocumentNumber,
    DateTimeOffset OpenedAtUtc,
    long OpeningFloatPaisa,
    long ExpectedCashPaisa);

public sealed record AuthSetupStatusDto(bool IsOwnerSetupRequired);

public sealed record OwnerSetupRequest(string UserName, string FullName, string Password);

public sealed record LoginRequest(string UserName, string Password, string? DeviceName = null);

public sealed record LoginResultDto(string AccessToken, DateTimeOffset ExpiresAtUtc, Guid UserId, string UserName, string FullName, string Role);

public sealed record AuthenticatedUserDto(Guid UserId, string UserName, string FullName, string Role, IReadOnlyList<string> Permissions);

public sealed record CreateCashierRequest(string UserName, string FullName, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ResetCashierPasswordRequest(string NewPassword);

public sealed record CashierPermissionRequest(IReadOnlyList<string> GrantedPermissions, int? MaximumDiscountPercent = null);

public sealed record ManagedUserDto(Guid UserId, string UserName, string FullName, bool IsActive, string Role,
    IReadOnlyList<string> GrantedPermissions, int MaximumDiscountPercent = 0);

public sealed record PermissionDto(string Code, string Name, string Module);

public sealed record BootstrapDto(
    StoreOverviewDto Store,
    IReadOnlyList<UnitDto> Units,
    IReadOnlyList<CategoryDto> Categories,
    IReadOnlyList<PaymentMethodDto> PaymentMethods,
    IReadOnlyList<CustomerDto> Customers,
    IReadOnlyList<SupplierDto> Suppliers,
    IReadOnlyList<CatalogLabelDto>? Brands = null);

public sealed record StoreSettingsDto(
    string StoreName,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? Province,
    string? Phone,
    string? Email,
    string DefaultLanguageCode,
    string ReceiptHeader,
    string ReceiptFooter);

public sealed record SaveStoreSettingsRequest(
    string StoreName,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? Province,
    string? Phone,
    string? Email,
    string DefaultLanguageCode,
    string ReceiptHeader,
    string ReceiptFooter);

public sealed record SaveCatalogLabelRequest(Guid? Id, string Code, string Name, string? Description, bool IsActive = true);
public sealed record CatalogLabelDto(Guid Id, string Code, string Name, string? Description, bool IsActive);
