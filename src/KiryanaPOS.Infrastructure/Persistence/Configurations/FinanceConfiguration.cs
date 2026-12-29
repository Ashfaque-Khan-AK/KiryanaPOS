using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Purchasing;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Domain.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class FinanceConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<Account>(e =>
        {
            e.ToTable("Accounts");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 128);
            e.Enum(x => x.AccountType, 16);
            e.Enum(x => x.NormalBalance, 8);
            e.Property(x => x.IsControlAccount).HasDefaultValue(false);
            e.Property(x => x.IsSystemAccount).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.OptionalText(x => x.Description, 512);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.ParentAccountId });
            e.HasIndex(x => new { x.StoreId, x.AccountType });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Account), x => x.ParentAccountId);
        });

        b.Entity<FiscalPeriod>(e =>
        {
            e.ToTable("FiscalPeriods", t =>
            {
                t.HasCheckConstraint("CK_FiscalPeriods_DateRange", "\"EndDate\" >= \"StartDate\"");
                t.HasCheckConstraint("CK_FiscalPeriods_ClosedState",
                    "(\"Status\" = 'Open' AND \"ClosedAtUtc\" IS NULL) OR (\"Status\" = 'Closed' AND \"ClosedAtUtc\" IS NOT NULL)");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.Name, 64);
            e.Enum(x => x.Status, 16);
            e.HasIndex(x => new { x.StoreId, x.Name }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.Status, x.StartDate, x.EndDate });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(User), x => x.ClosedByUserId);
        });

        b.Entity<PaymentMethod>(e =>
        {
            e.ToTable("PaymentMethods");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 64);
            e.Enum(x => x.Kind, 24);
            e.Property(x => x.IsCashDrawer).HasDefaultValue(false);
            e.Property(x => x.RequiresReference).HasDefaultValue(false);
            e.Property(x => x.IsSystemMethod).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.Property(x => x.SortOrder).HasDefaultValue(0);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => x.AccountId);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Account), x => x.AccountId);
        });

        b.Entity<Payment>(e =>
        {
            e.ToTable("Payments", t =>
            {
                t.HasCheckConstraint("CK_Payments_AmountPositive", "\"AmountPaisa\" > 0");
                t.HasCheckConstraint("CK_Payments_TenderedAtLeastAmount",
                    "\"TenderedAmountPaisa\" IS NULL OR \"TenderedAmountPaisa\" >= \"AmountPaisa\"");
                t.HasCheckConstraint("CK_Payments_PurposeDirection",
                    "(\"Purpose\" IN ('SaleReceipt','CustomerReceipt','SupplierRefund') AND \"Direction\" = 'MoneyIn') OR (\"Purpose\" IN ('SaleRefund','CustomerRefund','SupplierPayment') AND \"Direction\" = 'MoneyOut')");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.Enum(x => x.Purpose, 24);
            e.Enum(x => x.Direction, 8);
            e.OptionalText(x => x.ReferenceNumber, 64);
            e.OptionalText(x => x.Notes, 1000);
            e.Enum(x => x.Status, 16);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.PaidAtUtc });
            e.HasIndex(x => new { x.PaymentMethodId, x.PaidAtUtc });
            e.HasIndex(x => x.CashSessionId);
            e.HasIndex(x => new { x.CustomerId, x.PaidAtUtc });
            e.HasIndex(x => new { x.SupplierId, x.PaidAtUtc });
            e.HasIndex(x => x.SaleId);
            e.HasIndex(x => x.SaleReturnId);
            e.HasIndex(x => x.PurchaseId);
            e.HasIndex(x => x.PurchaseReturnId);
            e.HasIndex(x => x.ReversalOfPaymentId).IsUnique().HasFilter("\"ReversalOfPaymentId\" IS NOT NULL")
                .HasDatabaseName("UX_Payments_ReversalOfPaymentId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(PaymentMethod), x => x.PaymentMethodId);
            e.HasFk(typeof(CashSession), x => x.CashSessionId);
            e.HasFk(typeof(Customer), x => x.CustomerId);
            e.HasFk(typeof(Supplier), x => x.SupplierId);
            e.HasFk(typeof(Sale), x => x.SaleId);
            e.HasFk(typeof(SaleReturn), x => x.SaleReturnId);
            e.HasFk(typeof(Purchase), x => x.PurchaseId);
            e.HasFk(typeof(PurchaseReturn), x => x.PurchaseReturnId);
            e.HasFk(typeof(Payment), x => x.ReversalOfPaymentId);
        });

        b.Entity<CashRegister>(e =>
        {
            e.ToTable("CashRegisters");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 16);
            e.Text(x => x.Name, 64);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.BranchId, x.Code }).IsUnique();
            e.HasIndex(x => x.DeviceRegistrationId);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
        });

        b.Entity<CashSession>(e =>
        {
            e.ToTable("CashSessions", t =>
            {
                t.HasCheckConstraint("CK_CashSessions_OpeningFloatNonNegative", "\"OpeningFloatPaisa\" >= 0");
                t.HasCheckConstraint("CK_CashSessions_NonNegativeAmounts",
                    "(\"ExpectedCashPaisa\" IS NULL OR \"ExpectedCashPaisa\" >= 0) AND (\"CountedCashPaisa\" IS NULL OR \"CountedCashPaisa\" >= 0)");
                t.HasCheckConstraint("CK_CashSessions_ClosedState",
                    "(\"Status\" = 'Open' AND \"ClosedAtUtc\" IS NULL AND \"ClosedByUserId\" IS NULL AND \"ExpectedCashPaisa\" IS NULL AND \"CountedCashPaisa\" IS NULL AND \"DifferencePaisa\" IS NULL) OR (\"Status\" = 'Closed' AND \"ClosedAtUtc\" IS NOT NULL AND \"ClosedByUserId\" IS NOT NULL AND \"ExpectedCashPaisa\" IS NOT NULL AND \"CountedCashPaisa\" IS NOT NULL AND \"DifferencePaisa\" IS NOT NULL)");
                t.HasCheckConstraint("CK_CashSessions_DifferenceFormula",
                    "\"DifferencePaisa\" IS NULL OR \"DifferencePaisa\" = \"CountedCashPaisa\" - \"ExpectedCashPaisa\"");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => x.CashRegisterId).IsUnique().HasFilter("\"Status\" = 'Open'")
                .HasDatabaseName("UX_CashSessions_OneOpenSessionPerRegister");
            e.HasIndex(x => new { x.BranchId, x.Status });
            e.HasIndex(x => new { x.OpenedByUserId, x.OpenedAtUtc });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(CashRegister), x => x.CashRegisterId);
            e.HasFk(typeof(User), x => x.OpenedByUserId);
            e.HasFk(typeof(User), x => x.ClosedByUserId);
        });

        b.Entity<CashTransaction>(e =>
        {
            e.ToTable("CashTransactions", t =>
                t.HasCheckConstraint("CK_CashTransactions_AmountPositive", "\"AmountPaisa\" > 0"));
            e.HasKey(x => x.Id);
            e.Enum(x => x.TransactionType, 24);
            e.Enum(x => x.Direction, 8);
            e.NullableEnum(x => x.SourceDocumentType, 32);
            e.OptionalText(x => x.SourceDocumentNumber, 40);
            e.OptionalText(x => x.Description, 512);
            e.HasIndex(x => new { x.CashSessionId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.CashRegisterId, x.OccurredAtUtc });
            e.HasIndex(x => x.PaymentId);
            e.HasIndex(x => x.ExpenseId);
            e.HasIndex(x => new { x.SourceDocumentType, x.SourceDocumentId });
            e.HasIndex(x => x.ReversalOfCashTransactionId).IsUnique().HasFilter("\"ReversalOfCashTransactionId\" IS NOT NULL")
                .HasDatabaseName("UX_CashTransactions_ReversalOfCashTransactionId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(CashRegister), x => x.CashRegisterId);
            e.HasFk(typeof(CashSession), x => x.CashSessionId);
            e.HasFk(typeof(Payment), x => x.PaymentId);
            e.HasFk(typeof(Expense), x => x.ExpenseId);
            e.HasFk(typeof(CashTransaction), x => x.ReversalOfCashTransactionId);
            e.HasFk(typeof(User), x => x.CreatedByUserId);
        });

        b.Entity<ExpenseCategory>(e =>
        {
            e.ToTable("ExpenseCategories");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 128);
            e.OptionalText(x => x.Description, 512);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => x.ExpenseAccountId);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Account), x => x.ExpenseAccountId);
        });

        b.Entity<Expense>(e =>
        {
            e.ToTable("Expenses", t =>
                t.HasCheckConstraint("CK_Expenses_AmountPositive", "\"AmountPaisa\" > 0"));
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.OptionalText(x => x.PayeeName, 160);
            e.OptionalText(x => x.ReferenceNumber, 64);
            e.Text(x => x.Description, 512);
            e.Enum(x => x.Status, 16);
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.ExpenseDateUtc });
            e.HasIndex(x => new { x.ExpenseCategoryId, x.ExpenseDateUtc });
            e.HasIndex(x => x.PaymentMethodId);
            e.HasIndex(x => x.CashSessionId);
            e.HasIndex(x => x.ReversalOfExpenseId).IsUnique().HasFilter("\"ReversalOfExpenseId\" IS NOT NULL")
                .HasDatabaseName("UX_Expenses_ReversalOfExpenseId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(ExpenseCategory), x => x.ExpenseCategoryId);
            e.HasFk(typeof(PaymentMethod), x => x.PaymentMethodId);
            e.HasFk(typeof(CashSession), x => x.CashSessionId);
            e.HasFk(typeof(Expense), x => x.ReversalOfExpenseId);
        });

        b.Entity<JournalEntry>(e =>
        {
            e.ToTable("JournalEntries", t =>
            {
                t.HasCheckConstraint("CK_JournalEntries_Balanced",
                    "\"TotalDebitPaisa\" = \"TotalCreditPaisa\" AND \"TotalDebitPaisa\" > 0");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.DocumentNumber, 40);
            e.Text(x => x.Description, 512);
            e.Enum(x => x.SourceDocumentType, 32);
            e.OptionalText(x => x.SourceDocumentNumber, 40);
            e.Enum(x => x.Status, 16);
            e.Text(x => x.CurrencyCode, 3).HasDefaultValue("PKR");
            e.HasIndex(x => new { x.BranchId, x.DocumentNumber }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.PostingDate });
            e.HasIndex(x => new { x.SourceDocumentType, x.SourceDocumentId });
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.FiscalPeriodId);
            e.HasIndex(x => x.ReversalOfJournalEntryId).IsUnique().HasFilter("\"ReversalOfJournalEntryId\" IS NOT NULL")
                .HasDatabaseName("UX_JournalEntries_ReversalOfJournalEntryId");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(FiscalPeriod), x => x.FiscalPeriodId);
            e.HasFk(typeof(JournalEntry), x => x.ReversalOfJournalEntryId);
            e.HasFk(typeof(User), x => x.PostedByUserId);
        });

        b.Entity<JournalLine>(e =>
        {
            e.ToTable("JournalLines", t =>
                t.HasCheckConstraint("CK_JournalLines_SingleDirection",
                    "((\"DebitPaisa\" > 0 AND \"CreditPaisa\" = 0) OR (\"DebitPaisa\" = 0 AND \"CreditPaisa\" > 0))"));
            e.HasKey(x => x.Id);
            e.OptionalText(x => x.Description, 512);
            e.HasIndex(x => new { x.JournalEntryId, x.LineNumber }).IsUnique();
            e.HasIndex(x => x.AccountId);
            e.HasIndex(x => x.CustomerId);
            e.HasIndex(x => x.SupplierId);
            e.HasFk(typeof(JournalEntry), x => x.JournalEntryId);
            e.HasFk(typeof(Account), x => x.AccountId);
            e.HasFk(typeof(Customer), x => x.CustomerId);
            e.HasFk(typeof(Supplier), x => x.SupplierId);
        });
    }
}
