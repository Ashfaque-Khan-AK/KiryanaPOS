# KiryanaPOS Entity Relationship Diagrams

The ERDs are split by module for readability. **Every one of the 66 tables in `DATABASE.md` appears below**; only key attributes are shown to keep diagrams legible. Types are SQLite storage affinities: `TEXT` covers strings, GUIDs, enums, dates and 64-char hashes; `INTEGER` covers booleans, ints, longs, money (paisa), quantities (milli), cost (micro-paisa), tax basis points and UTC ticks. `Id` is a UUIDv7 GUID unless noted.

Common audit attributes on `AuditableEntity`/`SoftDeletableEntity` tables (`CreatedAtUtc`, `CreatedByUserId`, `UpdatedAtUtc`, `UpdatedByUserId`, `RowVersion`, and for soft-delete `IsDeleted`, `DeletedAtUtc`, `DeletedByUserId`) are omitted from the ERDs for brevity.

## 1. Core, identity and localization (14 tables)

```mermaid
erDiagram
    Languages {
        TEXT Code PK
        TEXT Name
        TEXT NativeName
        TEXT Direction
    }
    Stores {
        TEXT Id PK
        TEXT Code UK
        TEXT Name
        TEXT CurrencyCode
        TEXT DefaultLanguageCode FK
    }
    Branches {
        TEXT Id PK
        TEXT StoreId FK
        TEXT Code
        TEXT Name
        INTEGER IsHeadOffice
    }
    LocalizedResources {
        TEXT Id PK
        TEXT StoreId FK
        TEXT LanguageCode FK
        TEXT ResourceNamespace
        TEXT ResourceKey
        TEXT Value
    }
    ReceiptTemplates {
        TEXT Id PK
        TEXT StoreId FK
        TEXT LanguageCode FK
        TEXT Code
        TEXT DocumentType
        INTEGER IsDefault
    }
    Users {
        TEXT Id PK
        TEXT StoreId FK
        TEXT HomeBranchId FK
        TEXT NormalizedUserName
        TEXT PasswordHash
        TEXT PinHash
    }
    Roles {
        TEXT Id PK
        TEXT StoreId FK
        TEXT NormalizedName
    }
    Permissions {
        TEXT Id PK
        TEXT Code UK
        TEXT Module
    }
    UserRoles {
        TEXT Id PK
        TEXT UserId FK
        TEXT RoleId FK
    }
    RolePermissions {
        TEXT Id PK
        TEXT RoleId FK
        TEXT PermissionId FK
    }
    UserPermissionOverrides {
        TEXT Id PK
        TEXT UserId FK
        TEXT PermissionId FK
        INTEGER IsGranted
        TEXT ChangedByUserId FK
        INTEGER ChangedAtUtc
    }
    UserSessions {
        TEXT Id PK
        TEXT UserId FK
        TEXT BranchId FK
        TEXT DeviceRegistrationId FK
        TEXT RefreshTokenHash UK
        TEXT TokenFamilyId
    }
    AuditLogs {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT UserId FK
        TEXT EntityType
        TEXT EntityId
    }
    AppSettings {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT SettingKey
    }

    Languages ||--o{ Stores : "default language"
    Languages ||--o{ LocalizedResources : "translates"
    Languages ||--o{ ReceiptTemplates : "localizes"
    Stores ||--o{ Branches : "has"
    Stores ||--o{ LocalizedResources : "overrides"
    Stores ||--o{ ReceiptTemplates : "configures"
    Stores ||--o{ Users : "employs"
    Stores ||--o{ Roles : "defines"
    Stores ||--o{ AppSettings : "configures"
    Branches |o--o{ Users : "home branch"
    Branches |o--o{ UserSessions : "session branch"
    Users ||--o{ UserRoles : "assigned"
    Roles ||--o{ UserRoles : "granted"
    Roles ||--o{ RolePermissions : "has"
    Permissions ||--o{ RolePermissions : "included in"
    Users ||--o{ UserSessions : "logs in"
    Stores |o--o{ AuditLogs : "records"
    Users |o--o{ AuditLogs : "acts"
    DeviceRegistrations |o--o{ UserSessions : "from device"
```

## 2. Catalog, products and pricing (10 tables)

