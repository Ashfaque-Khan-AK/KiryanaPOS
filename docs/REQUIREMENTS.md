# KiryanaPOS Requirements and Traceability

## 1. Product scope

KiryanaPOS is an offline-first point-of-sale and retail accounting application for Pakistani kiryana stores. The initial deployment is a single Windows PC; a later LAN mode lets multiple terminals use one host API. The system supports cash and credit (Udhar) sales, held bills, POS unit-price override, minimum-sale enforcement, sale returns/reversal, purchasing and purchase returns with negotiated credits/supplier refunds/reversal, weighted-average inventory, batch/expiry FEFO tracking, stock adjustments/counts and inter-branch transfers including partial receipt and draft/in-transit cancellation, double-entry accounting, customer/supplier ledgers and payment reversals, cash sessions, expenses/reversal, scheduled/encrypted/verified backup/restore, durable receipt templates/print jobs, device registration/attribution, in-app notification logs plus automated Owner low-stock/expense alerts, HTTP idempotency with desktop retry-key reuse, effective-dated price-type history, product/category/payment-method translations/images, localized-resource overrides, bundled Urdu/Sindhi fonts, localized desktop screens, stock/slow-moving/expiry reports, customer/supplier statements and detailed end-of-day reports, finance account/fiscal-period administration and server-enforced backdating policy. Authentication and two-role authorization are implemented with startup/runtime loopback guards. Secure LAN/TLS, cloud sync, physical printing/hardware acceptance and production accounting sign-offs remain blocked/deferred as explicitly listed below.

**Current milestone scope (delivered):** Clean Architecture solution, validated SQLite schema for 66 tables with additive migrations and 46 integrity/consistency triggers, integer math/costing/calculators, idempotent baseline seed, transactional retail REST API, first-run Owner setup/login and API-enforced Owner/Cashier permissions (50 seeded permissions including `finance.manage`), Owner cashier-management and store-settings UI, product package units/effective price history/product/category/payment-method translations/images/barcodes, held bills, POS override and minimum-sale enforcement, optional backdated sales/expenses within an existing open fiscal period, sale reversal/capped refunds, purchase returns/refunds/reversal, stock adjustments/physical counts/transfers with cancellation/partial receipt, expense and standalone payment reversals, automated Owner low-stock/expense notifications, verified scheduled/encrypted backup/restore, HTTP idempotency, busy retry, store-defined localization overrides, bundled OFL Noto fonts, customer/supplier statements, detailed end-of-day reporting, finance account/fiscal-period administration, and the Avalonia desktop workflows with English/Urdu/Sindhi switching and RTL support. Automated tests cover unit math/calculators/localization/presentation, schema/constraints/immutability/numbering, business scenarios/workflows, HTTP security/idempotency/closure workflows, reversals/transfers/backup/restore, deferred workflow policies/statements/EOD/finance admin/consistency triggers and documentation sync.

Status legend: **Done** (implemented and verified in this milestone), **Partial** (partly implemented or schema/math exists with workflow/UI pending), **Planned** (requirement only), **Open** (decision required).

## 2. Functional requirements

### 2.1 Platform, architecture and data

| ID | Requirement | Status | Evidence / notes |
|---|---|---|---|
| FR-ARC-01 | Use Clean Architecture with Domain, Application, Infrastructure, API, Desktop and Contracts; business logic independent of UI/database. | Done | `docs/ARCHITECTURE.md`, six source projects; Application service abstractions/calculators; Infrastructure posting services; Desktop HTTP only. |
| FR-ARC-02 | Offline-first on a single PC with zero mandatory internet access; API is the only process accessing SQLite. | Done (single PC) / Planned (LAN) | API runs locally with default connection `App_Data/kiryana.db`; Desktop uses local HTTP API only and makes no internet calls. |
| FR-ARC-03 | LAN mode: multiple terminals connect securely to host API; DB never opened directly by terminals. | Planned | API auth exists; TLS/device trust and LAN deployment remain deferred. |
| FR-ARC-04 | Use .NET 10, Avalonia + MVVM, ASP.NET Core, EF Core + SQLite, Serilog, xUnit, Swagger/OpenAPI and Git. | Done | Pinned versions in `Directory.Packages.props`, `global.json`; API/Desktop applications; tests; Git. |
| FR-ARC-05 | Zero-cost technology: only free/open-source commercially usable dependencies; document licences. | Done | `docs/LICENSES.md`; 93 packages MIT/Apache-2.0/BSD-3-Clause. |
| FR-ARC-06 | Future PostgreSQL/cloud sync without redesigning identities, timestamps and sync conflict records. | Partial | UUIDv7, UTC ticks, RowVersion, `SyncQueue`, `SyncHistories`, `SyncConflicts` designed; no sync code. |

