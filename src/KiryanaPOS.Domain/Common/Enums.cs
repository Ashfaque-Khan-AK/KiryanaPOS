namespace KiryanaPOS.Domain.Common;

// Enumerations are persisted as readable strings by the Infrastructure layer.
// Adding a value is safe; renaming a persisted value requires a data migration.

public enum TextDirection { Ltr, Rtl }

public enum UnitDimension { Count, Mass, Volume, Length, Other }

public enum BarcodeType { Ean13, UpcA, Code128, Itf14, Internal, Other }

public enum PriceType { Retail, Wholesale, MinimumSale, PurchaseReference }

public enum DocumentType
{
    Sale,
    SaleReturn,
    Purchase,
    PurchaseReturn,
    StockAdjustment,
    StockCount,
    StockTransfer,
    Payment,
    Expense,
    JournalEntry,
    CashSession
}

public enum StockMovementType
{
    Opening,
    Purchase,
    Sale,
    SaleReturn,
    PurchaseReturn,
    AdjustmentIncrease,
    AdjustmentDecrease,
    Damage,
    Expiry,
    TransferOut,
    TransferIn,
    StockCountGain,
    StockCountLoss,
    PurchaseReturnReversal,
    TransferCancelled
}

public enum AdjustmentType { Opening, Increase, Decrease, Damage, Expiry, Correction }

public enum AdjustmentStatus { Draft, Posted, Cancelled, Reversed }

public enum StockCountStatus { Draft, Counting, Posted, Cancelled }

public enum TransferStatus { Draft, InTransit, Received, Cancelled, Partial }

public enum SaleStatus { Posted, Reversed }

public enum PurchaseStatus { Posted, Reversed }

public enum ReturnStatus { Posted, Reversed }

public enum HeldSaleStatus { Held, Resumed, Voided, Completed }

public enum PaymentMethodKind { Cash, Card, BankTransfer, MobileWallet, Other }

public enum PaymentDirection { MoneyIn, MoneyOut }

public enum PaymentPurpose
{
    SaleReceipt,
    SaleRefund,
    CustomerReceipt,
    CustomerRefund,
    SupplierPayment,
    SupplierRefund
}

public enum PaymentStatus { Posted, Reversed }

public enum CustomerLedgerEntryType
{
    OpeningBalance,
    CreditSale,
    PaymentReceived,
    SalesReturn,
    RefundPaid,
    Adjustment,
    Reversal
}

public enum SupplierLedgerEntryType
{
    OpeningBalance,
    CreditPurchase,
    PaymentMade,
    PurchaseReturn,
    RefundReceived,
    Adjustment,
    Reversal
}

public enum AccountType { Asset, Liability, Equity, Income, Expense }

public enum NormalBalance { Debit, Credit }

public enum FiscalPeriodStatus { Open, Closed }

public enum CashSessionStatus { Open, Closed }

public enum CashTransactionType
{
    OpeningFloat,
    SaleReceipt,
    SaleRefund,
    CustomerReceipt,
    CustomerRefund,
    SupplierPayment,
    SupplierRefund,
    ExpensePayment,
    ExpenseReversal,
    PayIn,
    PayOut,
    Other
}

public enum CashFlowDirection { In, Out }

public enum ExpenseStatus { Posted, Reversed }

public enum JournalEntryStatus { Posted, Reversed }

public enum SequenceResetPolicy { Never, Yearly, Monthly, Daily }

public enum NotificationChannel { InApp, Email, Sms }

public enum NotificationStatus { Pending, Sent, Failed, Read }

public enum BackupType { Manual, Scheduled, PreMigration, PreRestore }

public enum BackupStatus { Started, Completed, Failed, Verified }

public enum SyncOperation { Upsert, Delete }

public enum SyncQueueStatus { Pending, Processing, Synced, Failed, Conflict }

public enum SyncDirection { Upload, Download }

public enum SyncRunStatus { Succeeded, Failed, Partial }

public enum SyncConflictResolution { Unresolved, LocalWins, RemoteWins, Merged, Manual }

public enum DeviceType { Desktop, Mobile, Printer }

public enum PrintJobStatus { Pending, Printing, Printed, Failed, Cancelled }

public enum ReceiptDocumentType { SaleReceipt, SaleReturnReceipt, PurchaseReceipt, PaymentReceipt }

public enum IdempotencyStatus { InProgress, Completed, Failed }