```mermaid
erDiagram
    Categories {
        TEXT Id PK
        TEXT StoreId FK
        TEXT ParentCategoryId FK
        TEXT Code
        TEXT Name
    }
    Brands {
        TEXT Id PK
        TEXT StoreId FK
        TEXT Code
        TEXT Name
    }
    Units {
        TEXT Id PK
        TEXT Code UK
        TEXT Dimension
    }
    Products {
        TEXT Id PK
        TEXT StoreId FK
        TEXT CategoryId FK
        TEXT BrandId FK
        TEXT BaseUnitId FK
        TEXT Sku
        TEXT Name
        INTEGER TaxRateBasisPoints
    }
    ProductTranslations {
        TEXT Id PK
        TEXT ProductId FK
        TEXT LanguageCode FK
        TEXT Name
    }
    ProductUnits {
        TEXT Id PK
        TEXT ProductId FK
        TEXT UnitId FK
        INTEGER ConversionNumerator
        INTEGER ConversionDenominator
        INTEGER IsBaseUnit
    }
    ProductBarcodes {
        TEXT Id PK
        TEXT ProductId FK
        TEXT ProductUnitId FK
        TEXT Barcode UK
        INTEGER IsPrimary
    }
    ProductPrices {
        TEXT Id PK
        TEXT ProductId FK
        TEXT ProductUnitId FK
        TEXT PriceType
        INTEGER AmountPaisa
    }
    ProductImages {
        TEXT Id PK
        TEXT ProductId FK
        TEXT RelativePath
        TEXT Sha256
        INTEGER IsPrimary
    }
    ProductBatches {
        TEXT Id PK
        TEXT BranchId FK
        TEXT ProductId FK
        TEXT BatchNumber
        TEXT ExpiryDate
        INTEGER RemainingQuantityMilli
    }

    Stores ||--o{ Categories : "scopes"
    Stores ||--o{ Brands : "scopes"
    Stores ||--o{ Products : "sells"
    Categories ||--o{ Categories : "parent of"
    Categories |o--o{ Products : "classifies"
    Brands |o--o{ Products : "brands"
    Units ||--o{ Products : "base unit"
    Products ||--o{ ProductTranslations : "translated"
    Languages ||--o{ ProductTranslations : "language"
    Products ||--o{ ProductUnits : "has"
    Units ||--o{ ProductUnits : "measured by"
    ProductUnits ||--o{ ProductBarcodes : "scanned as"
    ProductUnits ||--o{ ProductPrices : "priced by"
    Products ||--o{ ProductImages : "illustrated by"
    Branches ||--o{ ProductBatches : "stocks batch"
    Products ||--o{ ProductBatches : "batched as"
```

## 3. Inventory (8 tables)

```mermaid
erDiagram
    StockBalances {
        TEXT Id PK
        TEXT BranchId FK
        TEXT ProductId FK
        INTEGER QuantityMilli
        INTEGER AverageCostMicroPaisa
        INTEGER RowVersion
    }
    StockMovements {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT ProductId FK
        TEXT ProductBatchId FK
        TEXT MovementType
        INTEGER QuantityInMilli
        INTEGER QuantityOutMilli
        INTEGER TotalCostPaisa
        TEXT ReversalOfMovementId FK
    }
    StockAdjustments {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DocumentNumber
        TEXT AdjustmentType
        TEXT Status
        TEXT ReversalOfAdjustmentId FK
    }
    StockAdjustmentItems {
        TEXT Id PK
        TEXT StockAdjustmentId FK
        TEXT ProductId FK
        INTEGER QuantityMilli
        INTEGER TotalCostPaisa
    }
    StockCounts {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DocumentNumber
        TEXT Status
        TEXT StockAdjustmentId FK
    }
    StockCountItems {
        TEXT Id PK
        TEXT StockCountId FK
        TEXT ProductId FK
        INTEGER SystemQuantityMilli
        INTEGER CountedQuantityMilli
        INTEGER VarianceQuantityMilli
    }
    StockTransfers {
        TEXT Id PK
        TEXT StoreId FK
        TEXT FromBranchId FK
        TEXT ToBranchId FK
        TEXT DocumentNumber
        TEXT Status
    }
    StockTransferItems {
        TEXT Id PK
        TEXT StockTransferId FK
        TEXT ProductId FK
        INTEGER QuantityMilli
        INTEGER UnitCostMicroPaisa
    }

    Branches ||--o{ StockBalances : "holds"
    Products ||--o{ StockBalances : "valued in"
    Branches ||--o{ StockMovements : "logs"
    Products ||--o{ StockMovements : "moves"
    ProductBatches |o--o{ StockMovements : "batch"
    StockMovements |o--o| StockMovements : "reversed by"
    StockAdjustments ||--|{ StockAdjustmentItems : "has"
    Products ||--o{ StockAdjustmentItems : "adjusted"
    StockAdjustments |o--o| StockAdjustments : "reversed by"
    StockCounts ||--|{ StockCountItems : "has"
    StockCounts ||--o| StockAdjustments : "posts variance"
    Products ||--o{ StockCountItems : "counted"
    StockTransfers ||--|{ StockTransferItems : "has"
    Branches ||--o{ StockTransfers : "from"
    Branches ||--o{ StockTransfers : "to"
    Products ||--o{ StockTransferItems : "transferred"
```

