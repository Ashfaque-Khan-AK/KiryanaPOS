# KiryanaPOS Database Gap Analysis

**Status date:** 2026-12-31

## 1. Verified schema baseline

- **66 application tables** are present in the SQLite migration and model (`SchemaTests` verifies the expected table set, migration seed, EF model snapshot and round-trip graph).
- **Migrations:** `20261229112740_InitialCreate`, additive `20261230035823_AddUserPermissionOverrides`, `20261230085134_AddReversalReportingAndTransfers` (reversal/reporting columns plus `1210` inventory in transit) and `20261230150000_AddCashierDiscountLimit`; no destructive migration was added.
- **Triggers:** 31 SQLite triggers enforce append-only update/delete protection on ledgers/items and delete protection on posted/draft-triggered headers.
- **Documentation coverage:** `DocumentationTests` verifies all 66 tables are documented exactly once in `docs/DATABASE.md` and defined as entity blocks in `docs/ERD.md`.
- **Integrity checks:** `ConstraintTests`, `ImmutabilityAndNumberingTests`, `SchemaTests`, `WorkflowTests`, `BusinessScenarioTests`, `FeatureWorkflowTests`, `ReversalTransferAndBackupTests` and `SecurityWorkflowTests` pass in Release (64 integration tests; 100 tests including 36 unit tests).
- **Integer storage:** money as `long` paisa, quantities as `long` milli-units, average cost as `long` micro-paisa per base unit; no floating-point or decimal persisted money/quantity fields.
- **No destructive changes** were made to existing tables, indexes or seed data; permission overrides, reporting/reversal columns, transfer support and cashier discount limits are additive.

## 2. Implemented table groups

| Area | Tables in active use |
|---|---|
| Core/identity | `Stores`, `Branches`, `Languages`, `Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `UserPermissionOverrides`, `UserSessions`, `AuditLogs`, `AppSettings` |
| Catalog | `Categories`, `Brands`, `Units`, `Products`, `ProductUnits`, `ProductBarcodes`, `ProductPrices` |
| Inventory | `StockBalances`, `StockMovements`, `StockAdjustments`, `StockAdjustmentItems`, `StockCounts`, `StockCountItems`, `StockTransfers`, `StockTransferItems` |
| Sales | `Sales`, `SaleItems`, `SaleReturns`, `SaleReturnItems`, `HeldSales`, `HeldSaleItems` |
| Purchasing | `Purchases`, `PurchaseItems`, `PurchaseReturns`, `PurchaseReturnItems` |
| Parties | `Customers`, `CustomerLedgerEntries`, `Suppliers`, `SupplierLedgerEntries` |
| Finance/cash | `Accounts`, `FiscalPeriods`, `PaymentMethods`, `Payments`, `CashRegisters`, `CashSessions`, `CashTransactions`, `ExpenseCategories`, `Expenses`, `JournalEntries`, `JournalLines` |
| Numbering/audit/system | `NumberSequences` (transaction-bound lazy allocation), `BackupHistories` (manual verified backup/restore), `IdempotencyKeys` (authenticated HTTP mutation replay protection) |

## 3. Schema-present but workflow-deferred areas

These are deliberately retained schema areas, not claims of implemented UI/workflow:

- `ProductBatches` - batch/expiry allocation pending; workflows reject batch/expiry-tracked lines with `batch_tracking_not_supported`.
- `ProductImages`, `ProductTranslations`, `LocalizedResources` - management/use in workflows pending.
- `ReceiptTemplates`, `PrintJobs` - durable template rendering/printing queue pending (receipt HTML/print dialog is implemented separately).
- `DeviceRegistrations` - device enrollment/device attribution pending.
- `NotificationLogs` - notification workflow pending.
- `SyncQueue`, `SyncHistories`, `SyncConflicts` - cloud sync pending.

## 4. Findings and residual risks

### DB-01 [Resolved, Medium] Documentation claimed workflows were absent after implementation
- **Severity:** Medium (documentation/assurance).
- **Affected file/module:** `docs/DATABASE.md`, `README.md`, root status docs.
- **Observed behavior:** Docs described purchase returns, adjustments/counts, held bills, transfers, reversals, backups and idempotency as unimplemented and some schema/security notes were stale.
- **Expected behavior:** Database documentation reflects verified current code and tests.
- **Recommended correction:** Update status text, migration list, implemented/deferred table groups and workspace notes without altering table coverage required by `DocumentationTests`.
- **Corrected/tested status:** Corrected in docs; `DocumentationTests`, `SchemaTests` and full integration suite verified.

### DB-02 [Open, Medium] Application-only invariants are not all mirrored by database triggers
- **Severity:** Medium (defense-in-depth gap; residual risk).
- **Affected file/module:** Migrations/triggers, `SalesService`, `PurchasingService`, inventory/accounting posting services.
- **Observed behavior:** SQLite triggers enforce immutability/delete protection and local check constraints, but do not enforce cumulative sale/purchase return limits, journal-line sum equals header totals, stock balance recomputation, or all header economic field combinations after posting.
- **Expected behavior:** Service transactions enforce these invariants; stronger DB triggers would provide an additional barrier against direct SQL or future service bugs.
- **Recommended correction:** Keep all writes behind posting services now; in a later additive migration add triggers for header economic immutability and journal-line/header sum checks where SQLite can express them, with regression tests.
- **Corrected/tested status:** Documented known residual risk in `docs/DATABASE.md` and `docs/KNOWN_ISSUES.md`; service-level invariants covered by passing integration tests.

### DB-03 [Partially resolved, Medium] Some deferred tables exist without corresponding workflows
- **Severity:** Medium (scope/expectation gap, no current data corruption).
- **Affected file/module:** Schema tables listed in section 3, API/desktop modules.
- **Observed behavior:** Transfers, backup/restore, supplier refunds and HTTP idempotency now have implemented transactional services/endpoints/tests. Batch/expiry, durable print queue, sync, device enrollment and notification tables remain migrated but without active workflows.
- **Expected behavior:** Schema/status documents and API must not imply remaining deferred workflows are complete.
- **Recommended correction:** Implement each remaining area with transactional posting, additive migrations only, API permissions, tests and documentation updates; keep them explicitly deferred in roadmap.
- **Corrected/tested status:** Partially resolved for transfers, backups, refunds/reversals and idempotency; remaining deferred areas documented in `docs/IMPLEMENTATION_STATUS.md`, `docs/REQUIREMENTS.md` and `docs/UPDATED_ROADMAP.md`.

### DB-04 [Partially resolved, Medium] SQLite busy retry implemented; multi-terminal load validation lacks LAN stress evidence
- **Severity:** Medium (LAN scalability/reliability risk).
- **Affected file/module:** `SqliteTransactionManager`, connection string (`Default Timeout=15`), database initializer.
- **Observed behavior:** Writes use short `BEGIN IMMEDIATE` transactions with bounded retry (up to 5 attempts, exponential backoff for SQLite busy/locked errors 5/6); `ReversalTransferAndBackupTests` holds an external write lock and verifies retry. No multi-process/LAN stress test or busy metrics exist.
- **Expected behavior:** Bounded retry works under representative concurrent-terminal load before LAN deployment.
- **Recommended correction:** Add retry instrumentation and multi-client target-hardware acceptance/stress tests before LAN exposure; evaluate PostgreSQL if workload requires it.
- **Corrected/tested status:** Partially resolved; retry implementation and busy-lock integration test pass, LAN stress validation pending.