### 2.2 Security, users and configuration

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-SEC-01 | Authenticate users with salted slow password/PIN hashes, lockout and security stamp; never store plaintext. | Partial | PBKDF2 password hashing, one-time local Owner setup, lockout and security stamp implemented; PIN authentication remains deferred. |
| FR-SEC-02 | Role/permission-based authorization for actions such as discount, price override, returns, adjustments, viewing reports. | Partial / implemented for current endpoints | Exactly Owner/Cashier roles, user overrides, per-cashier discount ceilings and server-side checks; quantitative limits for future modules remain. |
| FR-SEC-03 | Refresh-token sessions hashed, rotatable/revocable per device/branch. | Partial | Opaque random bearer sessions hashed in `UserSessions`, expiry/inactivity/logout/revocation implemented; refresh rotation and device enrollment pending. |
| FR-SEC-04 | Append-only audit log of security and business actions with actor, UTC time, correlation id and before/after for masters. | Partial | Shared request-context middleware propagates correlation/HTTP/IP/validated device attribution; category, brand, store profile, localization, category/payment-method translation and finance account/period changes capture before/after JSON. Login/logout, permission/cashier actions and posting/device/template/print/backup/notification actions are audited; some older admin actions still have summary-only payloads. |
| FR-SEC-05 | Store/branch scoped settings configurable without code changes. | Done (store settings) / Partial (branch settings) | Owner Settings UI/API update store profile, default language, receipt header/footer, categories and brands; `Store:Name`/`Store:BranchName` config overrides remain; branch-level administration pending. |
| FR-SEC-06 | LAN-exposed endpoints require auth and secure transport; default binding loopback only. | Partial | Auth and API permissions implemented; default is loopback, TLS/device trust and LAN deployment remain unavailable. |
| FR-SEC-07 | Backups verifiable and restorable; record backup history. | Done (local automation) / Acceptance pending | Verified SQLite online backup plus matching `.media` product-image archive sidecar, SHA-256 check, contained path resolution, guarded restore with pre-restore safety copy, migration re-run, history audit, backup policy, scheduled due-check path, retention pruning and optional AES-256-GCM encryption with key-required restore are implemented/tested; target-hardware restore drill remains acceptance. |

### 2.3 Catalog, products and pricing

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-CAT-01 | Maintain hierarchical categories and brands with soft deletion and unique store-scoped codes. | Done (create/update/deactivate) / Partial (hierarchy/delete) | Seeded categories (`GEN/BEV/GRO/DAI/SNA/HOU`); Owner Settings and `/api/categories|brands` create/update/deactivate with unique codes; hierarchy and explicit soft-delete endpoint pending. |
| FR-CAT-02 | Support products with SKU, base unit, tax rate, stock/batch/expiry flags and soft deletion. | Done (create/edit/deactivate) / Partial (explicit soft-delete UI) | Product list/search/create/edit/deactivate with SKU, base unit, sale price, tax rate, reorder, opening stock, batch/expiry flags and API; batch/expiry tracked products are supported end to end. |
| FR-CAT-03 | Support multiple units per product with exact rational conversion to base unit; one base unit and optional defaults per product. | Done (API/UI/schema) | `ProductUnits`, 3 filtered unique indexes, `QuantityMath`; Products UI/API creates package units/conversions, POS selects package units; base unit fixed 1:1. |
| FR-CAT-04 | Support multiple barcodes per product unit, one primary per unit, globally unique barcodes. | Done (API/UI/schema) | `ProductBarcodes`, unique indexes, products UI/API barcode management, POS barcode lookup; inactive products/units rejected; constraint tests. |
| FR-CAT-05 | Support effective-dated prices by type (retail, wholesale, minimum, purchase reference) per unit. | Done (approved demo policy) | `ProductPrices` history API/UI stores `Retail`, `Wholesale`, `MinimumSale` and `PurchaseReference`, closes prior active same-type rows with `EffectiveToUtc`/`IsActive=false` and preserves historical amounts. Sales resolve pricing at the requested sale timestamp (or now), enforce active `MinimumSale` requiring `sales.price.override` (`minimum_price_override_required`), and keep `Wholesale` reference-only for the approved demo policy; production policy sign-off remains. |
| FR-CAT-06 | Store product images by relative path with content hash and primary image flag. | Done | `ProductImages` metadata plus local files under database `media/{storeN}/{productN}/{imageIdN}.{ext}`; base64 JPEG/PNG/WebP up to 2 MB with content-type/magic validation, SHA-256 integrity, one-primary switching, delete, preview and audits; HTTP/integration tests. |
| FR-CAT-07 | Support batches and expiry dates for batch/expiry-tracked products. | Done | `ProductBatches`/batch-linked movements with FEFO allocation, explicit batch selection, batch-preserving returns/reversals/adjustments/counts/transfers, batch list and expiry report; `BatchTrackingTests`. |
| FR-CAT-08 | Support localized product names and search keywords. | Done | `ProductTranslations` saved via product API/UI with configured language validation (blank names delete translation); desktop displays/searches active-language names with fallback to `Product.Name`; localization keys/tests updated. |