`StockBalances` has no financial FK to `StockMovements` at database level; they are kept consistent transactionally. `StockMovements.SourceDocumentType`/`SourceDocumentId`/`SourceLineId` reference the originating document polymorphically.

## 4. Sales (6 tables)

```mermaid
erDiagram
    Sales {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT CustomerId FK
        TEXT CashSessionId FK
        TEXT DocumentNumber
        TEXT Status
        INTEGER GrandTotalPaisa
        INTEGER PaidTotalPaisa
        INTEGER AdvanceAppliedPaisa
        INTEGER CreditPaisa
        INTEGER CostOfGoodsSoldPaisa
    }
    SaleItems {
        TEXT Id PK
        TEXT SaleId FK
        TEXT ProductId FK
        TEXT ProductUnitId FK
        INTEGER LineNumber
        INTEGER BaseQuantityMilli
        INTEGER LineTotalPaisa
        INTEGER CostOfGoodsSoldPaisa
    }
    SaleReturns {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT OriginalSaleId FK
        TEXT CustomerId FK
        TEXT DocumentNumber
        TEXT Status
        INTEGER GrandTotalPaisa
        INTEGER RefundedPaisa
        INTEGER CreditPaisa
        TEXT ReversalOfSaleReturnId FK
    }
    SaleReturnItems {
        TEXT Id PK
        TEXT SaleReturnId FK
        TEXT SaleItemId FK
        TEXT ProductId FK
        INTEGER QuantityMilli
        INTEGER LineTotalPaisa
        INTEGER RestockInventory
    }
    HeldSales {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT CustomerId FK
        TEXT HoldNumber
        TEXT Status
        INTEGER GrandTotalPaisa
    }
    HeldSaleItems {
        TEXT Id PK
        TEXT HeldSaleId FK
        TEXT ProductId FK
        INTEGER QuantityMilli
        INTEGER LineTotalPaisa
    }

    Stores ||--o{ Sales : "records"
    Branches ||--o{ Sales : "sells from"
    Customers |o--o{ Sales : "buys on credit"
    Users ||--o{ Sales : "sold by"
    CashSessions |o--o{ Sales : "cash session"
    Sales ||--|{ SaleItems : "has"
    Products ||--o{ SaleItems : "sold as"
    Sales ||--o{ SaleReturns : "returned by"
    Customers |o--o{ SaleReturns : "credited"
    SaleReturns ||--|{ SaleReturnItems : "has"
    SaleItems ||--o{ SaleReturnItems : "returned line"
    SaleReturns |o--o| SaleReturns : "reversed by"
    Stores ||--o{ HeldSales : "parks"
    Branches ||--o{ HeldSales : "held at"
    Customers |o--o{ HeldSales : "for"
    HeldSales ||--|{ HeldSaleItems : "contains"
    Products ||--o{ HeldSaleItems : "reserved"
```

`Sales` and `SaleReturns` are linked to their journal entries by `JournalEntries.SourceDocumentType` + `SourceDocumentId`, not by an FK column on the sale header. There is deliberately no hard FK from `SaleReturns.OriginalSaleId` back to the same row's `ReversalOfSaleReturnId`; reversal documents reference the return they reverse.

## 5. Purchasing (4 tables)

