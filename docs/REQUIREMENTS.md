# KiryanaPOS Requirements and Traceability

## 1. Product scope

KiryanaPOS is an offline-first point-of-sale and retail accounting application for Pakistani kiryana stores. The initial deployment is a single Windows PC; a later LAN mode lets multiple terminals use one host API. The system must support cash and credit (Udhar) sales, purchasing, returns, weighted-average inventory, double-entry accounting, customer/supplier ledgers, cash sessions, expenses, localized receipts and reports.

**Foundation milestone scope (delivered):** requirements capture, Clean Architecture scaffold, validated SQLite schema for 65 tables, migration and integrity triggers, integer math and costing helpers, unit and integration tests, minimal API and desktop shells, license audit and design documentation. **Not in scope yet:** POS sale screens, workflows, authentication, reporting UI, sync, backup automation. Requirements below marked "planned" are captured for the next milestones and must not be represented as working features.

Status legend: **Done** (implemented and tested in this milestone), **Partial** (schema/math exists, workflow/UI pending), **Planned** (requirements only), **Open** (decision required).

## 2. Functional requirements

### 2.1 Platform, architecture and data

| ID | Requirement | Status | Evidence / notes |
|---|---|---|---|
| FR-ARC-01 | Use Clean Architecture with Domain, Application, Infrastructure, API, Desktop and Contracts; business logic independent of UI/database. | Done | `docs/ARCHITECTURE.md`, six source projects; Application is a marker until workflows begin. |
| FR-ARC-02 | Offline-first on a single PC with zero mandatory internet access; API is the only process accessing SQLite. | Done (single PC) / Planned (LAN) | API runs locally, default connection `App_Data/kiryana.db`; Desktop shell does not call internet. |
| FR-ARC-03 | LAN mode: multiple terminals connect over HTTP to host API; DB never opened directly by terminals. | Planned | `docs/ARCHITECTURE.md` section 8; binding loopback only until auth. |
| FR-ARC-04 | Use .NET 10, Avalonia + MVVM, ASP.NET Core, EF Core + SQLite, Serilog, xUnit, Swagger/OpenAPI and Git. | Done | Pinned versions in `Directory.Packages.props`, `global.json`; API/Desktop shells; tests; Git. |
| FR-ARC-05 | Zero-cost technology: only free/open-source commercially usable dependencies; document licences. | Done | `docs/LICENSES.md`; 93 packages MIT/Apache-2.0/BSD-3-Clause. |
| FR-ARC-06 | Future PostgreSQL/cloud sync without redesigning identities, timestamps and sync conflict records. | Partial | UUIDv7, UTC ticks, RowVersion, `SyncQueue`, `SyncHistories`, `SyncConflicts` designed; no sync code. |

### 2.2 Security, users and configuration

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-SEC-01 | Authenticate users with salted slow password/PIN hashes, lockout and security stamp; never store plaintext. | Planned / Open | `Users` schema exists; hashing/auth library open (ADR-027). |
| FR-SEC-02 | Role/permission-based authorization for actions such as discount, price override, returns, adjustments, viewing reports. | Partial | `Roles`, `Permissions`, `UserRoles`, `RolePermissions`; enforcement pending. |
| FR-SEC-03 | Refresh-token sessions hashed, rotatable/revocable per device/branch. | Partial | `UserSessions` schema; no auth implementation. |
| FR-SEC-04 | Append-only audit log of security and business actions with actor, UTC time, correlation id and before/after for masters. | Partial | `AuditLogs` + triggers; writing logs pending. |
| FR-SEC-05 | Store/branch scoped settings configurable without code changes. | Partial | `AppSettings` unique filtered keys; admin UI/service pending. |
| FR-SEC-06 | LAN-exposed endpoints require auth and secure transport; default binding loopback only. | Planned / Open | Default `Urls` loopback; policy open. |
| FR-SEC-07 | Backups verifiable and restorable; record backup history. | Planned / Open | `BackupHistories`; automation policy open. |