### 2.4 Inventory

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-INV-01 | Maintain perpetual inventory per branch/product using weighted-average cost; never allow negative stock. | Done (implemented workflows) | Product opening stock, purchases, purchase returns, sales, sale returns, adjustments, counts and inter-branch transfers update `StockBalances`/`StockMovements` with stock checks and weighted average. |
| FR-INV-02 | Every stock change creates an immutable `StockMovement` in the same transaction as the balance update. | Done (implemented workflows) | 20 append-only triggers; ORM guards; opening, purchase, purchase-return, sale, sale-return, adjustment and count movements in atomic services. |
| FR-INV-03 | Support opening stock, increases, decreases, damage, expiry and corrections via posted adjustments. | Done (implemented) | Product create with opening stock posts `Opening`; `/api/inventory/adjustments` and Inventory UI post Increase/Decrease/Damage/Expiry; count reconciliation posts Correction adjustment. |
| FR-INV-04 | Support physical stock counts with variance calculation and linked adjustment on posting. | Done (implemented) | `/api/inventory/counts/reconcile` and Inventory UI post counts with system/counted/variance snapshots, linked adjustment, gain/loss movements and journal; zero-variance counts post no adjustment. |
| FR-INV-05 | Support inter-branch transfers with dispatch and receipt tracking. | Done | `/api/inventory/transfers` draft/dispatch/full-or-partial receive/cancel, derived per-line receipts, proportional `Int128` cost allocation with final-receipt rounding, destination batch creation without mutating source batch FK, `1210 Inventory In Transit` journals, source weighted-average/batch restoration on draft/in-transit cancellation, branch-role/status/replay guards and desktop controls; `ClosureWorkflowTests` and HTTP tests. |
| FR-INV-06 | Costing: purchases at actual cost, issues at current average, sale returns restore original sale cost, zero stock resets average. | Done | `WeightedAverageCost` unit tests and `WorkflowTests` sale/purchase/return sequences. |
| FR-INV-07 | Reorder level per branch/product for low-stock alerts. | Done | Product reorder level stored; dashboard low-stock count/items and stock valuation/reorder report implemented; successful sale/stock decrements write in-app `LOW_STOCK` alerts to active store Owners, deduplicated unread per owner/branch/product (`DeferredWorkflowTests`). |