```mermaid
erDiagram
    Purchases {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT SupplierId FK
        TEXT DocumentNumber
        TEXT SupplierInvoiceNumber
        TEXT Status
        INTEGER GrandTotalPaisa
        INTEGER PaidTotalPaisa
        INTEGER AdvanceAppliedPaisa
        INTEGER CreditPaisa
    }
    PurchaseItems {
        TEXT Id PK
        TEXT PurchaseId FK
        TEXT ProductId FK
        TEXT ProductUnitId FK
        INTEGER BaseQuantityMilli
        INTEGER BaseUnitCostMicroPaisa
        INTEGER LineTotalPaisa
    }
    PurchaseReturns {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT OriginalPurchaseId FK
        TEXT SupplierId FK
        TEXT DocumentNumber
        INTEGER GrandTotalPaisa
        INTEGER RefundReceivedPaisa
        INTEGER CreditPaisa
        INTEGER InventoryValueRemovedPaisa
        INTEGER PurchasePriceVariancePaisa
        TEXT ReversalOfPurchaseReturnId FK
    }
    PurchaseReturnItems {
        TEXT Id PK
        TEXT PurchaseReturnId FK
        TEXT PurchaseItemId FK
        TEXT ProductId FK
        INTEGER BaseQuantityMilli
        INTEGER InventoryValueRemovedPaisa
    }

    Stores ||--o{ Purchases : "records"
    Branches ||--o{ Purchases : "receives at"
    Suppliers ||--o{ Purchases : "supplies"
    Purchases ||--|{ PurchaseItems : "has"
    Products ||--o{ PurchaseItems : "purchased as"
    Purchases ||--o{ PurchaseReturns : "returned by"
    Suppliers ||--o{ PurchaseReturns : "debited"
    PurchaseReturns ||--|{ PurchaseReturnItems : "has"
    PurchaseItems ||--o{ PurchaseReturnItems : "returned line"
    PurchaseReturns |o--o| PurchaseReturns : "reversed by"
```

## 6. Parties, payments, cash and accounting (15 tables)