### 2.3 Catalog, products and pricing

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-CAT-01 | Maintain hierarchical categories and brands with soft deletion and unique store-scoped codes. | Partial | `Categories`, `Brands` schema; CRUD screens/API pending. |
| FR-CAT-02 | Support products with SKU, base unit, tax rate, stock/batch/expiry flags and soft deletion. | Partial | `Products`, `Units`, `ProductUnits`; CRUD pending. |
| FR-CAT-03 | Support multiple units per product with exact rational conversion to base unit; one base unit and optional defaults per product. | Done (schema/constraints) / Planned (UI) | `ProductUnits`, 3 filtered unique indexes, `QuantityMath`; tests cover conversion and unique base unit. |
| FR-CAT-04 | Support multiple barcodes per product unit, one primary per unit, globally unique barcodes. | Done (schema/constraints) | `ProductBarcodes`, unique indexes; test coverage. |
| FR-CAT-05 | Support effective-dated prices by type (retail, wholesale, minimum, purchase reference) per unit. | Partial | `ProductPrices` schema; price selection UI/service pending. |
| FR-CAT-06 | Store product images by relative path with content hash and primary image flag. | Partial | `ProductImages` schema; file management pending. |
| FR-CAT-07 | Support batches and expiry dates for batch/expiry-tracked products. | Partial | `ProductBatches`, line batch FKs; workflow/allocation policy pending. |
| FR-CAT-08 | Support localized product names and search keywords. | Partial | `ProductTranslations`; admin/search UI pending. |

### 2.4 Inventory

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-INV-01 | Maintain perpetual inventory per branch/product using weighted-average cost; never allow negative stock. | Partial | `StockBalances`, `StockMovements`, `WeightedAverageCost`, triggers, tests; posting workflows pending. |
| FR-INV-02 | Every stock change creates an immutable `StockMovement` in the same transaction as the balance update. | Done (schema/triggers) / Planned (workflows) | 20 append-only triggers; ORM guards; posting pending. |
| FR-INV-03 | Support opening stock, increases, decreases, damage, expiry and corrections via posted adjustments. | Partial | `StockAdjustments`/items; posting rules documented; workflow pending. |
| FR-INV-04 | Support physical stock counts with variance calculation and linked adjustment on posting. | Partial | `StockCounts`/items and `StockAdjustmentId` link; workflow pending. |
| FR-INV-05 | Support inter-branch transfers with dispatch and receipt tracking. | Partial | `StockTransfers`/items; workflow pending. |
| FR-INV-06 | Costing: purchases at actual cost, issues at current average, sale returns restore original sale cost, zero stock resets average. | Done (math) | `WeightedAverageCost` unit tests cover receipt blend, issue, full depletion, free sample. |
| FR-INV-07 | Reorder level per branch/product for low-stock alerts. | Partial | `StockBalances.ReorderLevelMilli`; alerts/reporting pending. |

### 2.5 Sales

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-SAL-01 | Fast POS sale screen supporting barcode search and item entry, offline on local API. | Planned | Not started (phase excludes screens). |
| FR-SAL-02 | Support multiple lines, unit selection, price override with permission, line and invoice discounts, tax. | Partial / Planned | `Sale`, `SaleItem` fields; rules documented; workflow/UI pending. |
| FR-SAL-03 | Support split tenders (cash, card, bank, mobile wallet, other) via configured payment methods with change for cash. | Partial / Planned | `Payments`, `PaymentMethods`, `Sale` settlement fields; workflow pending. |
| FR-SAL-04 | Support customer selection, credit (Udhar) sales against credit limit, customer advance application, and walk-in cash sales. | Partial / Planned | `Customers`, `Sales` fields/checks; rules documented; workflow pending. |
| FR-SAL-05 | Post COGS and inventory at weighted average; reject sale when stock insufficient. | Done (schema/math) / Planned (workflow) | `StockBalances` check, `StockMovements`; test for negative stock check; posting pending. |
| FR-SAL-06 | Park/resume/void held carts without inventory or accounting effect. | Partial | `HeldSales`/items; UI/workflow pending. |
| FR-SAL-07 | Record operator, device, cash session and immutable document number on every sale. | Partial | FKs and numbering schema; workflow pending. |
| FR-SAL-08 | Support sale returns/credit notes linked to original lines, restock or write-off choice, refund or customer credit, cumulative quantity limits. | Partial / Planned | `SaleReturns`/items; constraints; rules documented; workflow pending. |
| FR-SAL-09 | Posted sale cannot be edited/deleted; corrections via returns/reversal with permission. | Done (DB protection) / Planned (workflow) | Triggers and ORM guard on `Sales`/`SaleItems`. |