### 2.5 Sales

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-SAL-01 | Fast POS sale screen supporting barcode search and item entry, offline on local API. | Done (keyboard-wedge/API) / Partial (hardware cert) | Desktop POS product search/add, barcode entry/lookup, held bills, quantity/discount edit, customer selection, tenders and receipt summary work offline via local API; certified hardware scanner/weigh-scale integration remains future. |
| FR-SAL-02 | Support multiple lines, unit selection, price override with permission, line and invoice discounts, tax. | Done (approved demo policy) | Multi-line sale calculator with line/invoice discount allocation and tax; POS selects active product/package units and exposes integer-safe per-line unit-price override with reset/invalid flags; API enforces `sales.price.override` for overrides and below-`MinimumSale` lines, with `Wholesale` reference-only for the approved demo policy. |
| FR-SAL-03 | Support split tenders (cash, card, bank, mobile wallet, other) via configured payment methods with change for cash. | Done | Sales API and POS support split tenders across seeded `CASH/CARD/BANK/WALLET` with cash tendered/change; blank/zero desktop tender rows ignored. |
| FR-SAL-04 | Support customer selection, credit (Udhar) sales against credit limit, customer advance application, and walk-in cash sales. | Done | Customer selection/advance/credit, `credit_limit_exceeded`, `credit_requires_customer`, payment-less customer sales; verified in integration tests and UI smoke. |
| FR-SAL-05 | Post COGS and inventory at weighted average; reject sale when stock insufficient. | Done | Sales service checks cumulative stock, rejects insufficient stock, posts COGS/movement/journal atomically; tested. |
| FR-SAL-06 | Park/resume/void held carts without inventory or accounting effect. | Done | `/api/sales/holds` API and POS UI hold/resume/void; no stock/accounting posting until checkout; expiry/reuse guards; `FeatureWorkflowTests` and security workflow coverage. |
| FR-SAL-07 | Record operator, device, cash session and immutable document number on every sale. | Done (local attribution) | Authenticated operator, immutable numbering and cash session are recorded. Sales and held bills persist an optional validated `DeviceRegistrationId` or validated `X-Device-Registration-Id` context; desktop persists/sends its local device id and auto-selects the matching machine registration. Explicit invalid device ids fail; invalid/stale headers are ignored for attribution. Expenses record device linkage in request context/audit metadata because the entity has no device column. |
| FR-SAL-08 | Support sale returns/credit notes linked to original lines, restock or write-off choice, refund or customer credit, cumulative quantity limits. | Done | Sale return API/UI: cumulative quantity limits, restock/non-restock, capped external refund via `RefundMethodId` with excess customer credit or full customer credit when omitted, walk-in refund required, batch restock of sold allocations. Covered by `FeatureWorkflowTests` and `ReversalTransferAndBackupTests`. |
| FR-SAL-09 | Posted sale cannot be edited/deleted; corrections via returns/reversal with permission. | Done | Triggers/ORM guards on `Sales`/`SaleItems`; `/api/sales/{id}/reverse` requires `sales.cancel`, posts full return and marks sale `Reversed`; returns/reversal tested. |

### 2.6 Purchasing

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-PUR-01 | Record supplier purchases with supplier invoice number, batch/expiry info and multiple lines; reject duplicate supplier invoice per supplier. | Done | Purchase API/UI with supplier invoice, multiple lines, discounts/tax/tenders, batch number/manufacturing/expiry dates; duplicate returns 409/`supplier_invoice_duplicate`; `BatchTrackingTests`. |
| FR-PUR-02 | Support purchase discounts (line/invoice), tax and immediate/credit/advance settlement. | Done | `PurchaseCalculator`, settlement formula, supplier credit/advance, split tenders; tested. |
| FR-PUR-03 | Receipt increases inventory at actual carrying cost and blends weighted average. | Done | Purchase service posts inbound movements and blends weighted average; tested. |
| FR-PUR-04 | Purchase returns (debit notes) reduce stock at current average, credit supplier and record purchase price variance. | Done | `/api/purchases/{id}/returns` and Purchases UI post partial/full returns with cumulative quantity/stock checks, selected-batch relief, optional negotiated credit (capped at calculated return value, applied subtotal then tax, refund cap), supplier credit/refund recording and `4300` variance; `POST /api/purchase-returns/{id}/reverse` reverses returns with mirror entries. Covered by `FeatureWorkflowTests` and `BatchTrackingTests`. |
| FR-PUR-05 | Purchase and returns cannot be physically deleted; posted records immutable. | Done | Triggers and ORM guard; batch/return tables protected. |

### 2.7 Parties and credit

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-PAR-01 | Maintain customers and suppliers with contact details, credit limit, balance and soft deletion. | Partial | Customer/supplier list/create/edit API and desktop Parties UI; soft deletion UI/endpoint pending. |
| FR-PAR-02 | Maintain append-only customer/supplier subledgers with debit/credit and running balance; tie to control accounts. | Done (implemented workflows) | Subledgers, triggers, stored running balances written by sales/purchases/returns/payments; statements recompute chronological running balances for backdated/out-of-order entries; `WorkflowTests`/`DeferredWorkflowTests` assert control tie-out/trial balance and chronological statements. |
| FR-PAR-03 | Balance sign conventions: customer positive = owes store; supplier positive = store owes supplier. | Done | Documented and enforced in implemented workflows/UI display. |
| FR-PAR-04 | Support customer/supplier receipts, refunds and on-account payments. | Done (current workflows) | Customer receipts/advances, supplier payments, supplier refunds on purchase returns and standalone reversal of customer receipts/supplier payments are implemented; document-linked payments reverse through their owning document. |
| FR-PAR-05 | Support opening balances for parties. | Partial | Ledger `OpeningBalance` entry type exists; import workflow pending. |

