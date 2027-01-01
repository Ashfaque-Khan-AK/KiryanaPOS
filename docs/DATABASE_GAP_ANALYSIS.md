# KiryanaPOS Database Gap Analysis

**Status date:** 2027-01-01

## 1. Verified schema baseline

- **66 application tables** are present in the SQLite migration and model (`SchemaTests` verifies the expected table set, migration seed, EF model snapshot and round-trip graph).
- **Migrations:** `20261229112740_InitialCreate`, additive `20261230035823_AddUserPermissionOverrides`, `20261230085134_AddReversalReportingAndTransfers` (reversal/reporting columns plus `1210` inventory in transit) and `20261230150000_AddCashierDiscountLimit`; no destructive migration was added. Batch/expiry, backup encryption/schedule with matching `.media` sidecar archive, printing, device, notification, transfer cancellation/partial receipt (`TransferStatus.Partial` only), effective price-type history, product translations/images and localized-resource override workflows reuse existing schema columns/tables with no new migration.
- **Triggers:** 31 SQLite triggers enforce append-only update/delete protection on ledgers/items and delete protection on posted/draft-triggered headers.
- **Documentation coverage:** `DocumentationTests` verifies all 66 tables are documented exactly once in `docs/DATABASE.md` and defined as entity blocks in `docs/ERD.md`.
- **Integrity checks:** `ConstraintTests`, `ImmutabilityAndNumberingTests`, `SchemaTests`, `WorkflowTests`, `BusinessScenarioTests`, `FeatureWorkflowTests`, `ReversalTransferAndBackupTests`, `SecurityWorkflowTests`, `BatchTrackingTests`, `BackupEncryptionAndPrintTests`, `ReportTests`, `SystemManagementTests` and `ClosureWorkflowTests` pass in Release (78 integration tests; 121 tests including 43 unit tests including `DesktopPresentationTests`).
- **Integer storage:** money as `long` paisa, quantities as `long` milli-units, average cost as `long` micro-paisa per base unit; no floating-point or decimal persisted money/quantity fields.
- **No destructive changes** were made to existing tables, indexes or seed data; permission overrides, reporting/reversal columns, transfer support and cashier discount limits are additive.

## 2. Implemented table groups