### 2.6 Purchasing

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-PUR-01 | Record supplier purchases with supplier invoice number, batch/expiry info and multiple lines; reject duplicate supplier invoice per supplier. | Partial | `Purchases`, `PurchaseItems`, unique filtered index; workflow/UI pending. |
| FR-PUR-02 | Support purchase discounts (line/invoice), tax and immediate/credit/advance settlement. | Partial | Header/line fields and checks; rules documented; workflow pending. |
| FR-PUR-03 | Receipt increases inventory at actual carrying cost and blends weighted average. | Done (math/schema) / Planned (workflow) | `WeightedAverageCost.ApplyReceipt`; posting pending. |
| FR-PUR-04 | Purchase returns (debit notes) reduce stock at current average, credit supplier and record purchase price variance. | Partial | `PurchaseReturns`/items fields and checks; rules documented; workflow pending. |
| FR-PUR-05 | Purchase and returns cannot be physically deleted; posted records immutable. | Done (DB protection) | Triggers and ORM guard. |

### 2.7 Parties and credit

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-PAR-01 | Maintain customers and suppliers with contact details, credit limit, balance and soft deletion. | Partial | Tables and checks; CRUD/UI pending. |
| FR-PAR-02 | Maintain append-only customer/supplier subledgers with debit/credit and running balance; tie to control accounts. | Partial | Tables, triggers, unique reversal links; posting/reconciliation tests pending. |
| FR-PAR-03 | Balance sign conventions: customer positive = owes store; supplier positive = store owes supplier. | Done (schema/math design) | Documented in `BUSINESS_RULES.md`; to be enforced by workflows. |
| FR-PAR-04 | Support customer/supplier receipts, refunds and on-account payments. | Partial | Unified `Payments`; workflow pending. |
| FR-PAR-05 | Support opening balances for parties. | Partial | Ledger `OpeningBalance` entry type; import workflow pending. |

### 2.8 Payments, cash and expenses

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-FIN-01 | Use one payments table for all external receipts/refunds with purpose, direction and party/document links. | Done (schema/checks) | `Payments`; tests for purpose/direction check; endpoints pending. |
| FR-FIN-02 | Cash-drawer methods create linked immutable cash transactions and require an open cash session. | Partial | `CashTransactions`, `CashSessions`, `UX_CashSessions_OneOpenSessionPerRegister`; workflow pending. |
| FR-FIN-03 | Open/close cash sessions with opening float, expected cash, counted cash and difference. | Partial | `CashSessions` checks; workflow pending. |
| FR-FIN-04 | Record operating expenses by category/payment method with journal and optional cash transaction. | Partial | `Expenses`, `ExpenseCategories`; workflow pending. |
| FR-FIN-05 | Every external payment/tender can be reversed with linked opposite payment; immutable original. | Partial | Reversal link + unique filtered index; workflow pending. |

### 2.9 Double-entry accounting

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-ACC-01 | Maintain chart of accounts and fiscal periods; post only into open periods. | Partial / Open | `Accounts`, `FiscalPeriods`; seed accounts/codes open. |
| FR-ACC-02 | Every financial posting creates one balanced journal with equal positive debits/credits and single-direction lines. | Partial | Tables, checks, triggers; journal construction workflow pending. |
| FR-ACC-03 | Posted journal entries/lines immutable; corrections via reversal links. | Done (DB protection for lines/delete) / Partial | Triggers on `JournalLines`; header reversal fields; workflow pending. |
| FR-ACC-04 | Customer and supplier control accounts reconcile to their subledgers, with party-tagged journal lines. | Partial | Schema fields; documented reconciliation rule; tests pending. |
| FR-ACC-05 | Source document fields link each journal to its originating business document. | Partial | `JournalEntries.SourceDocument*`, ledger/payment links; workflow pending. |
| FR-ACC-06 | Purchase price variance and cash over/short accounting treatment. | Open | Proposed accounts in ADR-029 / BUSINESS_RULES 13.2. |