```mermaid
erDiagram
    Customers {
        TEXT Id PK
        TEXT StoreId FK
        TEXT Code
        TEXT Name
        INTEGER CreditLimitPaisa
        INTEGER BalancePaisa
    }
    CustomerLedgerEntries {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT CustomerId FK
        TEXT EntryType
        INTEGER DebitPaisa
        INTEGER CreditPaisa
        INTEGER BalanceAfterPaisa
        TEXT PaymentId FK
        TEXT JournalEntryId FK
        TEXT ReversalOfEntryId FK
    }
    Suppliers {
        TEXT Id PK
        TEXT StoreId FK
        TEXT Code
        TEXT Name
        INTEGER CreditLimitPaisa
        INTEGER BalancePaisa
    }
    SupplierLedgerEntries {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT SupplierId FK
        TEXT EntryType
        INTEGER DebitPaisa
        INTEGER CreditPaisa
        INTEGER BalanceAfterPaisa
        TEXT PaymentId FK
        TEXT JournalEntryId FK
        TEXT ReversalOfEntryId FK
    }
    Accounts {
        TEXT Id PK
        TEXT StoreId FK
        TEXT ParentAccountId FK
        TEXT Code
        TEXT AccountType
        TEXT NormalBalance
        INTEGER IsControlAccount
    }
    FiscalPeriods {
        TEXT Id PK
        TEXT StoreId FK
        TEXT Name
        TEXT StartDate
        TEXT EndDate
        TEXT Status
    }
    PaymentMethods {
        TEXT Id PK
        TEXT StoreId FK
        TEXT AccountId FK
        TEXT Code
        TEXT Kind
        INTEGER IsCashDrawer
    }
    Payments {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DocumentNumber
        TEXT Purpose
        TEXT Direction
        TEXT PaymentMethodId FK
        INTEGER AmountPaisa
        TEXT CashSessionId FK
        TEXT CustomerId FK
        TEXT SupplierId FK
        TEXT SaleId FK
        TEXT SaleReturnId FK
        TEXT PurchaseId FK
        TEXT PurchaseReturnId FK
        TEXT ReversalOfPaymentId FK
    }
    CashRegisters {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DeviceRegistrationId FK
        TEXT Code
    }
    CashSessions {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT CashRegisterId FK
        TEXT DocumentNumber
        INTEGER OpeningFloatPaisa
        INTEGER ExpectedCashPaisa
        INTEGER CountedCashPaisa
        INTEGER DifferencePaisa
        TEXT Status
    }
    CashTransactions {
        TEXT Id PK
        TEXT CashRegisterId FK
        TEXT CashSessionId FK
        TEXT TransactionType
        TEXT Direction
        INTEGER AmountPaisa
        TEXT PaymentId FK
        TEXT ExpenseId FK
        TEXT ReversalOfCashTransactionId FK
    }
    ExpenseCategories {
        TEXT Id PK
        TEXT StoreId FK
        TEXT ExpenseAccountId FK
        TEXT Code
    }
    Expenses {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT ExpenseCategoryId FK
        TEXT PaymentMethodId FK
        TEXT CashSessionId FK
        TEXT DocumentNumber
        INTEGER AmountPaisa
        TEXT ReversalOfExpenseId FK
    }
    JournalEntries {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT FiscalPeriodId FK
        TEXT DocumentNumber
        TEXT SourceDocumentType
        TEXT SourceDocumentId
        INTEGER TotalDebitPaisa
        INTEGER TotalCreditPaisa
        TEXT ReversalOfJournalEntryId FK
    }
    JournalLines {
        TEXT Id PK
        TEXT JournalEntryId FK
        TEXT AccountId FK
        TEXT CustomerId FK
        TEXT SupplierId FK
        INTEGER DebitPaisa
        INTEGER CreditPaisa
    }

    Stores ||--o{ Customers : "has"
    Stores ||--o{ Suppliers : "has"
    Customers ||--o{ CustomerLedgerEntries : "subledger"
    Suppliers ||--o{ SupplierLedgerEntries : "subledger"
    CustomerLedgerEntries |o--o| CustomerLedgerEntries : "reversed by"
    SupplierLedgerEntries |o--o| SupplierLedgerEntries : "reversed by"
    Payments |o--o{ CustomerLedgerEntries : "settles"
    Payments |o--o{ SupplierLedgerEntries : "settles"
    JournalEntries |o--o{ CustomerLedgerEntries : "posts"
    JournalEntries |o--o{ SupplierLedgerEntries : "posts"
    Stores ||--o{ Accounts : "charts"
    Accounts ||--o{ Accounts : "parent of"
    Stores ||--o{ FiscalPeriods : "closes"
    Stores ||--o{ PaymentMethods : "configures"
    Accounts ||--o{ PaymentMethods : "clears"
    Stores ||--o{ CashRegisters : "operates"
    Branches ||--o{ CashRegisters : "located at"
    CashRegisters ||--o{ CashSessions : "hosts"
    CashSessions ||--o{ CashTransactions : "records"
    CashSessions |o--o{ Payments : "cash attribution"
    CashSessions |o--o{ Expenses : "cash attribution"
    PaymentMethods ||--o{ Payments : "tender"
    PaymentMethods ||--o{ Expenses : "paid by"
    Stores ||--o{ Payments : "records"
    Branches ||--o{ Payments : "at"
    Customers |o--o{ Payments : "party"
    Suppliers |o--o{ Payments : "party"
    Payments |o--o| Payments : "reversed by"
    Payments |o--o| CashTransactions : "cash leg"
    CashTransactions |o--o| CashTransactions : "reversed by"
    Stores ||--o{ ExpenseCategories : "defines"
    Accounts ||--o{ ExpenseCategories : "expense account"
    ExpenseCategories ||--o{ Expenses : "classifies"
    Expenses |o--o| CashTransactions : "cash leg"
    Expenses |o--o| Expenses : "reversed by"
    Stores ||--o{ JournalEntries : "posts"
    FiscalPeriods ||--o{ JournalEntries : "contains"
    JournalEntries ||--|{ JournalLines : "has"
    Accounts ||--o{ JournalLines : "debited/credited"
    Customers |o--o{ JournalLines : "AR control tag"
    Suppliers |o--o{ JournalLines : "AP control tag"
    JournalEntries |o--o| JournalEntries : "reversed by"
```

`Payments` optionally references `Sales`, `SaleReturns`, `Purchases` and `PurchaseReturns` (shown as columns, relationships omitted to avoid crossing diagrams). `JournalEntries.SourceDocumentType`/`SourceDocumentId` similarly point polymorphically to any financial document. `JournalLines.CustomerId`/`SupplierId` tag only receivable/payable control lines and are used for reconciliation, not as an ownership relation.

## 7. System, printing, numbering and sync (9 tables)