### 2.8 Payments, cash and expenses

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-FIN-01 | Use one payments table for all external receipts/refunds with purpose, direction and party/document links. | Done (implemented workflows) | `Payments` schema/checks; unified write path for sale receipts/refunds, customer receipts, supplier/purchase payments; endpoints implemented. |
| FR-FIN-02 | Cash-drawer methods create linked immutable cash transactions and require an open cash session. | Done | Implemented across sales, sale returns, purchases, supplier payments, expenses; requires open session (`cash_session_required`). |
| FR-FIN-03 | Open/close cash sessions with opening float, expected cash, counted cash and difference. | Done | Cash API/UI; expected cash = sum drawer transactions, variance journal to `5200`, guards `insufficient_cash`/`cash_drawer_overdrawn`; tested and UI-smoke verified. |
| FR-FIN-04 | Record operating expenses by category/payment method with journal and optional cash transaction. | Done | `POST /api/expenses` and Cash & Expenses UI; cash expenses require drawer cash. Optional `expenseDateUtc` backdating requires existing open fiscal-period coverage (no auto-create, no future date) and posting writes in-app `EXPENSE_RECORDED` alerts to active store Owners; tested in `DeferredWorkflowTests`. |
| FR-FIN-05 | Every external payment/tender can be reversed with linked opposite payment; immutable original. | Done (current workflows) | Standalone customer receipt/supplier payment reversal via `/api/payments/{id}/reverse` with linked ledger/journal/cash rows and one-reversal uniqueness; sale/purchase/expense/purchase-return reversals cover document-linked payments. |

### 2.9 Double-entry accounting

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-ACC-01 | Maintain chart of accounts and fiscal periods; post only into open periods. | Done | System accounts `1000`-`6400` and open `FY{year}` seeded; services require an existing open period (no auto-create). Finance admin (`finance.manage`, Settings/API) manages account hierarchy and fiscal-period create/edit/close/reopen with system-account protection, duplicate-code/cycle guards, non-overlapping periods, closed-edit rejection, ordered close and reopen-overlap conflict; audited/tested. |
| FR-ACC-02 | Every financial posting creates one balanced journal with equal positive debits/credits and single-direction lines. | Done (implemented workflows) | Posting services construct/validate journals; `WorkflowTests` assert balanced entries/trial balance; zero-total documents skip journal. |
| FR-ACC-03 | Posted journal entries/lines immutable; corrections via reversal links. | Done (current workflows) | Triggers on `JournalLines`/header delete; reversal fields/indexes; sale, expense, standalone payment, supplier refund and purchase-return reversals create balanced mirror journals. |
| FR-ACC-04 | Customer and supplier control accounts reconcile to their subledgers, with party-tagged journal lines. | Done (implemented workflows) | Party-tagged AR/AP lines and ledgers written atomically; reconciliation asserted in workflow tests. |
| FR-ACC-05 | Source document fields link each journal to its originating business document. | Done (implemented workflows) | Journal entries store source document type/id/number; ledger/payment links populated. |
| FR-ACC-06 | Purchase price variance and cash over/short accounting treatment. | Done (approved demo defaults) / production sign-off | Accounts `4300` Purchase Price Variance and `5200` Cash Over/Short seeded and approved for the demo; cash variance and purchase-return variance journals implemented/tested; final production classification still needs accountant sign-off. |

### 2.10 Localization, printing and receipts

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-LOC-01 | Support English, Urdu and Sindhi with Unicode and RTL layout; seed languages. | Done | `Languages` seed + migration test; desktop switches all implemented screens and LTR/RTL flow direction, verified with loaded data. |
| FR-LOC-02 | No hardcoded user-facing text; all UI labels/messages come from localized resources. | Done (implemented screens) | Embedded `en/ur/sd` JSON catalogs (775 keys each, parity/referenced-key validation, hardcoded-placeholder scan); XAML labels use `LocalizedText`; new screens must maintain parity. |
| FR-LOC-03 | Store-defined localization overrides and localized product names/search. | Done | `LocalizedResources` admin API/UI (`settings.manage`), active override loading (`auth.session`), validation/upsert/audit and precedence; `ProductTranslations` save/display/search with fallback; category/payment-method names translated via `LocalizedResources` namespaces `CategoryName`/`PaymentMethodName` with bootstrap mapping and Settings preload/edit (`catalog.view`/`catalog.manage`); unit/integration/HTTP coverage. |
| FR-LOC-04 | Multilingual receipt templates and durable print job queue. | Done (physical transport pending) | Per-document/language HTML or JSON `{"body":"..."}` templates with `{{Placeholder}}` tokens and header/footer/paper-width settings; durable rendered `PrintJobs` with validated status transitions, copies, printer/device fields and desktop Settings/checkout wiring; physical spooler/ESC-POS output pending acceptance. |
| FR-LOC-05 | Print receipts/invoices with localized text, store details and tax numbers. | Partial | Localized on-screen receipt summary and durable rendered receipt payload/file generation implemented; physical printer output and Urdu/Sindhi shaping on target printers pending acceptance. |
| FR-LOC-06 | Consistent Urdu/Sindhi shaping/rendering across machines. | Partial / acceptance pending | Bundled OFL `NotoNastaliqUrdu-Variable.ttf` and `NotoNaskhArabic-Variable.ttf` are embedded for Urdu/Sindhi with licence docs; manual target-hardware shaping verification remains open. |

