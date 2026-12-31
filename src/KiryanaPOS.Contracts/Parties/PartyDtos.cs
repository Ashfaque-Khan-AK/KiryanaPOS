namespace KiryanaPOS.Contracts.Parties;

public sealed record CustomerDto(
    Guid Id,
    string Code,
    string Name,
    string? Phone,
    string? Address,
    long CreditLimitPaisa,
    long BalancePaisa,
    bool IsActive);

public sealed record SupplierDto(
    Guid Id,
    string Code,
    string Name,
    string? Phone,
    string? Address,
    long CreditLimitPaisa,
    long BalancePaisa,
    bool IsActive);

public sealed record SavePartyRequest(
    Guid? Id,
    string? Code,
    string Name,
    string? Phone,
    string? Address,
    long CreditLimitPaisa,
    bool IsActive);

public sealed record PartyPaymentRequest(
    Guid PartyId,
    Guid PaymentMethodId,
    long AmountPaisa,
    string? ReferenceNumber,
    string? Notes);

public sealed record PartyPaymentResultDto(
    Guid PaymentId,
    string DocumentNumber,
    long AmountPaisa,
    long NewPartyBalancePaisa,
    DateTimeOffset PaidAtUtc);

public sealed record ReversePaymentRequest(
    string? ReferenceNumber = null,
    string? Notes = null);

public sealed record PartyPaymentReversalResultDto(
    Guid ReversalPaymentId,
    string DocumentNumber,
    Guid OriginalPaymentId,
    string OriginalDocumentNumber,
    long AmountPaisa,
    long NewPartyBalancePaisa,
    DateTimeOffset ReversedAtUtc);

public sealed record PaymentListItemDto(
    Guid Id,
    string DocumentNumber,
    Guid? PartyId,
    string Purpose,
    string Direction,
    string PartyName,
    string MethodName,
    long AmountPaisa,
    string? ReferenceNumber,
    DateTimeOffset PaidAtUtc,
    string Status,
    bool IsReversal);