```mermaid
erDiagram
    NotificationLogs {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT UserId FK
        TEXT Channel
        TEXT Status
    }
    BackupHistories {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BackupType
        TEXT FileName
        TEXT Sha256
        TEXT Status
    }
    SyncQueue {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DeviceRegistrationId FK
        TEXT EntityType
        TEXT EntityId
        INTEGER Version
        TEXT Status
    }
    SyncHistories {
        TEXT Id PK
        TEXT StoreId FK
        TEXT DeviceRegistrationId FK
        TEXT Direction
        TEXT Status
        INTEGER RecordsProcessed
        INTEGER ConflictCount
    }
    SyncConflicts {
        TEXT Id PK
        TEXT StoreId FK
        TEXT EntityType
        TEXT EntityId
        TEXT Resolution
    }
    DeviceRegistrations {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DeviceCode
        TEXT MachineFingerprintHash
        INTEGER IsTrusted
        INTEGER IsActive
    }
    PrintJobs {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DeviceRegistrationId FK
        TEXT ReceiptTemplateId FK
        TEXT LanguageCode FK
        TEXT DocumentType
        TEXT DocumentId
        TEXT Status
    }
    NumberSequences {
        TEXT Id PK
        TEXT StoreId FK
        TEXT BranchId FK
        TEXT DocumentType
        TEXT SeriesCode
        TEXT PeriodKey
        INTEGER NextNumber
        INTEGER RowVersion
    }
    IdempotencyKeys {
        TEXT Id PK
        TEXT StoreId FK
        TEXT IdempotencyKeyValue
        TEXT Operation
        TEXT Status
        TEXT ResourceId
    }

    Stores ||--o{ NotificationLogs : "notifies"
    Branches |o--o{ NotificationLogs : "branch"
    Users |o--o{ NotificationLogs : "recipient"
    Stores ||--o{ BackupHistories : "backs up"
    Stores ||--o{ SyncQueue : "outbox"
    Branches ||--o{ SyncQueue : "from branch"
    DeviceRegistrations |o--o{ SyncQueue : "from device"
    Stores ||--o{ SyncHistories : "sync runs"
    DeviceRegistrations |o--o{ SyncHistories : "device"
    Stores ||--o{ SyncConflicts : "raises"
    Stores ||--o{ DeviceRegistrations : "registers"
    Branches |o--o{ DeviceRegistrations : "assigned to"
    Stores ||--o{ PrintJobs : "prints"
    Branches ||--o{ PrintJobs : "at"
    DeviceRegistrations |o--o{ PrintJobs : "targets"
    ReceiptTemplates |o--o{ PrintJobs : "template"
    Languages ||--o{ PrintJobs : "language"
    Stores ||--o{ NumberSequences : "configures"
    Branches ||--o{ NumberSequences : "numbers"
    Stores ||--o{ IdempotencyKeys : "deduplicates"
```

`NumberSequences` has no FK to the documents it numbers; it is looked up by `(BranchId, DocumentType, SeriesCode, PeriodKey)`. `SyncQueue`, `SyncHistories` and `SyncConflicts` remain dormant for a future cloud-sync milestone. `BackupHistories`, `NotificationLogs`, `PrintJobs`, `DeviceRegistrations` and `ReceiptTemplates` are populated by implemented local workflows. Each backup also has a derived `<backup-file>.media` sidecar archive of product-image files outside SQLite; no schema column is required for that archive.

## 8. Cross-cutting notes

- **Polymorphic document links:** `StockMovements`, `CashTransactions`, `CustomerLedgerEntries`, `SupplierLedgerEntries`, `JournalEntries` and `PrintJobs` identify a source document by type + id (and often a copied document number). SQLite cannot enforce FKs on polymorphic pairs, so application posting code must always write consistent pairs inside the same transaction.
- **Snapshots vs FKs:** transaction lines carry both immutable descriptive snapshots (names, units, conversion factors, prices, cost, tax) and FKs to product/unit/batch rows for reporting. History uses snapshots, not live master text.
- **Soft-deleted masters:** FKs are restrictive so history keeps referencing soft-deleted products, customers, suppliers, etc. Filtered unique indexes that include `IsDeleted = 0` permit reuse only where explicitly designed (branch head office, default receipt templates).
- **Localized entity names:** `LocalizedResources` stores store-defined overrides and category/payment-method name translations under namespaces `CategoryName`/`PaymentMethodName` keyed by entity GUID (`D` format) and lowercase language code; no separate translation table/column exists.
- **Money/quantity columns:** `*Paisa` columns are integer paisa; `*Milli` are scaled by 1000; `*MicroPaisa` are micro-paisa per one base unit; `TaxRateBasisPoints` is scaled by 10,000. No floating-point/decimal columns exist.
- **Timestamps:** `*AtUtc` columns are stored as UTC ticks (`INTEGER` in SQL). `DateOnly` columns (`StartDate`, `EndDate`, `PostingDate`, `ManufacturingDate`, `ExpiryDate`) are stored as ISO date text.