### 2.10 Localization, printing and receipts

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-LOC-01 | Support English, Urdu and Sindhi with Unicode and RTL layout; seed languages. | Done (seed + shell) | `Languages` seed + migration test; Desktop shell switches labels and flow direction. |
| FR-LOC-02 | No hardcoded user-facing text; all UI labels/messages come from localized resources. | Done (shell) / Planned (future screens) | Embedded `en/ur/sd` JSON catalogs in Desktop; XAML labels bound. |
| FR-LOC-03 | Store-defined localization overrides and localized product names/search. | Partial | `LocalizedResources`, `ProductTranslations`; admin/service pending. |
| FR-LOC-04 | Multilingual receipt templates and durable print job queue. | Partial | `ReceiptTemplates`, `PrintJobs`; template JSON format/printing open. |
| FR-LOC-05 | Print receipts/invoices with localized text, store details and tax numbers. | Planned | Requires receipt format, printing transport and workflow. |
| FR-LOC-06 | Consistent Urdu/Sindhi shaping/rendering across machines. | Partial / Open | System font fallback initially; bundle OFL Noto fonts recommended. |

### 2.11 Numbering, documents and audit

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-DOC-01 | Allocate document numbers per branch/document type/series/period inside the posting transaction; rollback returns number; concurrent terminals cannot duplicate. | Done | `NumberSequenceAllocator`, tests include concurrent allocations. |
| FR-DOC-02 | Support configurable prefix, padding (1-12), reset policy and period key. | Done (schema/tests) / Partial (admin UI) | `NumberSequences`; unit tests for yearly prefix/format; admin UI pending. |
| FR-DOC-03 | Store readable document numbers and UUIDv7 ids; unique per branch/document type where applicable. | Done (schema) | Migration unique indexes; tests. |
| FR-DOC-04 | Historical document snapshots (names, units, prices, costs, taxes, document numbers). | Done (schema) | Line snapshot columns; workflow must populate. |
| FR-DOC-05 | Optimistic concurrency via `RowVersion`; stale writes conflict rather than overwrite. | Done (schema/tests) | Integration test confirms `DbUpdateConcurrencyException`; API mapping pending. |
| FR-DOC-06 | Idempotent retries for posting commands using idempotency keys. | Partial | `IdempotencyKeys` unique schema; middleware/service pending. |

### 2.12 Reporting and receipts

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-RPT-01 | Daily sales, sales by item/category, profit (sales - COGS), payment-method breakdown, discounts, returns. | Planned / Partial | Data fields support; reports/queries/UI not built. |
| FR-RPT-02 | Customer/supplier statements and balances; ledger-to-control reconciliation. | Partial | Ledger data; report UI/query service pending. |
| FR-RPT-03 | Stock valuation, low stock, slow-moving, expiry and batch reports. | Planned / Partial | Data fields support; reports pending. |
| FR-RPT-04 | Cash session/drawer report and end-of-day summary. | Partial | Data fields support; workflow/report pending. |
| FR-RPT-05 | Trial balance, profit & loss and balance sheet. | Planned / Partial | Journals support; reports/period close pending. |
| FR-RPT-06 | Reprint receipts and invoices using snapshots and print history. | Planned / Partial | Snapshot fields + `PrintJobs`; renderer pending. |

## 3. Non-functional requirements

| ID | Requirement | Target / verification | Status |
|---|---|---|---|
| NFR-01 | Data integrity | All multi-table financial/inventory changes atomic; DB constraints + triggers; integration tests. | Done (framework) / workflow tests planned. |
| NFR-02 | No floating point/decimal money persistence | Scan migrations/entities; unit tests for money math. | Done. |
| NFR-03 | Performance | Typical checkout posting well under 1 second on a modest store PC; WAL allows concurrent reads. | To be benchmarked once workflows exist. |
| NFR-04 | Offline operation | No internet required for single-PC use; local logs/files only. | Done (shell); workflows future. |
| NFR-05 | Zero licence cost | Every NuGet package license recorded and permissive. | Done (`docs/LICENSES.md`). |
| NFR-06 | Localization/RTL | All UI languages switch text and layout direction; no hardcoded UI text. | Done for shell; future screens must maintain. |
| NFR-07 | Security | Hashed secrets, authorization, audit, loopback default until LAN auth; no secrets in logs/Git. | Partial / Open (ADR-027/028/030). |
| NFR-08 | Maintainability | Clean boundaries, conventions, docs, tests, `.editorconfig`; build with 0 warnings. | Done for foundation; build warning baseline is 0. |
| NFR-09 | Reproducibility | Pinned SDK/tool manifest/central package versions; migrations in source control. | Done. |
| NFR-10 | Backup/recovery | Documented backup method; restore test; no data loss on crash (WAL). | Open/planned (ADR-030). |