### 2.11 Numbering, documents and audit

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-DOC-01 | Allocate document numbers per branch/document type/series/period inside the posting transaction; rollback returns number; concurrent terminals cannot duplicate. | Done | `NumberSequenceAllocator` tests include rollback/concurrent allocations; posting services use it. |
| FR-DOC-02 | Support configurable prefix, padding (1-12), reset policy and period key. | Done (schema/tests) / Partial (admin UI) | `NumberSequences`; defaults yearly/padding 6/prefixes `INV-/SR-/PUR-/PR-/ADJ-/SC-/TR-/PAY-/EXP-/JV-/CS-`; admin UI pending. |
| FR-DOC-03 | Store readable document numbers and UUIDv7 ids; unique per branch/document type where applicable. | Done | Migration unique indexes; services populate; tests. |
| FR-DOC-04 | Historical document snapshots (names, units, prices, costs, taxes, document numbers). | Done (implemented workflows) | Line snapshot columns populated by sales/purchases/returns; ledger/movements carry document numbers/source links. |
| FR-DOC-05 | Optimistic concurrency via `RowVersion`; stale writes conflict rather than overwrite. | Done | Integration concurrency test; API maps `DbUpdateConcurrencyException` to 409/`concurrency_conflict`. |
| FR-DOC-06 | Idempotent retries for posting commands using idempotency keys. | Done | `IdempotencyMiddleware`, `IdempotencyKeys` hash/response store, 24h retention and HTTP coverage for replay/mismatch/concurrency/restart/expiry/in-progress/failed; desktop `ApiClient` sends a stable per-command key reused on transport retry, rotates for a new command and is covered by `ApiClientTests`. |

### 2.12 Reporting and receipts

| ID | Requirement | Status | Notes |
|---|---|---|---|
| FR-RPT-01 | Daily sales, sales by item/category, profit (sales - COGS), payment-method breakdown, discounts, returns. | Done / Partial | Dashboard KPIs + Reports overview with date filter: daily sales/returns, payment methods money in/out/net, top products net of posted return quantities/revenue using persisted invoice-discount allocation, gross profit, expenses/net profit; category breakdown/discount detail pending. |
| FR-RPT-02 | Customer/supplier statements and balances; ledger-to-control reconciliation. | Done (printable local HTML) | Party balances shown in Reports/dashboard receivables/payables; ledger-to-control asserted in tests. Customer/supplier statement endpoints/desktop show opening/closing balances and chronological recomputed running balances (correct for out-of-order backdated entries), with printable self-contained HTML under `MyDocuments\KiryanaPOS\Statements` including `lang`/`dir`; date validation/max range enforced. |
| FR-RPT-03 | Stock valuation, low stock, slow-moving, expiry and batch reports. | Done | Dashboard valuation/low-stock plus dedicated `/api/reports/stock`, `/api/reports/slow-moving`, `/api/reports/expiry` and `/api/inventory/batches/report`, desktop Reports sections and CSV export; `ReportTests` and `BatchTrackingTests`. |
| FR-RPT-04 | Cash session/drawer report and end-of-day summary. | Done (printable local HTML) | Cash page shows open/closed session state, expected cash, movements and expenses. Detailed `/api/reports/end-of-day?date=...` and Reports UI show sales/returns/profit, latest overlapping cash session with its actual open status, expected cash through end of date, payment methods, expenses, receivables/payables, inventory and low-stock items; printable self-contained HTML under `MyDocuments\KiryanaPOS\EndOfDay` with `lang`/`dir`. |
| FR-RPT-05 | Trial balance, profit & loss and balance sheet. | Done (reporting and manual close/reopen) / Partial (closing entries) | Journal-backed income statement, balance sheet, trial balance and CSV export implemented and reconciled in integration tests; fiscal period create/edit/close/reopen administration is implemented. Automatic retained-earnings/system period-end closing entries and opening-balance import remain future work. |
| FR-RPT-06 | Reprint receipts and invoices using snapshots and print history. | Done (physical output pending) | Historical line/unit/price snapshots, durable receipt templates/rendered payload history and desktop checkout print-job creation implemented; physical printer reprint and target-printer verification remain acceptance items. |

