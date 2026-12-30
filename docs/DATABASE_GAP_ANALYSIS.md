# KiryanaPOS Database Gap Analysis

**Status date:** 2026-12-30

## 1. Verified schema baseline

- **66 application tables** are present in the SQLite migration and model (`SchemaTests` verifies the expected table set, migration seed, EF model snapshot and round-trip graph).
- **Migrations:** `20261229112740_InitialCreate` and additive `20261230035823_AddUserPermissionOverrides`; no destructive migration was added.
- **Triggers:** 31 SQLite triggers enforce append-only update/delete protection on ledgers/items and delete protection on posted/draft-triggered headers.
- **Documentation coverage:** `DocumentationTests` verifies all 66 tables are documented exactly once in `docs/DATABASE.md` and defined as entity blocks in `docs/ERD.md`.
- **Integrity checks:** `ConstraintTests`, `ImmutabilityAndNumberingTests`, `SchemaTests`, `WorkflowTests`, `BusinessScenarioTests` and `FeatureWorkflowTests` pass in Release (50 integration tests total).
- **Integer storage:** money as `long` paisa, quantities as `long` milli-units, average cost as `long` micro-paisa per base unit; no floating-point or decimal persisted money/quantity fields.
- **No destructive changes** were made to existing tables, indexes or seed data; per-user permission overrides are additive.

## 2. Implemented table groups

| Area | Tables in active use |
|---|---|
| Core/identity | `Stores`, `Branches`, `Languages`, `Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `UserPermissionOverrides`, `UserSessions`, `AuditLogs`, `AppSettings` |
| Catalog | `Categories`, `Brands`, `Units`, `Products`, `ProductUnits`, `ProductBarcodes`, `ProductPrices` |
| Inventory | `StockBalances`, `StockMovements`, `StockAdjustments`, `StockAdjustmentItems`, `StockCounts`, `StockCountItems` |
| Sales | `Sales`, `SaleItems`, `SaleReturns`, `SaleReturnItems`, `HeldSales`, `HeldSaleItems` |
| Purchasing | `Purchases`, `PurchaseItems`, `PurchaseReturns`, `PurchaseReturnItems` |
| Parties | `Customers`, `CustomerLedgerEntries`, `Suppliers`, `SupplierLedgerEntries` |
| Finance/cash | `Accounts`, `FiscalPeriods`, `PaymentMethods`, `Payments`, `CashRegisters`, `CashSessions`, `CashTransactions`, `ExpenseCategories`, `Expenses`, `JournalEntries`, `JournalLines` |
| Numbering/audit | `NumberSequences` (transaction-bound lazy allocation) |

## 3. Schema-present but workflow-deferred areas

These are deliberately retained schema areas, not claims of implemented UI/workflow:

- `StockTransfers`, `StockTransferItems` - inter-branch transfer dispatch/receipt workflow pending.
- `ProductBatches` - batch/expiry allocation pending; workflows reject batch/expiry-tracked lines with `batch_tracking_not_supported`.
- `ProductImages`, `ProductTranslations`, `LocalizedResources` - management/use in workflows pending.
- `ReceiptTemplates`, `PrintJobs` - printing/template rendering pending.
- `DeviceRegistrations` - device enrollment/device attribution pending.
- `NotificationLogs` - notification workflow pending.
- `BackupHistories` - backup/restore service pending.
- `SyncQueue`, `SyncHistories`, `SyncConflicts`, `IdempotencyKeys` - cloud sync and idempotency middleware pending.

## 4. Findings and residual risks

### DB-01 [Resolved, Medium] Documentation claimed workflows were absent after implementation
- **Severity:** Medium (documentation/assurance).
- **Affected file/module:** `docs/DATABASE.md`, `README.md`, root status docs.
- **Observed behavior:** Docs described purchase returns, adjustments/counts and held bills as unimplemented and some schema/security notes were stale.
- **Expected behavior:** Database documentation must reflect verified current code and tests.
- **Recommended correction:** Update status text, migration list, implemented/deferred table groups and package/workspace notes without altering table coverage required by `DocumentationTests`.
- **Corrected/tested status:** Corrected in docs; `DocumentationTests`, `SchemaTests` and full integration suite verified.

### DB-02 [Open, Medium] Application-only invariants are not all mirrored by database triggers
- **Severity:** Medium (defense-in-depth gap; residual risk).
- **Affected file/module:** Migrations/triggers, `SalesService`, `PurchasingService`, `Journal` postings.
- **Observed behavior:** SQLite triggers enforce immutability/delete protection and local check constraints, but do not enforce cumulative sale/purchase return limits, journal-line sum equals header totals, stock balance recomputation, or all header economic field combinations after posting.
- **Expected behavior:** Service transactions enforce these invariants; stronger DB triggers would provide an additional barrier against direct SQL or future service bugs.
- **Recommended correction:** Keep all writes behind posting services now; in a later additive migration add triggers for header economic immutability and journal-line/header sum checks where SQLite can express them, with regression tests.
- **Corrected/tested status:** Documented known residual risk in `docs/DATABASE.md` and `docs/KNOWN_ISSUES.md`; service-level invariants covered by passing integration tests.

### DB-03 [Open, Medium] Deferred tables exist without corresponding workflows
- **Severity:** Medium (scope/expectation gap, no current data corruption).
- **Affected file/module:** Schema tables listed in section 3, API/desktop modules.
- **Observed behavior:** Tables are migrated and seeded but transfers, batch/expiry, printing, backups, sync, device enrollment and idempotency have no implemented endpoints/UI.
- **Expected behavior:** Schema/status documents and API must not imply these workflows are complete.
- **Recommended correction:** Implement each with transactional posting, migrations only if additive, API permissions, tests and documentation updates; keep them explicitly deferred in roadmap.
- **Corrected/tested status:** Documented in this analysis, `docs/IMPLEMENTATION_STATUS.md`, `docs/REQUIREMENTS.md` and `docs/UPDATED_ROADMAP.md`; not implemented in this pass.

### DB-04 [Open, Medium] SQLite contention/retry hardening lacks load verification
- **Severity:** Medium (LAN scalability/reliability risk).
- **Affected file/module:** `SqliteTransactionManager`, connection string (`Default Timeout=15`), database initializer.
- **Observed behavior:** Writes use short `BEGIN IMMEDIATE` transactions and 15-second connection timeout; no custom bounded busy retry/backoff policy or LAN multi-process stress test exists.
- **Expected behavior:** Bounded retry/backoff and measured concurrent-terminal behavior before LAN deployment.
- **Recommended correction:** Add configurable retry with jitter for transient busy/locked errors, instrument failures, and add multi-client acceptance/stress tests on target hardware.
- **Corrected/tested status:** Open; documented in `docs/KNOWN_ISSUES.md`; single-process transaction rollback/concurrency tests pass.