## 4. Traceability summary

| Requirement area | Primary tables | Key implementation / tests |
|---|---|---|
| Catalog and units | `Products`, `ProductUnits`, `ProductBarcodes`, `ProductPrices`, `ProductBatches`, `ProductTranslations`, `ProductImages` | Filtered unique indexes `UX_ProductUnits_*`, `UX_ProductBarcodes_OnePrimary*`, `UX_ProductImages_OnePrimaryPerProduct`; `ConstraintTests.Unique_indexes_protect_barcodes_and_the_single_base_unit`; `MoneyAndQuantityMathTests.Quantity_conversion_*`. |
| Inventory | `StockBalances`, `StockMovements`, adjustment/count/transfer tables | Check constraints single direction/non-negative (`ConstraintTests`); append-only/delete triggers (`ImmutabilityAndNumberingTests`); `WeightedAverageCostTests`. |
| Sales/purchasing | `Sales`, `SaleItems`, `SaleReturns`, `SaleReturnItems`, `Purchases`, `PurchaseItems`, `PurchaseReturns`, `PurchaseReturnItems`, `HeldSales`, `HeldSaleItems` | Formula check constraints (`ConstraintTests`); delete triggers; table count migration test. Workflows planned. |
| Parties and finance | `Customers`, `Suppliers`, ledgers, `Payments`, `Accounts`, `JournalEntries`, `JournalLines`, cash tables, `Expenses` | Ledger/payment/journal check constraints; journal balance tests; unique open cash session; triggers. |
| Numbering and concurrency | `NumberSequences`, audit fields, `RowVersion` | `ImmutabilityAndNumberingTests` (4 tests): RowVersion concurrency, padding/period/rollback, concurrent allocation uniqueness, trigger immutability. |
| Localization | `Languages`, `LocalizedResources`, `ReceiptTemplates`, `ProductTranslations`, Desktop JSON catalogs | Migration seed/language test; `LocalizationService` compiled; Desktop build. |
| Documentation | all docs | `SchemaTests` verifies 65 tables and 31 triggers; `DocumentationTests` verifies `DATABASE.md` documents all 65 migrated tables exactly once and `ERD.md` defines an entity block for every table. |

## 5. Out of scope for the foundation milestone (explicit)

- Sale/POS, purchase, returns, payment, expense, stock adjustment/count/transfer, login, dashboard and reporting screens.
- Application-layer command handlers, repositories, journal builder, business posting workflows and REST business endpoints.
- Authentication/authorization implementation, LAN/TLS setup, rate limiting/CORS, idempotency middleware.
- Cloud sync/PostgreSQL implementation, backup/restore service, data import/export.
- Receipt template designer/renderer, printer integration, font bundling.
- Full localization catalog for every future screen/receipt.
- Store/branch/account onboarding seed data (only languages are seeded).

## 6. Definition of done for the next milestone (workflow foundation)

1. Onboarding creates store, branch, admin user with hashed credentials, roles/permissions, payment methods, units, default accounts and number sequences idempotently.
2. Authentication/authorization endpoints and refresh-token flow are implemented with tests; API remains loopback by default until LAN config is explicitly enabled and tested.
3. Application command handlers post sale, purchase, sale return, purchase return, payment, expense, stock adjustment, stock count and transfer inside `BEGIN IMMEDIATE`, producing balanced journals, stock movements, ledgers and audit entries with idempotency and RowVersion handling.
4. `BUSINESS_RULES.md` section 18 integration tests pass, including ledger/control tie-outs, rollback atomicity and concurrency.
5. Open decisions needed for those workflows (tax model, chart of accounts, purchase-return policy, auth scheme) are resolved and recorded in `DECISIONS.md` before posting code is frozen.
6. A product owner/accountant sign-off checklist for accounting mappings is documented; no workflow UI is called complete before those tests pass.