## 3. Non-functional requirements

| ID | Requirement | Target / verification | Status |
|---|---|---|---|
| NFR-01 | Data integrity | All multi-table financial/inventory changes atomic; DB constraints + triggers; integration tests. | Done for implemented workflows (`WorkflowTests`, `BusinessScenarioTests`, `FeatureWorkflowTests`, `ReversalTransferAndBackupTests`, `SecurityWorkflowTests`, `ConstraintTests`, `ImmutabilityAndNumberingTests`, `DeferredWorkflowTests`); 46 triggers cover append-only/delete, posted financial-field immutability, reversed-state finality and non-negative stock/batch balances; remaining cross-row invariants are service-enforced and tested. |
| NFR-02 | No floating point/decimal money persistence | Scan migrations/entities; unit tests for money math; integer focused UI formatters/parsers. | Done. |
| NFR-03 | Performance | Typical checkout posting well under 1 second on a modest store PC; WAL allows concurrent reads. | Partial: implemented posting is single short immediate transaction; formal benchmark pending. |
| NFR-04 | Offline operation | No internet required for single-PC use; local logs/files only. | Done for implemented API+desktop single-PC app. |
| NFR-05 | Zero licence cost | Every NuGet package license recorded and permissive. | Done (`docs/LICENSES.md`, 93 packages). |
| NFR-06 | Localization/RTL | All UI languages switch text and layout direction; no hardcoded UI text. | Done for implemented screens; future screens/receipts must maintain. |
| NFR-07 | Security | Hashed secrets, authorization, audit, loopback default until LAN auth; no secrets in logs/Git. | Partial: local auth, API checks, request/device attribution and expanded before/after audit implemented; LAN TLS/device trust and older summary-only admin payloads remain. |
| NFR-08 | Maintainability | Clean boundaries, conventions, docs, tests, `.editorconfig`; build with 0 warnings. | Done: Release build 0 warnings/0 errors; docs synced. |
| NFR-09 | Reproducibility | Pinned SDK/tool manifest/central package versions; migrations in source control. | Done. |
| NFR-10 | Backup/recovery | Documented backup method; restore test; no data loss on crash (WAL). | Done (verified manual/scheduled backup/restore with pre-restore copy, retention pruning, optional AES-256-GCM encryption and matching product-image media archive restore tested; target-hardware restore drill remains acceptance). |

## 4. Traceability summary

