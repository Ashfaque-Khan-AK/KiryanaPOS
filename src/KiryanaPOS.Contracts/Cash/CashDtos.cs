namespace KiryanaPOS.Contracts.Cash;

public sealed record CashTransactionDto(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    string TransactionType,
    string Direction,
    long AmountPaisa,
    string? Description,
    string? SourceDocumentNumber);

public sealed record ExpenseCategoryDto(Guid Id, string Code, string Name);

public sealed record ExpenseDto(
    Guid Id,
    string DocumentNumber,
    DateTimeOffset ExpenseDateUtc,
    string CategoryName,
    string PaymentMethodName,
    string Description,
    string? PayeeName,
    long AmountPaisa,
    string Status,
    Guid? ReversalOfExpenseId = null);

public sealed record CashStatusDto(
    bool IsOpen,
    Guid? SessionId,
    string? DocumentNumber,
    DateTimeOffset? OpenedAtUtc,
    long OpeningFloatPaisa,
    long ExpectedCashPaisa,
    string RegisterName,
    IReadOnlyList<CashTransactionDto> Transactions,
    IReadOnlyList<ExpenseCategoryDto> ExpenseCategories,
    IReadOnlyList<ExpenseDto> RecentExpenses);

public sealed record OpenCashSessionRequest(long OpeningFloatPaisa, string? Notes);

public sealed record CloseCashSessionRequest(long CountedCashPaisa, string? Notes);

public sealed record CreateExpenseRequest(
    Guid ExpenseCategoryId,
    Guid PaymentMethodId,
    long AmountPaisa,
    string Description,
    string? PayeeName,
    string? ReferenceNumber,
    DateTimeOffset? ExpenseDateUtc = null,
    Guid? DeviceRegistrationId = null);

public sealed record ReverseExpenseRequest(string? Reason = null);
