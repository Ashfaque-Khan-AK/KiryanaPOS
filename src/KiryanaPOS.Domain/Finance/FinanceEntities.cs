using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.Finance;

/// <summary>Chart-of-accounts node. System/control accounts are protected from deletion.</summary>
public sealed class Account : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public Guid? ParentAccountId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public NormalBalance NormalBalance { get; set; }
    public bool IsControlAccount { get; set; }
    public bool IsSystemAccount { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
}

/// <summary>Accounting period. Journal entries may only be posted into an Open period.</summary>
public sealed class FiscalPeriod : Entity
{
    public Guid StoreId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public FiscalPeriodStatus Status { get; set; } = FiscalPeriodStatus.Open;
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }
}

/// <summary>A tender type and the ledger account cleared by that tender.</summary>
public sealed class PaymentMethod : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public PaymentMethodKind Kind { get; set; } = PaymentMethodKind.Cash;
    public Guid AccountId { get; set; }
    public bool IsCashDrawer { get; set; }
    public bool RequiresReference { get; set; }
    public bool IsSystemMethod { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// Unified money-movement record for customer/supplier receipts, refunds and on-account payments.
/// Sale/purchase tender rows link their document id; collections on account use the party id.
/// Cash-drawer methods also create a linked CashTransaction.
/// </summary>
public sealed class Payment : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public PaymentPurpose Purpose { get; set; }
    public PaymentDirection Direction { get; set; }
    public Guid PaymentMethodId { get; set; }
    public long AmountPaisa { get; set; }

    /// <summary>For cash tenders: amount handed over before change. Null when not applicable.</summary>
    public long? TenderedAmountPaisa { get; set; }

    public DateTimeOffset PaidAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? CashSessionId { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? SupplierId { get; set; }
    public Guid? SaleId { get; set; }
    public Guid? SaleReturnId { get; set; }
    public Guid? PurchaseId { get; set; }
    public Guid? PurchaseReturnId { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Posted;
    public Guid? ReversalOfPaymentId { get; set; }
}

public sealed class CashRegister : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? DeviceRegistrationId { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A cashier's drawer session. Expected cash = opening float + cash in - cash out.</summary>
public sealed class CashSession : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid CashRegisterId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid OpenedByUserId { get; set; }
    public DateTimeOffset OpenedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public long OpeningFloatPaisa { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public long? ExpectedCashPaisa { get; set; }
    public long? CountedCashPaisa { get; set; }
    public long? DifferencePaisa { get; set; }
    public CashSessionStatus Status { get; set; } = CashSessionStatus.Open;
    public string? Notes { get; set; }
}

/// <summary>Immutable cash-drawer movement. Only cash-method Payments and cash Expenses create rows.</summary>
public sealed class CashTransaction : Entity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid CashRegisterId { get; set; }
    public Guid CashSessionId { get; set; }
    public CashTransactionType TransactionType { get; set; }
    public CashFlowDirection Direction { get; set; }
    public long AmountPaisa { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DocumentType? SourceDocumentType { get; set; }
    public Guid? SourceDocumentId { get; set; }
    public string? SourceDocumentNumber { get; set; }
    public Guid? PaymentId { get; set; }
    public Guid? ExpenseId { get; set; }
    public string? Description { get; set; }
    public Guid? ReversalOfCashTransactionId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? CreatedByUserId { get; set; }
}

public sealed class ExpenseCategory : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid ExpenseAccountId { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A paid operating expense. Posting creates a balanced journal entry and, for cash, a CashTransaction.</summary>
public sealed class Expense : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public Guid ExpenseCategoryId { get; set; }
    public Guid PaymentMethodId { get; set; }
    public Guid? CashSessionId { get; set; }
    public DateTimeOffset ExpenseDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? PayeeName { get; set; }
    public string? ReferenceNumber { get; set; }
    public string Description { get; set; } = string.Empty;
    public long AmountPaisa { get; set; }
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Posted;
    public Guid? ReversalOfExpenseId { get; set; }
}

/// <summary>
/// Balanced double-entry journal header. TotalDebitPaisa must equal TotalCreditPaisa and both
/// must be positive. Posted entries are never edited; corrections create a reversal entry.
/// </summary>
public sealed class JournalEntry : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public DateTimeOffset EntryDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateOnly PostingDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public DocumentType SourceDocumentType { get; set; }
    public Guid? SourceDocumentId { get; set; }
    public string? SourceDocumentNumber { get; set; }
    public JournalEntryStatus Status { get; set; } = JournalEntryStatus.Posted;
    public Guid? ReversalOfJournalEntryId { get; set; }
    public long TotalDebitPaisa { get; set; }
    public long TotalCreditPaisa { get; set; }
    public string CurrencyCode { get; set; } = "PKR";
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? PostedByUserId { get; set; }
}

/// <summary>Immutable journal line. Exactly one of DebitPaisa or CreditPaisa is positive.</summary>
public sealed class JournalLine : Entity
{
    public Guid JournalEntryId { get; set; }
    public int LineNumber { get; set; }
    public Guid AccountId { get; set; }
    public long DebitPaisa { get; set; }
    public long CreditPaisa { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? SupplierId { get; set; }
    public string? Description { get; set; }
}