| Requirement area | Primary tables | Key implementation / tests |
|---|---|---|
| Catalog and units | `Products`, `ProductUnits`, `ProductBarcodes`, `ProductPrices`, `ProductBatches`, `ProductTranslations`, `ProductImages`, `LocalizedResources` | Filtered unique indexes `UX_ProductUnits_*`, `UX_ProductBarcodes_OnePrimary*`, `UX_ProductImages_OnePrimaryPerProduct`; `ConstraintTests`; `MoneyAndQuantityMathTests`; product API/UI smoke; opening stock workflow test; category/payment-method translation namespace tests in `DeferredWorkflowTests`. |
| Inventory | `StockBalances`, `StockMovements`, adjustment/count/transfer tables | Check constraints single direction/non-negative (`ConstraintTests`); append-only/delete and non-negative balance triggers (`ImmutabilityAndNumberingTests`, `DeferredWorkflowTests`); `WeightedAverageCostTests`; purchase/sale/return/adjustment/count workflow tests; transfer workflow and `1210` accounting in `ReversalTransferAndBackupTests`. |
| Sales/purchasing | `Sales`, `SaleItems`, `SaleReturns`, `SaleReturnItems`, `Purchases`, `PurchaseItems`, `PurchaseReturns`, `PurchaseReturnItems`, `HeldSales`, `HeldSaleItems` | Formula check constraints (`ConstraintTests`); delete and posted-financial/finality triggers; sale/purchase/sale-return `WorkflowTests` including duplicate invoice, credit limit, payment-less sale, overdraw guard; purchase returns/held bills/reversal `FeatureWorkflowTests` and scenario coverage; minimum-sale/backdating/device-link/notification tests in `DeferredWorkflowTests`. |
| Parties and finance | `Customers`, `Suppliers`, ledgers, `Payments`, `Accounts`, `FiscalPeriods`, `JournalEntries`, `JournalLines`, cash tables, `Expenses` | Ledger/payment/journal check constraints; journal balance/control tie-out tests in `WorkflowTests`; unique open cash session; cash session/expense/overdraw tests; chronological statements, date-aware EOD, finance hierarchy/period administration and reopened-period checks in `DeferredWorkflowTests`. |
| Numbering and concurrency | `NumberSequences`, audit fields, `RowVersion`, `AuditLogs` | `ImmutabilityAndNumberingTests` (RowVersion concurrency, padding/period/rollback, concurrent allocation uniqueness, trigger immutability); `WorkflowTests` numbering prefixes/rollback; correlation/device audit attribution in `SecurityWorkflowTests`. |
| Reports | Transactional tables/queries | `ReportService`, `DashboardDto`/`ReportOverviewDto`, statement/EOD DTOs; `WorkflowTests`/`ReportTests` dashboard/report totals and trial balance balance; `DeferredWorkflowTests` statements and historical EOD; desktop printable HTML/CSV mapping and localization-key tests. |
| Localization | `Languages`, `LocalizedResources`, `ReceiptTemplates`, `ProductTranslations`, Desktop JSON catalogs | Migration seed/language test; `LocalizationManager`/`LocalizedText`; catalog parity/referenced-key validator (775 keys each); category/payment-method translation API/bootstrap/Settings mapping tests; UI smoke EN/UR/SD switching with loaded data and RTL. |
| Documentation | all docs | `SchemaTests` verifies 66 tables and 46 triggers; `DocumentationTests` verifies `DATABASE.md` documents all 66 migrated tables exactly once and `ERD.md` defines an entity block for every table. |

## 5. Deferred/out-of-scope for the current milestone (explicit)

- LAN/TLS binding, device-trust enforcement, network rate limiting and target-hardware multi-terminal stress/acceptance testing. Startup rejects non-loopback configured URLs and runtime non-loopback requests return `403 loopback_only`; LAN use is not approved.
- Physical printer/spooler/ESC-POS output, target-printer verification and manual target-hardware verification of the bundled Urdu/Sindhi fonts (durable templates/rendered print jobs, printable HTML statements/EOD and embedded font resources are implemented).
- Cloud sync/PostgreSQL implementation, sync conflict resolution and data import/export.
- Remaining admin/accounting extensions: automatic period-end closing/retained-earnings entries, category hierarchy/soft-delete management, explicit party soft-delete UI/endpoint, opening-balance import and shared-admin report category/discount detail.
- Production policy sign-offs beyond approved single-PC demo defaults: tax-inclusive/recoverable-tax model/rates, final chart-of-accounts/variance classification, per-branch vs store-wide credit limits, backdated policy beyond the existing open period, negative-stock authorization and wholesale/minimum-sale policy changes.
- Target-hardware GUI/RTL manual acceptance, Windows installer/service startup and restore drills; cross-row SQLite triggers for service-level invariants and full before/after audit payloads for older admin actions.

## 6. Definition of done for deferred milestones

1. Authentication/authorization, password hashing, loopback guards and transition from setup-pending Owner seed remain implemented and tested; API remains loopback-only until LAN/TLS/device trust policy is explicitly implemented and tested.
2. Any remaining deferred workflow (sync if approved, device/enrollment extensions, notification/report/admin extensions) posts inside `BEGIN IMMEDIATE` with atomic journals, stock/batch movements, ledgers, cash rows, audit entries, idempotency and RowVersion handling plus integration tests.
3. `BUSINESS_RULES.md` section 18 tests pass for every implemented/deferred workflow, including ledger/control tie-outs, rollback atomicity, overdraw guards and concurrency.
4. Open accounting/tax/product decisions (ADR-020/021/027/028/029/030/031/035/038) needed for production sign-off are resolved and recorded in `DECISIONS.md`.
5. Target-hardware UI/RTL, physical receipt printing, Windows installer/service startup, restore drills and LAN deployment remain release acceptance gates before production use; a product owner/accountant sign-off checklist is recorded.
