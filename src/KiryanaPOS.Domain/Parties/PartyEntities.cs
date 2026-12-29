using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.Parties;

/// <summary>
/// A retail customer. BalancePaisa is a concurrency-protected projection of the ledger:
/// positive = customer owes the store (Udhar); negative = customer has advance/credit.
/// </summary>
public sealed class Customer : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? FatherName { get; set; }
    public string? Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Email { get; set; }
    public string? Cnic { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? Area { get; set; }
    public long CreditLimitPaisa { get; set; }
    public long BalancePaisa { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
}

/// <summary>
/// Append-only customer subledger. Debit increases what the customer owes; credit decreases it.
/// Entries are never updated or deleted: mistakes are corrected with a Reversal entry.
/// </summary>
public sealed class CustomerLedgerEntry : Entity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid CustomerId { get; set; }
    public DateTimeOffset EntryDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public CustomerLedgerEntryType EntryType { get; set; }
    public long DebitPaisa { get; set; }
    public long CreditPaisa { get; set; }
    public long BalanceAfterPaisa { get; set; }
    public DocumentType? DocumentType { get; set; }
    public Guid? DocumentId { get; set; }
    public string? DocumentNumber { get; set; }
    public Guid? PaymentId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Notes { get; set; }
    public Guid? ReversalOfEntryId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? CreatedByUserId { get; set; }
}

/// <summary>
/// A supplier or wholesaler. BalancePaisa is a projection of the supplier ledger:
/// positive = the store owes the supplier; negative = supplier advance/credit with the store.
/// </summary>
public sealed class Supplier : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Email { get; set; }
    public string? Ntn { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public long CreditLimitPaisa { get; set; }
    public long BalancePaisa { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
}

/// <summary>
/// Append-only supplier subledger. Credit increases the payable; debit decreases it.
/// </summary>
public sealed class SupplierLedgerEntry : Entity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid SupplierId { get; set; }
    public DateTimeOffset EntryDateUtc { get; set; } = DateTimeOffset.UtcNow;
    public SupplierLedgerEntryType EntryType { get; set; }
    public long DebitPaisa { get; set; }
    public long CreditPaisa { get; set; }
    public long BalanceAfterPaisa { get; set; }
    public DocumentType? DocumentType { get; set; }
    public Guid? DocumentId { get; set; }
    public string? DocumentNumber { get; set; }
    public Guid? PaymentId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Notes { get; set; }
    public Guid? ReversalOfEntryId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? CreatedByUserId { get; set; }
}
