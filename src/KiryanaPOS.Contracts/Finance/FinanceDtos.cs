namespace KiryanaPOS.Contracts.Finance;

public sealed record AccountDto(
    Guid Id,
    string Code,
    string Name,
    string AccountType,
    string NormalBalance,
    Guid? ParentAccountId,
    bool IsControlAccount,
    bool IsSystemAccount,
    bool IsActive,
    string? Description);

public sealed record SaveAccountRequest(
    Guid? Id,
    string Code,
    string Name,
    string AccountType,
    string NormalBalance,
    Guid? ParentAccountId = null,
    string? Description = null,
    bool IsActive = true);

public sealed record FiscalPeriodDto(
    Guid Id,
    string Name,
    string StartDate,
    string EndDate,
    string Status,
    DateTimeOffset? ClosedAtUtc,
    Guid? ClosedByUserId);

public sealed record SaveFiscalPeriodRequest(
    Guid? Id,
    string Name,
    string StartDate,
    string EndDate);
