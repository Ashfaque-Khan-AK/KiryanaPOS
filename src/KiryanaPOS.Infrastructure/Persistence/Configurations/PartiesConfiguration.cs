using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Parties;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class PartiesConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<Customer>(e =>
        {
            e.ToTable("Customers", t =>
            {
                t.HasCheckConstraint("CK_Customers_CreditLimitNonNegative", "\"CreditLimitPaisa\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 160);
            e.OptionalText(x => x.FatherName, 160);
            e.OptionalText(x => x.Phone, 32);
            e.OptionalText(x => x.AlternatePhone, 32);
            e.OptionalText(x => x.Email, 256);
            e.OptionalText(x => x.Cnic, 20);
            e.OptionalText(x => x.AddressLine1, 256);
            e.OptionalText(x => x.AddressLine2, 256);
            e.OptionalText(x => x.City, 100);
            e.OptionalText(x => x.Area, 100);
            e.Property(x => x.CreditLimitPaisa).HasDefaultValue(0L);
            e.Property(x => x.BalancePaisa).HasDefaultValue(0L);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.Phone });
            e.HasIndex(x => new { x.StoreId, x.Name });
            e.HasIndex(x => new { x.StoreId, x.IsActive, x.IsDeleted });
            e.HasFk(typeof(Store), x => x.StoreId);
        });

        b.Entity<CustomerLedgerEntry>(e =>
        {
            e.ToTable("CustomerLedgerEntries", t =>
            {
                t.HasCheckConstraint("CK_CustomerLedgerEntries_SingleDirection",
                    "((\"DebitPaisa\" > 0 AND \"CreditPaisa\" = 0) OR (\"DebitPaisa\" = 0 AND \"CreditPaisa\" > 0))");
            });
            e.HasKey(x => x.Id);
            e.Enum(x => x.EntryType);
            e.NullableEnum(x => x.DocumentType);
            e.OptionalText(x => x.DocumentNumber, 40);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.CustomerId, x.EntryDateUtc });
            e.HasIndex(x => new { x.CustomerId, x.Id });
            e.HasIndex(x => new { x.StoreId, x.EntryDateUtc });
            e.HasIndex(x => x.PaymentId);
            e.HasIndex(x => x.JournalEntryId);
            e.HasIndex(x => new { x.DocumentType, x.DocumentId });
            e.HasIndex(x => x.ReversalOfEntryId).IsUnique().HasFilter("\"ReversalOfEntryId\" IS NOT NULL")
                .HasDatabaseName("UX_CustomerLedgerEntries_ReversalOfEntryId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Customer), x => x.CustomerId);
            e.HasFk(typeof(Payment), x => x.PaymentId);
            e.HasFk(typeof(JournalEntry), x => x.JournalEntryId);
            e.HasFk(typeof(CustomerLedgerEntry), x => x.ReversalOfEntryId);
            e.HasFk(typeof(User), x => x.CreatedByUserId);
        });

        b.Entity<Supplier>(e =>
        {
            e.ToTable("Suppliers", t =>
            {
                t.HasCheckConstraint("CK_Suppliers_CreditLimitNonNegative", "\"CreditLimitPaisa\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 160);
            e.OptionalText(x => x.ContactPerson, 128);
            e.OptionalText(x => x.Phone, 32);
            e.OptionalText(x => x.AlternatePhone, 32);
            e.OptionalText(x => x.Email, 256);
            e.OptionalText(x => x.Ntn, 20);
            e.OptionalText(x => x.AddressLine1, 256);
            e.OptionalText(x => x.AddressLine2, 256);
            e.OptionalText(x => x.City, 100);
            e.Property(x => x.CreditLimitPaisa).HasDefaultValue(0L);
            e.Property(x => x.BalancePaisa).HasDefaultValue(0L);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.Phone });
            e.HasIndex(x => new { x.StoreId, x.Name });
            e.HasIndex(x => new { x.StoreId, x.IsActive, x.IsDeleted });
            e.HasFk(typeof(Store), x => x.StoreId);
        });

        b.Entity<SupplierLedgerEntry>(e =>
        {
            e.ToTable("SupplierLedgerEntries", t =>
            {
                t.HasCheckConstraint("CK_SupplierLedgerEntries_SingleDirection",
                    "((\"DebitPaisa\" > 0 AND \"CreditPaisa\" = 0) OR (\"DebitPaisa\" = 0 AND \"CreditPaisa\" > 0))");
            });
            e.HasKey(x => x.Id);
            e.Enum(x => x.EntryType);
            e.NullableEnum(x => x.DocumentType);
            e.OptionalText(x => x.DocumentNumber, 40);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.SupplierId, x.EntryDateUtc });
            e.HasIndex(x => new { x.SupplierId, x.Id });
            e.HasIndex(x => new { x.StoreId, x.EntryDateUtc });
            e.HasIndex(x => x.PaymentId);
            e.HasIndex(x => x.JournalEntryId);
            e.HasIndex(x => new { x.DocumentType, x.DocumentId });
            e.HasIndex(x => x.ReversalOfEntryId).IsUnique().HasFilter("\"ReversalOfEntryId\" IS NOT NULL")
                .HasDatabaseName("UX_SupplierLedgerEntries_ReversalOfEntryId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Supplier), x => x.SupplierId);
            e.HasFk(typeof(Payment), x => x.PaymentId);
            e.HasFk(typeof(JournalEntry), x => x.JournalEntryId);
            e.HasFk(typeof(SupplierLedgerEntry), x => x.ReversalOfEntryId);
            e.HasFk(typeof(User), x => x.CreatedByUserId);
        });
    }
}