| Area | Tables in active use |
|---|---|
| Core/identity | `Stores`, `Branches`, `Languages`, `Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `UserPermissionOverrides`, `UserSessions`, `AuditLogs`, `AppSettings` |
| Catalog | `Categories`, `Brands`, `Units`, `Products`, `ProductUnits`, `ProductBarcodes`, `ProductPrices` (effective-dated price-type history), `ProductBatches`, `ProductTranslations` (active-language names/search), `ProductImages` (local media metadata/SHA-256/primary flag) |
| Inventory | `StockBalances`, `StockMovements`, `StockAdjustments`, `StockAdjustmentItems`, `StockCounts`, `StockCountItems`, `StockTransfers`, `StockTransferItems` |
| Sales | `Sales`, `SaleItems`, `SaleReturns`, `SaleReturnItems`, `HeldSales`, `HeldSaleItems` |
| Purchasing | `Purchases`, `PurchaseItems`, `PurchaseReturns`, `PurchaseReturnItems` |
| Parties | `Customers`, `CustomerLedgerEntries`, `Suppliers`, `SupplierLedgerEntries` |
| Finance/cash | `Accounts`, `FiscalPeriods`, `PaymentMethods`, `Payments`, `CashRegisters`, `CashSessions`, `CashTransactions`, `ExpenseCategories`, `Expenses`, `JournalEntries`, `JournalLines` |
| Numbering/audit/system | `NumberSequences` (transaction-bound lazy allocation), `BackupHistories` (manual/scheduled/pre-restore verified backup and encryption metadata, with derived `.media` sidecar archive), `IdempotencyKeys` (authenticated HTTP mutation replay protection), `ReceiptTemplates` (localized template bodies), `PrintJobs` (durable rendered payloads/status history), `DeviceRegistrations` (local device registration/revocation), `NotificationLogs` (durable in-app notifications), `LocalizedResources` (store-defined overrides with active flag/precedence) |

## 3. Schema-present but workflow-deferred areas

These are deliberately retained schema areas, not claims of implemented UI/workflow:

- `SyncQueue`, `SyncHistories`, `SyncConflicts` - cloud sync pending/out of scope without approval.

All other former deferred schema areas now have active transactional workflows and tests: `ProductImages`, `ProductTranslations`, `LocalizedResources`, batch/expiry tracking, transfer cancellation/partial receipt, backup encryption/schedule with media archive restore, printing, devices and notification logs. No schema changes were needed for the closure pass.

## 4. Findings and residual risks

### DB-01 [Resolved, Medium] Documentation claimed workflows were absent after implementation
- **Severity:** Medium (documentation/assurance).
- **Affected file/module:** `docs/DATABASE.md`, `README.md`, root status docs.
- **Observed behavior:** Docs described purchase returns, adjustments/counts, held bills, transfers, reversals, backups, idempotency and newer batch/printing/device/notification workflows as unimplemented and some schema/security notes were stale.
- **Expected behavior:** Database documentation reflects verified current code and tests.
- **Recommended correction:** Update status text, migration list, implemented/deferred table groups and workspace notes without altering table coverage required by `DocumentationTests`.
- **Corrected/tested status:** Corrected in docs; `DocumentationTests`, `SchemaTests` and full integration suite verified.

### DB-02 [Open, Medium] Application-only invariants are not all mirrored by database triggers
- **Severity:** Medium (defense-in-depth gap; residual risk).
- **Affected file/module:** Migrations/triggers, `SalesService`, `PurchasingService`, inventory/accounting posting services.
- **Observed behavior:** SQLite triggers enforce immutability/delete protection and local check constraints, but do not enforce cumulative sale/purchase return limits, journal-line sum equals header totals, stock balance recomputation, batch quantity consistency or all header economic field combinations after posting.
- **Expected behavior:** Service transactions enforce these invariants; stronger DB triggers would provide an additional barrier against direct SQL or future service bugs.
- **Recommended correction:** Keep all writes behind posting services now; in a later additive migration add triggers for header economic immutability and journal-line/header sum checks where SQLite can express them, with regression tests.
- **Corrected/tested status:** Documented known residual risk in `docs/DATABASE.md` and `docs/KNOWN_ISSUES.md`; service-level invariants covered by passing integration tests.

### DB-03 [Resolved for current scope, Medium] Some migrated tables had no active workflow
- **Severity:** Medium (scope/expectation gap, no current data corruption).
- **Affected file/module:** formerly deferred schema tables, API/desktop modules.
- **Observed behavior:** Batch/expiry tracking, durable print templates/jobs, device registration, notification logs, transfer cancellation/partial receipt, effective price types, product translations, product images and localized-resource overrides now have transactional services, endpoints, desktop wiring and tests. Only dormant sync tables remain without active workflows; product-image media is captured by the backup `.media` sidecar archive and restored with the database.
- **Expected behavior:** Schema/status documents and API must not imply remaining deferred workflows are complete.
- **Recommended correction:** Implement remaining areas with additive migrations only if needed, permissions, tests and documentation updates; keep dormant sync tables explicitly deferred in roadmap.
- **Corrected/tested status:** Resolved for implemented workflows; remaining sync/policy items documented in `docs/IMPLEMENTATION_STATUS.md`, `docs/REQUIREMENTS.md`, `docs/KNOWN_ISSUES.md` and `docs/UPDATED_ROADMAP.md`.

### DB-04 [Partially resolved, Medium] SQLite busy retry implemented; multi-terminal load validation lacks LAN stress evidence
- **Severity:** Medium (LAN scalability/reliability risk).
- **Affected file/module:** `SqliteTransactionManager`, connection string (`Default Timeout=15`), database initializer.
- **Observed behavior:** Writes use short `BEGIN IMMEDIATE` transactions with bounded retry (up to 5 attempts, exponential backoff for SQLite busy/locked errors 5/6); `ReversalTransferAndBackupTests` holds an external write lock and verifies retry. No multi-process/LAN stress test or busy metrics exist.
- **Expected behavior:** Bounded retry works under representative concurrent-terminal load before LAN deployment.
- **Recommended correction:** Add retry instrumentation and multi-client target-hardware acceptance/stress tests before LAN exposure; evaluate PostgreSQL if workload requires it.
- **Corrected/tested status:** Partially resolved; retry implementation and busy-lock integration test pass, LAN stress validation pending.
