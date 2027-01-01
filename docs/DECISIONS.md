# Architecture and Product Decisions

Status values: **Accepted & implemented** (in this milestone), **Accepted, not yet implemented** (schema/design fixed, workflow pending), **Proposed** (needs confirmation), **Open** (unresolved).

| ADR | Decision | Status |
|---|---|---|
| 001 | Zero-cost, open-source-only technology stack | Accepted & implemented |
| 002 | Clean Architecture with six source projects | Accepted & implemented |
| 003 | .NET 10 LTS and pinned SDK/toolchain | Accepted & implemented |
| 004 | Avalonia 12.2.2 + CommunityToolkit.Mvvm for Desktop | Accepted & implemented; fallback noted |
| 005 | SQLite host-only access; loopback API by default | Accepted & implemented with startup URL guard and runtime non-loopback rejection; LAN policy open |
| 006 | EF Core 10 + SQLite, WAL, immediate write transactions | Accepted & implemented |
| 007 | UUIDv7 application-generated identifiers | Accepted & implemented |
| 008 | Scaled integer money, quantity and costing; no decimal/float persistence | Accepted & implemented |
| 009 | UTC timestamps stored as ticks; DateOnly as ISO text | Accepted & implemented |
| 010 | Modular schema with metadata and sync tables | Accepted & implemented (66 current tables) |
| 011 | Base types, audit foreign keys and RowVersion concurrency | Accepted & implemented |
| 012 | Soft deletion for masters, never for transactions | Accepted & implemented |
| 013 | Immutable posted records enforced by ORM and SQLite triggers | Accepted & implemented |
| 014 | Weighted-average perpetual inventory; every change is a StockMovement | Accepted & implemented in schema/math and workflows (purchases, purchase returns, sales, sale returns, opening stock, adjustments/counts, inter-branch transfers, batch/expiry FEFO) |
| 015 | Transaction-bound document numbering with rollback safety | Accepted & implemented |
| 016 | Double-entry journals and party subledgers tied to control accounts | Accepted & implemented for current workflows including transfers through `1210`, standalone payment reversal, expense reversal and purchase-return reversal |
| 017 | Sales/purchase settlement model: Paid + AdvanceApplied + Credit | Accepted & implemented in schema and workflows |
| 018 | One unified Payments table plus CashTransactions for cash methods | Accepted & implemented |
| 019 | Historical document snapshots and configurable localized resources | Accepted & implemented: snapshots populated in workflows; receipt templates and durable print jobs, product translations and localized-resource override administration implemented |
| 020 | Integer basis-point tax and rounding rules | Approved demo defaults implemented (tax-exclusive sales at current configured rates; purchase tax capitalized; per-line tax); final production tax model open |
| 021 | Decimal-free weighted-average cost with purchase-return variance | Accepted & implemented in schema/math/workflow; final variance/refund policy needs accountant sign-off |
| 022 | Dependency licence gate: MIT/Apache-2.0/BSD only, no paid controls | Accepted & verified |
| 023 | Serilog + ProblemDetails + Swagger in Development | Accepted & implemented |
| 024 | Embedded JSON localization catalogs (en/ur/sd), RTL support | Accepted & implemented with 775-key catalogs, store overrides, product/category/payment-method translations and bundled OFL Noto fonts; manual target-hardware shaping acceptance open |
| 025 | API startup applies migrations by default; single host deployment | Accepted & implemented |
| 026 | Legacy NuGet package choices: Avalonia, Serilog, xUnit | Decided; review triggers noted |
| 027 | Password hashing and local bearer-session authentication | Accepted & implemented; LAN transport remains open |
| 028 | Tax scope, inclusive/exclusive pricing and tax accounts | Approved demo default: tax-exclusive/current configured rates; production accountant sign-off open |
| 029 | Chart-of-accounts codes and variance/cash-over-short classification | Seeded `4300`/`5200` demo defaults approved; production accountant sign-off open |
| 030 | Backup/restore automation and encryption at rest | Accepted & implemented: verified manual/scheduled backups, retention, optional AES-256-GCM encryption, pre-restore protection and matching product-image media archive; target-hardware restore drill still release acceptance |
| 031 | Receipt template JSON format and print transports | Accepted & implemented for HTML/JSON placeholder templates and durable print jobs; physical printer/spooler transport remains environment acceptance |
| 032 | Sync architecture and PostgreSQL migration strategy | Future/deferred |
| 033 | First-run Owner setup and idempotent baseline seed | Accepted & implemented |
| 034 | Cash-drawer availability guard and close-session negative-cash rule | Accepted & implemented |
| 035 | Sale-return refund/credit and restock policy | Accepted & implemented: capped external refunds, excess customer credit, batch-restocked returns |
| 036 | Desktop shell caching, bootstrap refresh, connection banner and localization | Accepted & implemented |
| 037 | Held bills and full sale reversal | Accepted & implemented |
| 038 | Purchase returns at current weighted average with `4300` variance posting | Accepted & implemented including negotiated credits/refund cap/reversal; final variance classification needs accountant sign-off |
| 039 | Batch/expiry tracking with FEFO allocation | Accepted & implemented across receipts, issues, returns, adjustments, counts and transfers |
| 040 | Desktop transport retry with stable idempotency keys | Accepted & implemented with unit tests |
| 041 | Local device registration and durable in-app notification logs | Accepted & implemented (local attribution only; external channels rejected; LAN trust enforcement still open) |
| 042 | Stock/slow-moving/expiry reports | Accepted & implemented in API, desktop and CSV export |
| 043 | Transfer cancellation and partial receipt | Accepted & implemented over existing schema (`TransferStatus.Partial`, derived receipts, proportional cost, source restore) |
| 044 | Effective-dated price history and product translations | Accepted & implemented using `ProductPrices`/`ProductTranslations`; minimum-sale enforcement added under ADR-050, `Wholesale` reference-only for demo |
| 045 | Local product image storage and validation | Accepted & implemented using `ProductImages` plus local `media/` files (JPEG/PNG/WebP, 2 MB, SHA-256, single primary) |
| 046 | Store localization overrides and bundled fonts | Accepted & implemented using `LocalizedResources` and OFL Noto variable fonts; manual shaping acceptance pending |
| 047 | Desktop POS unit-price override | Accepted & implemented over existing sale-line override and `sales.price.override`; minimum-sale check enforced in ADR-050 |
| 048 | Backup media archive sidecar | Accepted & implemented: matching `.media` ZIP sidecar (encrypted when configured), retained/deleted with backup, validated/extracted and swapped on restore over existing schema |
| 049 | Approved single-PC demo policy defaults | Accepted for client demonstration; production sign-off items listed in open-decision summary |
| 050 | Deferred workflow closure with existing schema plus additive consistency triggers | Accepted & implemented: translations, notifications, backdating/open-period enforcement, device linkage, statements/EOD, finance admin, 15 consistency triggers |

---

### ADR-001: Zero-cost, open-source-only technology stack

**Context:** The product must be commercially usable without paid SDKs, component suites, hosted services or mandatory subscriptions. Many POS UI suites and reporting controls are commercial.

**Decision:** Restrict dependencies to free/open-source licences that permit commercial use. Use .NET 10, Avalonia (MIT), CommunityToolkit.Mvvm (MIT), EF Core/SQLite (MIT/Apache-2.0; SQLite public domain), Serilog (Apache-2.0), Swashbuckle (MIT) and xUnit (Apache-2.0). Do not use Avalonia Plus/Pro/Enterprise, DevExpress/Telerik/Syncfusion commercial controls, paid SDKs or paid cloud APIs.

**Consequences:** Every package restoration is auditable in `docs/LICENSES.md`; no licence fees. Some premium controls (advanced data grids, schedulers) are unavailable; build equivalent screens with open controls or native Avalonia primitives. The VS Code recommendation excludes proprietary C# Dev Kit (the open-source C# extension/base language support can be used if needed).

### ADR-002: Clean Architecture with six source projects

**Context:** Business rules must be independent of UI and database technology so tests and future PostgreSQL/sync targets are possible.

**Decision:** `Domain`, `Application`, `Infrastructure`, `Api`, `Desktop`, `Contracts`; two test projects. Dependencies point inward to Domain. Desktop uses HTTP/DTOs only; Infrastructure depends on Application/Domain; Api is composition root. Application defines service abstractions, `AppException`, discount allocation and integer sale/purchase calculators; Infrastructure provides the transactional service implementations.

**Consequences:** A few more projects and DTO mappings, but business rules remain testable and the UI cannot bypass the application boundary.

### ADR-003: .NET 10 LTS and pinned SDK/toolchain

**Decision:** Target `net10.0`; pin .NET SDK `10.0.401` in `global.json` (roll-forward disabled unless changed deliberately); pin NuGet versions centrally in `Directory.Packages.props`; include local tool manifest `dotnet-tools.json` with `dotnet-ef` 10.0.16.

**Consequences:** Reproducible builds. Upgrading requires deliberate version edits and test runs.

### ADR-004: Avalonia 12.2.2 + CommunityToolkit.Mvvm for Desktop

**Context:** The Desktop app needs a free, cross-platform, XAML/MVVM UI framework with RTL support.

**Decision:** Use Avalonia 12.2.2 packages (`Avalonia.Desktop`, `Avalonia.Themes.Fluent`) and CommunityToolkit.Mvvm 8.4.2. Keep `11.3.24` as a fallback if a real API incompatibility appears during desktop feature work. The full desktop application builds and smokes with 0 warnings/errors on 12.2.2.

**Consequences:** Free/MIT UI stack with RTL layout support and no premium controls. Avalonia 12 is newer than the widely documented 11.x line; confirm control APIs during UI milestone.

### ADR-005: SQLite host-only access and loopback binding first

**Context:** SQLite is ideal for a single-PC offline POS but unsafe when multiple machines open the same file on a network share. LAN terminals need concurrency control.

**Decision:** Only the host API process opens the SQLite file. Desktop terminals talk HTTP to the API. Default API binding is `http://127.0.0.1:5187` (loopback). Startup rejects any configured non-loopback `Urls`, and runtime middleware rejects non-loopback remote IPs with `403 loopback_only`. Authentication and API permissions are implemented, but LAN binding (`0.0.0.0` or a specific LAN IP) remains forbidden until TLS/trust, device trust enforcement and firewall/deployment guidance are in place. Desktop `ApiClient` defaults to the same local URL and honors `KIRYANA_API_URL`.

**Consequences:** Single-PC mode works fully offline today (API + desktop application). LAN mode requires host startup plus auth work before exposing the service. Never place the DB file on SMB/NFS.

### ADR-006: EF Core 10 + SQLite, WAL, immediate write transactions

**Decision:** Use `Microsoft.EntityFrameworkCore.Sqlite` 10.0.16 with migrations; WAL journal mode; foreign keys ON. Expose `SqliteTransactionManager.BeginImmediateAsync` issuing `BEGIN IMMEDIATE`. Stock checks, weighted-average calculations, running balances, numbering and posting occur under that write lock.

**Consequences:** Serialized writes prevent lost updates and overselling across terminals on one host. Readers remain concurrent under WAL. Long transactions would hurt throughput; keep posting work short and avoid external I/O inside a transaction.

### ADR-007: UUIDv7 identifiers

**Context:** Terminals should be able to generate globally unique IDs while offline; IDs should sort reasonably by creation time and not expose sequential integers.

**Decision:** All entity PKs are `Guid` generated by `Guid.CreateVersion7()` in the application; SQLite stores them as TEXT. `Languages.Code` is the natural-key exception. `Guid.CreateVersion7()` is also used for `SecurityStamp` and `TokenFamilyId`.

**Consequences:** Globally unique, time-ordered IDs. Indexes are larger than integer PKs, acceptable at kiryana store volumes.

### ADR-008: Scaled integer money, quantity and costing

**Context:** Floating point causes accounting drift; `decimal` persistence/translation in SQLite is also not chosen here.

**Decision:** Persist money as `long` paisa, quantities as `long` milli-units (scale 3), weighted-average cost as `long` micro-paisa per one base unit, tax rates as `int` basis points. Compute with integer/`Int128` helpers and half-away-from-zero rounding. Unit tests cover formulas; no `decimal`/`REAL` money or quantity columns exist.

**Consequences:** Deterministic arithmetic and exact checks. Every multiplication/division boundary must follow the documented rounding order; UI formatting converts integers for display only.

### ADR-009: UTC timestamps stored as ticks; DateOnly as ISO text

**Context:** EF Core SQLite cannot translate `ORDER BY` on default `DateTimeOffset` text columns (throws `SQLite does not support expressions of type 'DateTimeOffset' in ORDER BY clauses`). Using text timestamps risks inconsistent offsets.

**Decision:** Convert every `DateTimeOffset` through `UtcDateTimeOffsetConverter` to `long` UTC ticks in the database; all values represent UTC. Keep `DateOnly` as ISO text for dates. Store `Stores.TimeZoneId` for display conversion.

**Consequences:** Sortable, consistent timestamps and working EF queries. Raw SQL readers must know ticks are integers; migrations must not reintroduce default DateTimeOffset columns.

### ADR-010: Modular schema with metadata and sync tables

**Decision:** Eight modules (Core 13, Catalog 10, Inventory 8, Sales 6, Purchasing 4, Parties 4, Finance 11, System 9). Include metadata/support tables beyond the original brief: `Languages`, `LocalizedResources`, `ReceiptTemplates`, `ProductTranslations`, `StockTransfers`, `StockTransferItems`, `FiscalPeriods`, `SyncConflicts`, `IdempotencyKeys`, `BackupHistories`, `PrintJobs`, `DeviceRegistrations`, etc.

**Consequences:** Covers offline/LAN, zero-cost localization, printing, backup audit and future sync without schema churn. Some tables are intentionally unused in this milestone (see `DATABASE.md` section 8).

### ADR-011: Base types, audit foreign keys and RowVersion

**Decision:** `Entity` (`Id`), `AuditableEntity` (+ `CreatedAtUtc`, `CreatedByUserId`, `UpdatedAtUtc`, `UpdatedByUserId`, `RowVersion`), `SoftDeletableEntity` (+ `IsDeleted`, `DeletedAtUtc`, `DeletedByUserId`). Mutable audited entities get optional restrictive FKs for created/updated/deleted-by users automatically. `SaveChanges` fills timestamps and increments `RowVersion`; EF concurrency tokens protect mutable rows.

**Consequences:** Consistent audit metadata and optimistic concurrency. Append-only ledgers don't inherit audit columns and configure their creator fields manually.

### ADR-012: Soft deletion for masters only

**Decision:** Masters (`Branches`, `Products`, `Customers`, `Suppliers`, `Accounts`, `PaymentMethods`, `Roles`, `Users`, etc.) use soft delete. Financial/inventory transactions never do. Filtered unique indexes account for `IsDeleted` where reuse matters (e.g. branch head office, default receipt templates); most natural codes remain unique.

**Consequences:** History is never cascade-deleted; deletion is an update requiring authorization. Existing queries must filter `IsDeleted = 0` by default.

### ADR-013: Immutable posted records enforced by ORM and triggers

**Decision:** Append-only tables (`StockMovements`, customer/supplier ledgers, `JournalLines`, `AuditLogs`, `CashTransactions`, all sale/purchase/return item tables) have `BEFORE UPDATE`/`BEFORE DELETE` triggers raising ABORT. Headers (`Sales`, `SaleReturns`, `Purchases`, `PurchaseReturns`, `Payments`, `Expenses`, `JournalEntries`) and `StockBalances` have delete-block triggers; draft-only headers (`StockAdjustments`, `StockCounts`, `StockTransfers`) block deletion once not Draft. EF `SaveChanges` also rejects deletes of protected types. The initial 31 triggers are extended by 15 additive triggers in ADR-050 for posted financial fields, reversed-state finality and non-negative stock/batch quantities, for 46 total.

**Consequences:** Direct SQL cannot rewrite ledger history. Header status updates (e.g. posting/reversal flags) remain possible by design; application rules forbid editing economic fields. Corrections use linked opposite entries (unique filtered reversal indexes).

### ADR-014: Weighted-average perpetual inventory

**Decision:** Maintain branch/product `StockBalances` (quantity, average cost, reorder level) updated only alongside a `StockMovement`. Purchases/openings/returns-in use actual cost or original sale cost; issues and purchase returns use current average; sale returns restore original cost; stock adjustments/counts and transfers use current weighted-average cost. No negative stock. Algorithm implemented in `WeightedAverageCost` and unit-tested; product opening stock, purchases, purchase returns, sales, sale returns, stock adjustments, physical counts and inter-branch transfer dispatch/receive post stock movements atomically with checks. Transfers between branches use `1210 Inventory In Transit` until receipt. Batch/expiry-tracked products maintain per-branch `ProductBatches` quantities alongside movements, with FEFO allocation and explicit batch selection preserved through returns, reversals, adjustments, counts and transfers (ADR-039).

**Consequences:** Real-time COGS/inventory value without layers; purchase returns can create price variance. Batch/expiry tracking is additive and does not replace product-level valuation. Workflow layer enforces transactionality, stock checks and batch consistency for implemented postings.

### ADR-015: Transaction-bound document numbering

**Decision:** `NumberSequences` keyed by `(BranchId, DocumentType, SeriesCode, PeriodKey)`; allocator requires an active EF transaction, increments `NextNumber` and `RowVersion`, saves in the caller's transaction; rollback returns the number. Format `Prefix + PeriodKey + "-" + paddedNumber` (with conditional dash). Integration tests cover sequential, rollback and concurrent allocation.

**Consequences:** Gap-free committed numbers per sequence, no duplicates across terminals; lock is held during the business transaction. Gaps do not occur from rollbacks, only if a committed number's document is later deleted (which is prohibited for posted documents).

### ADR-016: Double-entry journals and party subledgers tied to control accounts

**Decision:** Every financial posting creates a balanced `JournalEntry`/`JournalLine` set (header check enforces equal positive totals; lines enforce single direction). `CustomerLedgerEntries` and `SupplierLedgerEntries` are append-only subledgers with running balances; `Customers.BalancePaisa`/`Suppliers.BalancePaisa` are their concurrency-protected projections. AR/AP control `JournalLines` carry optional `CustomerId`/`SupplierId`. Source-document fields and `JournalEntryId` on ledger rows provide traceability.

**Consequences:** Complete audit trail and trial balance. Implemented posting services construct balanced journals, write party ledgers and reconcile trial balance/control tie-outs in workflow tests; system accounts `1000`-`6400` are seeded including `1210 Inventory In Transit`. A zero-value document cannot have a journal (header total must be positive) - the posting rules call this out explicitly. Inter-branch transfers, standalone payment reversals, expense reversals and purchase-return reversals follow the same balanced-journal rules and are covered by integration tests; future workflows must continue to do so.

### ADR-017: Settlement formula Paid + AdvanceApplied + Credit = GrandTotal

**Decision:** Sales and purchases store `GrandTotalPaisa`, `PaidTotalPaisa` (external `Payments` only), `AdvanceAppliedPaisa` (consumes party credit balance) and `CreditPaisa` (changes party balance). Check constraints enforce the formula. For identified customers/suppliers, the subledger debits/credits the full invoice and offsets only external payments, so advance application is implicit in the running balance - no payment row or separate ledger row. Derived rules are detailed in `BUSINESS_RULES.md` sections 4-8.

**Consequences:** Clean distinction between cash movement, credit consumption and new receivable/payable. Credit requires a customer on sales (DB check). Sales and purchase services validate projected credit against store-wide party credit limit (`credit_limit_exceeded`), enforce `credit_requires_customer`, and compute `AdvanceApplied` from current party balance inside the immediate transaction. Desktop permits blank/zero tender rows and payment-less customer sales when credit/advance covers the sale.

### ADR-018: Unified Payments table plus CashTransactions for cash methods

**Decision:** One `Payments` table with `Purpose`, `Direction`, method, optional links to customer/supplier/sale/sale-return/purchase/purchase-return and status/reversal link handles every external tender/refund. Check constraints enforce purpose/direction pairs and positive amount. Cash-drawer methods (`PaymentMethod.IsCashDrawer`) additionally create linked immutable `CashTransactions` in an open `CashSession`; expenses do not create `Payments` rows but create `CashTransactions` when paid in cash.

**Consequences:** One ledger interface for tenders and refunds, consistent reporting by method/purpose. Current workflows create payments for sale receipts/refunds, customer receipts, supplier payments, supplier refunds and purchase payments; expense cash-outs create `CashTransactions` without `Payments`. Some purpose/party combinations are structurally possible at DB level and are validated in the application layer. Standalone customer receipts/supplier payments can be reversed through linked opposite payments with mirrored ledger/journal/cash rows; document-linked payments reverse with their owning document.

### ADR-019: Historical document snapshots and localized resources

**Decision:** Transaction lines store product name, unit name, barcode, conversion factors, price/cost, tax rate and amounts at time of posting; documents store document numbers and optional document-number snapshots in downstream rows (`StockMovements`, ledgers, `CashTransactions`, `PrintJobs`). `ReceiptTemplates.TemplateBody` stores either an HTML body or JSON `{"body":"..."}` with `{{Placeholder}}` tokens, keyed by language and document type; `PrintJobs` stores the fully rendered HTML payload, status/attempt history, copies, printer name and optional trusted-device link. `ProductTranslations` holds active-language product names/display fallback and `LocalizedResources` holds store-defined override rows administered through settings and loaded after sign-in.

**Consequences:** Reprints and history remain accurate after master edits; implemented workflow lines populate product/unit price/cost/tax snapshots and documents store readable numbers. Desktop text uses embedded catalogs plus active store overrides; receipt templates/durable print rendering, translations (including category/payment-method names via ADR-049/050) and override administration are implemented, while physical print transport and target-hardware acceptance remain deferred/open.

### ADR-020: Integer basis-point tax and rounding **[partially open]**

**Decision:** `Product.TaxRateBasisPoints` (0..10000) and line snapshots; `TaxPaisa = round(Net * bp / 10000)` per line with half-away-from-zero; invoice tax = sum of line taxes. Tax fields are separate from net and gross on all documents.

**Open:** inclusive vs exclusive retail pricing, default tax rates, recoverable purchase tax, invoice-discount effect on taxable base, and tax accounts. Until confirmed, implemented calculators use tax-exclusive retail pricing, per-line tax on discounted net, non-recoverable purchase tax capitalized into inventory, and invoice discount allocated by line net via largest-remainder as documented working assumptions.

### ADR-021: Weighted-average costing with purchase-return variance

**Decision:** Purchases capitalize actual cost (including non-recoverable tax and allocated invoice discounts); sales/purchase returns issue at current weighted-average cost except sale returns that restock at original sale cost. Purchase return header stores `InventoryValueRemovedPaisa` at current average and `PurchasePriceVariancePaisa = GrandTotalPaisa - InventoryValueRemovedPaisa`. Checks enforce all formulas.

**Consequences:** Economic cost differences from supplier returns are transparent, including negotiated supplier credits that reduce the credit below the calculated return value and therefore change `GrandTotal`/variance directly. System account `4300` Purchase Price Variance is seeded as a working default; purchase-return posting is implemented and tested (ADR-038) while final classification needs accountant sign-off (ADR-029).

### ADR-022: Dependency licence gate

**Decision:** Every direct/transitive NuGet dependency must be MIT, Apache-2.0, BSD or similarly permissive, commercially usable without fees. `docs/LICENSES.md` records the audit from NuGet metadata/nuspec files. The build/CI (when added) should fail or flag new dependencies not in the allow-list until manually reviewed.

**Verified:** 93 distinct restored packages: 71 MIT, 21 Apache-2.0, 1 BSD-3-Clause (`Avalonia.Angle.Windows.Natives`); Apache-2.0 includes `xunit.abstractions` via legacy `licenseUrl`. SQLite bundled native engine is public domain. No GPL/AGPL/paid licences.

### ADR-023: Serilog + ProblemDetails + Swagger

**Decision:** Serilog.AspNetCore 10.0.0 with Console/File sinks and rolling logs; built-in `AddProblemDetails`/`UseExceptionHandler`/`UseStatusCodePages` for RFC 7807 errors; Swashbuckle 11.0.1 with Swagger UI enabled only in Development; health endpoints live/ready. Log files live under API `logs/` (gitignored).

**Consequences:** Production does not expose Swagger UI. Future API endpoints must use ProblemDetails consistently and avoid leaking stack traces/internal SQL details.

### ADR-024: Localization catalogs and RTL

**Decision:** Embedded JSON catalogs per language in Desktop (`en`, `ur`, `sd`; 775 keys each with key/placeholder parity and referenced-key validation), loaded by `LocalizationService`/`LocalizationManager` through `LocalizedText`; XAML labels/placeholders use localization (shell brand `K`/`KiryanaPOS` remains a brand identifier). Language switch updates all bound text and sets `FlowDirection` RTL for `ur`/`sd`, LTR for `en` while preserving loaded page data. Server machine error codes are mapped to localized `Error.*` keys. Database seeds corresponding `Languages` rows and provides translation/override tables; receipts and print jobs capture language.

**Consequences:** Adding a UI language requires a catalog and `LanguageOption`; store-custom text uses active `LocalizedResources` overrides with requested-language override -> requested catalog -> default-language override -> default catalog precedence. Full resource coverage for implemented screens is enforced by catalog validation; future screens/receipts must maintain parity. Bundled OFL Noto Nastaliq Urdu and Noto Naskh Arabic fonts are embedded; manual shaping acceptance on target hardware remains pending.

### ADR-025: Migrations at startup; single host deployment

**Decision:** `DatabaseInitializer` applies pending migrations and PRAGMAs at API startup when `Database:ApplyMigrationsOnStartup` is true (default) and calls the idempotent `StoreSetupSeeder` to create the local baseline if absent. Only the host API accesses SQLite; the default connection string and bind address are local. `Data Source` defaults to `App_Data/kiryana.db`, logs to `logs/`.

**Consequences:** Single-PC startup is zero-configuration. In a future multi-process/LAN host, migration at startup must remain single-instance (avoid racing app instances); configuration flag allows turning it off.

### ADR-026: Package-line choices under review

**Decision:** Use central package versions currently pinned: EF Core/Design/Sqlite 10.0.16, Serilog.AspNetCore 10.0.0, Serilog.Sinks.Console 6.1.2, Serilog.Sinks.File 8.0.0, Swashbuckle.AspNetCore 11.0.1, Avalonia 12.2.2, CommunityToolkit.Mvvm 8.4.2, xunit 2.9.3, xunit.runner.visualstudio 3.1.5, Microsoft.NET.Test.Sdk 18.13.0. The project currently builds with these versions. Avalonia 11.3.24 is the fallback; newer Serilog.AspNetCore 11.x may be considered later after checking its dependency licence/compatibility.

**Consequences:** Pinned restore is reproducible. Version bumps require rebuilding/testing and updating `LICENSES.md`.

### ADR-027: Password hashing and authentication **[ACCEPTED & IMPLEMENTED]**

**Context:** The service needs first-run local Owner setup, local authentication and backend permission enforcement without a paid identity provider.

**Options (all free/open source):** ASP.NET Core Identity's `PasswordHasher<T>` (built into the shared framework, PBKDF2, MIT/.NET licence) with a simple custom user store; or a free OSS Argon2 library. JWT bearer tokens (built-in) vs cookie+refresh token sessions. PIN hashing for quick unlock.

**Decision:** Use ASP.NET Core Identity `PasswordHasher<User>` (PBKDF2) with a custom user store. First-run Owner setup replaces the old sentinel hash with a password chosen locally; no universal password is seeded. Login issues a random 256-bit opaque bearer token and stores only its SHA-256 hash in `UserSessions.RefreshTokenHash`. Sessions expire after 12 hours or 30 minutes idle. Five failed attempts trigger a 15-minute lockout. Logout, password changes, cashier password reset and deactivation revoke sessions. No refresh endpoint is currently used; users sign in again after expiry. PIN login is deferred.

**Consequences:** Business endpoints require authenticated sessions and explicit permission metadata. Role plus per-user overrides are evaluated by the API. LAN is still prohibited because TLS, device trust and deployment controls are not implemented (ADR-005).

### ADR-028: Tax scope and inclusive/exclusive pricing **[OPEN]**

See ADR-020. Needs product owner/accountant input: sales tax registration, rate(s), inclusive pricing, purchase input tax, further/withholding tax. Schema does not change for inclusive vs exclusive (fields Net/Tax/Gross exist), but formulas and receipts do.

### ADR-029: Chart of accounts and variance classification **[PROPOSED]**

**Implemented working defaults:** Seed system accounts `1000`-`6400` listed in `BUSINESS_RULES.md` section 13.2, including `4300` Purchase Price Variance and `5200` Cash Over/Short treated as an expense-normal account for shortages and credit for overages. These codes/names are active seed defaults so current workflows can post balanced journals; final classification/renumbering still needs store/accountant approval.

### ADR-030: Backup/restore, scheduling, retention and encryption **[ACCEPTED & IMPLEMENTED]**

**Decision:** `BackupService` uses the SQLite online backup API to a configured `Backup:Directory` (default `backups` next to the database), verifies SHA-256, records `BackupHistories` and checks path containment. Restore requires a Verified/Completed backup, always creates a `PreRestore` safety backup first, closes connections/pools, restores through the SQLite backup API, re-runs migrations, clears the EF tracker, re-ensures history rows and writes a `backup.restore` audit entry. Policy is configuration-driven under `Backup:*`: `ScheduleEnabled`, `ScheduleIntervalMinutes`, `RetentionDays`, `RetentionCount` and optional `EncryptionKey`. `BackupSchedulerService` polls the shared due-check path; manual and scheduled backups use one implementation. Retention prunes expired/non-retained backups while protecting pre-restore source backups. When `EncryptionKey` is configured, backup files are written with an authenticated AES-256-GCM chunked envelope (`.enc`); restore requires the matching key (`backup_encryption_key_missing` otherwise) and pre-restore backups inherit encryption when configured. Every backup also writes a matching `<backup-file>.media` ZIP sidecar of the local `media/` product-image tree (encrypted with the same key when configured); see ADR-048. `GET /api/backups/policy` and `POST /api/backups/scheduled/run` expose policy/due execution.

**Consequences:** Backups are protected in transit/at rest if the operator configures and separately safeguards `Backup:EncryptionKey`; losing the key makes encrypted backups unrecoverable. A manual/automated backup/restore/retention/encryption/media-archive round-trip is covered; target-hardware restore drills remain release acceptance.

### ADR-031: Receipt templates and durable print jobs **[ACCEPTED & IMPLEMENTED; PHYSICAL TRANSPORT PENDING]**

**Decision:** `ReceiptTemplates` stores code, name, document type (`SaleReceipt`, `SaleReturnReceipt`, `PurchaseReceipt`, `PaymentReceipt`), active language, `PaperWidthMm` (58 or 80), header/footer overrides and `TemplateBody` as HTML or JSON `{"body":"<html...>"}` with `{{Placeholder}}` tokens for store/document/party/totals/items/payments. Default templates are unique per store/document type/language. `PrintService` renders the selected/default template using current document snapshots into a persisted `PrintJob` (rendered payload up to 16,000 chars, copies 1–10, optional printer name/trusted device, language) with status transitions `Pending -> Printing/Printed/Failed/Cancelled` and `Failed -> Pending/Printing/Printed/Cancelled`, attempt counts and error text. Jobs store the document number snapshot and rendered payload for reprint/audit. The desktop creates a durable job for completed sales, persists its rendered payload and opens the receipt file after marking `Printing`; Settings manages templates/jobs.

**Consequences:** Reprints do not depend on mutating source documents and print failures are auditable/retryable. Physical transport (Windows spooler/ESC-POS) and printer output verification including Urdu/Sindhi shaping remain target-hardware acceptance items; JSON schema versioning beyond `{"body":...}` is intentionally minimal and additive.

### ADR-032: Sync architecture **[DEFERRED]**

Tables `SyncQueue`, `SyncHistories`, `SyncConflicts`, `IdempotencyKeys` and UUIDv7 IDs prepare for future cloud sync. Target: host API syncs through an outbox to a cloud/PostgreSQL service; no terminal talks to cloud directly in initial design; financial conflicts become `SyncConflicts` and are never silently overwritten. No sync code is in scope for this milestone.

### ADR-033: First-run Owner setup and idempotent baseline seed

**Decision:** On a fresh database after migrations, `DatabaseInitializer` calls `StoreSetupSeeder`, which idempotently creates the store, branch, setup-pending Owner identity, exactly two system roles (Owner and Cashier), the permission catalog, system accounts, units, categories, payment methods, expense categories, open fiscal period, main register and initial zero-float cash session. First-run Owner setup is completed from the local desktop with a chosen username/password; there is no default password. Existing stores get an idempotent permission catalog/grant upgrade without overwriting business data. Number sequences are created lazily on first allocation with yearly reset, default padding 6 and prefixes `INV-`, `SR-`, `PUR-`, `PR-`, `ADJ-`, `SC-`, `TR-`, `PAY-`, `EXP-`, `JV-`, `CS-`.

**Consequences:** A fresh single-PC install is usable offline after the Owner completes first-run setup. Authenticated API requests set the posting actor; internal jobs/tests without an authenticated request use the seeded Owner. LAN exposure remains forbidden until ADR-005 transport/device controls are implemented. Seeder changes remain idempotent and do not overwrite existing store data.

### ADR-034: Cash-drawer availability guard and close-session negative-cash rule

**Decision:** Session expected cash is computed as the sum of all posted drawer `CashTransactions` (`In` minus `Out`, including `OpeningFloat`); expected cash starts from zero and opening float creates a `CashTransaction` only when greater than zero. Before any cash-out posting (cash tender on purchase, supplier payment, cash expense, cash sale refund), `PostingSupport.EnsureCashAvailableAsync` checks `expected >= amount` and throws validation code `insufficient_cash` if not; the desktop maps it to a localized error. Closing a session whose expected cash is already negative throws `cash_drawer_overdrawn` instead of violating `CK_CashSessions_NonNegativeAmounts` as a server error. Close computes `difference = counted - expected` and posts a balanced variance journal using `5200` Cash Over/Short (`Debit 5200 / Credit 1000` for shortage; `Debit 1000 / Credit 5200` for overage), updating the session header atomically.

**Consequences:** Current workflows cannot drive the drawer negative; there is no overdraw tracking mode. A legacy or manually corrupted negative drawer can be restored by posting cash receipts (cash sales/customer receipts) before closing, or failed with a clean localized validation error. Tests cover insufficient cash on expenses, purchases, supplier payments and cash sale refunds; relaxing the non-negative schema constraint was rejected. Non-cash payments do not require a cash session.

### ADR-035: Sale-return refund/credit and restock policy

**Decision:** `CreateSaleReturnAsync` references the original posted sale/items and validates cumulative returned quantity (including prior returns) against original quantity, converts return quantity using the original line snapshot, prorates original line discount and invoice discount share across partial returns (remaining share on the last return), recomputes tax from the original rate on discounted net, and handles batch-tracked products by restoring each sold batch allocation for restocked lines. `RestockInventory` restores stock at original sale cost and reverses COGS when true and product is stock-tracked; false writes no stock movement and restores no cost. External refunds are capped to `min(sale.GrandTotal, sale.PaidTotal + sale.AdvanceApplied) - priorPostedRefunds`; the remainder becomes customer credit (or is rejected for walk-in with `refund_exceeds_paid_amount`). `RefundMethodId` present refunds up to the remaining paid capacity via a `SaleRefund` payment (cash requires open session and drawer cash); omitted `RefundMethodId` credits the full return value to the identified customer (`walk_in_refund_required` for walk-in). Both values are stored with `GrandTotal = Refunded + Credit`; sequential partial returns and partial-paid credit sales are integration-tested.

**Consequences:** Callers choose either external refund or customer credit, not both; walk-ins must use an external refund method. API and desktop support the full policy with cumulative quantity limits, immutable posted returns and batch-aware restock/cross-batch returns. Refunding an unpaid credit sale in cash is bounded by the capped paid/advance capacity, so unpaid credit is never refunded externally.

### ADR-036: Desktop shell caching, refresh, connection banner and localization

**Decision:** `MainWindowViewModel` creates and caches page viewmodels for the application lifetime so in-progress POS cart state survives navigation. Each page `LoadAsync()` refreshes data when navigated to. `PageViewModel` exposes `DataChanged`/`NotifyDataChanged()`; pages invoke it after postings (POS sale, sale return, purchase/purchase return/reversal, inventory adjustment/count/transfer, party save/payment/reversal, cash expense/reversal, settings/backup) and the shell refreshes bootstrap/store/business-date/drawer info after navigation and after page postings. `ApiClient` uses `HttpClient` with base URL `http://127.0.0.1:5187` or `KIRYANA_API_URL`; timeout and unreachable responses are distinguished; ProblemDetails `code` values map to `Error.*` catalog keys. When the API is unreachable, the shell shows a retryable banner and pages show localized errors. Desktop uses embedded `en`/`ur`/`sd` catalogs (775 keys, parity and referenced-key validation), `LocalizedText` markup, runtime language switching preserving loaded data and `FlowDirection` LTR/RTL. Money parsing/formatting uses integer-safe `Formatters`.

**Consequences:** Navigation is fast and cart state is retained; screens must refresh on load and raise `DataChanged` after mutations to keep shell indicators current. The connection banner supports manual Retry; there is no background polling yet. New UI text must be added to all three catalogs.

### ADR-037: Held bills and full sale reversal

**Decision:** Held bills are branch-scoped drafts (`HeldSales`/`HeldSaleItems`) created, resumed and voided through `/api/sales/holds` with `sales.hold` permission. Holding computes line/tax/discount totals from current prices and stores snapshots, sets a unique `HOLD-...` number and 14-day expiry, and posts no stock, cash, ledger or journal rows. Resume marks the bill `Resumed`; completing a sale with `HeldSaleId` requires resuming first and marks it `Completed` in the same transaction as the sale. Void marks `Voided`. Full sale reversal (`POST /api/sales/{id}/reverse`, `sales.cancel`) posts a full return over all remaining quantities with the return rules and marks the sale `Reversed` when complete.

**Consequences:** Abandoned holds expire after 14 days and disappear from active lists; they can be voided without accounting effect. Reusing a completed/voided/expired hold is rejected (`held_sale_invalid`/`held_sale_expired`). Held checkout reuses the captured item prices, discounts and invoice discount from the held snapshot; `FeatureWorkflowTests` changes catalog price after resume and verifies the sale keeps the captured price. Credit-sale refunds use the capped policy in ADR-035.

### ADR-038: Purchase returns and weighted-average variance

**Decision:** Purchase returns reference the original purchase/items, validate cumulative returned quantity and cumulative available stock across duplicate product lines, allocate original invoice discount with a final remainder, credit the supplier at original purchase cost/tax, remove inventory at current weighted average, and post the difference `PurchasePriceVariancePaisa` to seeded account `4300`. Optional `NegotiatedCreditPaisa` must be positive and may not exceed the calculated return value (`negotiated_credit_invalid`); the reduction is applied to header subtotal first and then tax so `GrandTotal = Subtotal + Tax` remains valid, and the negotiated credit becomes the refund cap. The header-subtotal formula was corrected so invoice-discount allocation preserves that check constraint. Batch-tracked purchase lines consume/restore the selected batch on return/reversal. The return number is allocated inside the transaction and full cumulative return marks the purchase `Reversed`. A return may record `RefundReceived` (credit and/or supplier refund, including cash/bank `SupplierRefund` payment with drawer/cash rules) capped by `GrandTotal`. Posted purchase returns can be reversed through `POST /api/purchase-returns/{id}/reverse` (`purchases.return.reverse`) with mirrored inventory/batch, supplier ledger, journal and refund rows.

**Consequences:** Purchase returns never drive stock negative and roll back completely on `insufficient_stock`. Negotiated credits are implemented and covered for validation, variance, refund cap, ledger/journal integrity and reversal. Accountant sign-off is still needed for final variance classification only.

---

## Resolved in this milestone

- Avalonia 12.2.2 compiles and runs the full desktop application with 0 warnings/errors, so the 11.3.24 fallback is not currently needed.
- Serilog.AspNetCore 10.0.0 resolves and builds with the .NET 10 API; no package-line blocker found.
- SQLite ordering/DateTimeOffset issue resolved via UTC ticks converter; migration regenerated.
- Three filtered unique product-unit indexes now generate correctly using named `HasIndex` overloads; verified in regenerated migration and passing constraint tests.
- SQLite concurrency test passes with `BEGIN IMMEDIATE` serialization (no manual retry logic required in the test).
- All 93 restored packages have permissive licences (MIT/Apache-2.0/BSD-3-Clause); zero paid dependencies.
- Working defaults chosen and implemented: tax-exclusive pricing, purchase tax capitalized into inventory, invoice discounts allocated by line net via largest remainder, `4300` purchase price variance and `5200` cash over/short system accounts seeded, store-wide credit-limit checks, and first-run Owner setup/baseline seed (ADR-033).
- Sale return policy resolved with capped external refunds: refund capacity is `min(GrandTotal, PaidTotal + AdvanceApplied) - priorRefunds`; excess becomes customer credit and walk-in over-cap returns are rejected; batch-tracked returns restore sold batches; sequential partial returns on partially paid credit sales are integration-tested (ADR-035).
- Cash-drawer guard and negative-expected close rule implemented with localized `insufficient_cash`/`cash_drawer_overdrawn` errors and integration tests (ADR-034).
- Desktop shell behavior verified by Release build, catalog parity validation and automated checks; manual UI smoke of existing screens was recorded earlier, while fresh manual/hardware smoke for newer batch/refund/reversal/transfer-cancel/partial-receipt/backup/print/device/notification/price/translation/image/override/POS-override controls and font shaping remains a release acceptance item (ADR-036/046/047).
- Inter-branch transfers (including cancellation and partial receipt), standalone payment reversal, expense reversal, purchase-return reversal, supplier refunds, verified manual/scheduled/encrypted backup with media archive, batch/expiry/FEFO tracking, durable receipt templates/print jobs, device registration, notification logs, stock/slow-moving/expiry reports, effective price history, product translations/images, localization overrides, HTTP idempotency with desktop key reuse and bounded SQLite busy retry implemented with integration/unit coverage.

## Additional implementation decisions added in this closure pass

### ADR-039: Batch/expiry tracking and FEFO allocation **[ACCEPTED & IMPLEMENTED]**

**Decision:** Batch/expiry-tracked products require batch numbers on receipt and expiry dates when expiry-tracked. Batch numbers are normalized/compared case-insensitively per branch/product; conflicting manufacturing/expiry metadata is rejected. Receipts create or increment `ProductBatches.ReceivedQuantityMilli`/`RemainingQuantityMilli`; outbound sale, adjustment/count, transfer and purchase-return flows allocate FEFO among active positive batches (earliest expiry first, no-expiry last, oldest received, id tie-break) or consume an explicitly selected batch validated for branch/product/remaining quantity. Sale returns restore the exact batch allocations recorded on the sale movements; purchase-return reversals restore the returned batch; transfer receive creates/receives matching destination batches from source batch metadata without mutating `StockTransferItem.ProductBatchId` (ADR-043). `StockBalances` remains the product-level weighted-average projection; batch quantities never go negative. `GET /api/inventory/batches`, `/api/inventory/batches/report`, `/api/reports/expiry` and desktop inventory/reports expose batch state.

**Consequences:** Batch workflows are transactional and additive over the existing schema without new migrations. Serial/IMEI tracking and promotions/loyalty remain separate deferred features; batch consistency outside posting services is an accepted trigger residual (DB-02).

### ADR-040: Desktop idempotent transport retry **[ACCEPTED & IMPLEMENTED]**

**Decision:** `ApiClient` generates one `Idempotency-Key` per logical mutating command, reuses that key for automatic transport retries/timeouts of the same command, and rotates to a new key for an explicit new user action. GET requests send no key. Transport timeouts map to a stable timeout error and unreachable endpoints to a connection error for localized display; a test seam constructor accepts a custom `HttpMessageHandler`. Server-side middleware retains replay/conflict guarantees.

**Consequences:** Safe retries cannot double-post sales/purchases/returns; tests cover stable-key reuse, timeout mapping, unreachable mapping and GET no-key behavior. Retry policy remains bounded to transport/transient failures; no background queue is introduced.

### ADR-041: Device registration and notification logs **[ACCEPTED & IMPLEMENTED, LOCAL SCOPE]**

**Decision:** Devices are registered through `settings.manage` by normalized uppercase code, upserting an existing active code; active fingerprint conflicts are rejected (`device_fingerprint_conflict`), device types are restricted (`device_type_invalid`), and revocation marks inactive/revoked with timestamp rather than deleting. Devices may be linked to print jobs when active and trusted. Notification logs are durable in-app records only; `InApp` is accepted, `Email`/`Sms` are rejected with `notification_channel_unsupported`, creation requires `settings.manage`, and listing/unread filter/mark-read are scoped to the authenticated recipient under `auth.session`. Both append audit entries. ADR-050 extends this with automatic Owner notifications (`LOW_STOCK` deduped unread per owner/branch/product and `EXPENSE_RECORDED`), validated device header attribution and optional sale/held-bill device links.

**Consequences:** Local device attribution and in-app alerts are usable without external services. Device registration is not network trust enforcement; LAN device-trust/TLS remains SEC-04.

### ADR-042: Stock, slow-moving and expiry reports **[ACCEPTED & IMPLEMENTED]**

**Decision:** Stock valuation report returns per-product branch quantity, weighted-average inventory value and reorder status plus total valuation; slow-moving report returns on-hand products with no sales in the requested day window (default 90) including last-sale metadata; expiry/batch report returns expiring, expired and all batches. `reports.profit` protects these endpoints; desktop Reports renders all sections and includes them in CSV export.

**Consequences:** Read models query existing stock/sales/batch tables without new schema; absence of sales history has explicit nullable last-sale metadata.

### ADR-043: Transfer cancellation and partial receipt **[ACCEPTED & IMPLEMENTED]**

**Decision:** Transfers support `Draft -> InTransit -> Partial -> Received` plus `Cancelled` from `Draft`/`InTransit` using `TransferStatus.Partial` without a schema migration. Per-line received quantities are derived from `TransferIn` movements and cannot exceed dispatched quantity. Each partial receipt allocates remaining cost proportionally with `Int128`, the final receipt absorbs rounding and closes the transfer; each receipt posts destination `Inventory` Dr / `InTransit` Cr and creates destination batches from source metadata without mutating `StockTransferItem.ProductBatchId`. Only the source branch can cancel; draft cancellation posts nothing, while in-transit cancellation restores source weighted-average stock and source batch remaining quantity for unreceived quantities and reverses `1210`/inventory journals. `Partial`/`Received` transfers cannot be cancelled.

**Consequences:** No schema change or batch-link mutation is needed; repeated partial receipts and source cancellation reconcile from movements. `ClosureWorkflowTests.Partial_transfer_receipt_updates_batches_cost_journals_and_allows_final_receipt` and cancellation coverage verify cost, journals, batches, statuses and guards.

### ADR-044: Effective-dated price history and product translations **[ACCEPTED & IMPLEMENTED]**

**Decision:** Price endpoints store `Retail`, `Wholesale`, `MinimumSale` and `PurchaseReference` in existing `ProductPrices`; saving a price closes the prior active same-type row with `EffectiveToUtc`/`IsActive=false` and never edits historical amounts. Product save accepts configured-language translations in `ProductTranslations`; blank translated names delete that translation on update, and desktop display/search uses active-language translations with `Product.Name` fallback. Sales resolve effective pricing at the requested sale timestamp (or now), enforce active `MinimumSale` with `sales.price.override` per ADR-050, and keep `Wholesale` reference-only for the approved demo policy.

**Consequences:** Historical reporting and sale price snapshots remain stable. Automated coverage verifies price history closure and translation validation/fallback/deletion.

### ADR-045: Local product images **[ACCEPTED & IMPLEMENTED]**

**Decision:** Product images use existing `ProductImages` metadata plus files under the SQLite database directory at `media/{storeN}/{productN}/{imageIdN}.{ext}`. API requests carry JSON base64 content (max 2 MB), accepted only for JPEG/PNG/WebP matching declared content type and magic signature; SHA-256 is stored and verified on content reads. At most one primary image is enforced by clearing the prior primary before save; deletion removes the database row then local file. Reads/content require `catalog.view`, writes require `catalog.manage`, and audits record `product.image_saved`, `product.image_primary`, `product.image_deleted`.

**Consequences:** Database stays lightweight and no raw client path is trusted; media is captured with the database by the matching backup media archive (ADR-048). Integration/HTTP tests cover validation, storage, primary switching, integrity retrieval and deletion.

### ADR-046: Store localization overrides and bundled fonts **[ACCEPTED & IMPLEMENTED; MANUAL SHAPING PENDING]**

**Decision:** `LocalizedResources` rows are store-scoped upserts by language/namespace/key with configured-language validation, default namespace `Common`, nonempty bounded key/value and active flag; inactive rows are retained and ignored. `GET /api/localization/overrides` requires `auth.session`; list/save `/api/localization/resources` require `settings.manage`; saves audit `localization.saved`. Desktop lookup precedence is requested-language override -> requested catalog -> default-language override -> default catalog; active overrides load on sign-in and clear on sign-out. OFL Google Noto variable fonts are bundled: `NotoNastaliqUrdu-Variable.ttf` (Urdu) and `NotoNaskhArabic-Variable.ttf` (Sindhi).

**Consequences:** Stores can correct labels without rebuilds. Automated unit/integration/HTTP tests cover precedence, validation, inactive suppression and endpoint permissions; manual shaping acceptance on target Windows hardware/printers remains open.

### ADR-047: Desktop POS unit-price override **[ACCEPTED & IMPLEMENTED; POLICY OPEN]**

**Decision:** POS exposes per-line unit-price override input/state using the existing sale-line `UnitPricePaisa` request and server `sales.price.override` permission. Desktop parses integer-safe money input, resets to catalog price, flags invalid input and sends the override only when explicitly enabled. Server stores the supplied positive override but rejects a line below the active `MinimumSale` for callers without `sales.price.override` (`minimum_price_override_required`), per ADR-050.

**Consequences:** Authorized operators can override prices on sales/held bills with localized errors. `DesktopPresentationTests` covers parsing/reset/invalid flags; exact minimum-sale/wholesale enforcement is verified in integration tests under the approved demo policy, and override-reason capture remains a future enhancement.

### ADR-048: Backup media archive sidecar **[ACCEPTED & IMPLEMENTED]**

**Decision:** Each database backup writes a sibling `<backup-file>.media` ZIP archive containing product-image files under a `media/` prefix. The archive is encrypted with the same AES-256-GCM envelope when `Backup:EncryptionKey` is configured. Retention and failed-backup cleanup delete the `.media` sidecar with its database backup. Restore validates the archive and extracts entries with path-traversal containment into a temporary staging directory before touching the live `media/` tree, then replaces the media tree and rolls back the directory move on failure. Legacy backups without a sidecar leave the existing media tree untouched. No database schema change is required: the sidecar path is derived from `BackupHistories.RelativePath`.

**Consequences:** Product-image bytes survive database backup/restore and machine moves without bloating SQLite; database and sidecar must be copied together. `BackupEncryptionAndPrintTests.Encrypted_backup_and_restore_preserves_product_image_media_files` verifies encrypted sidecar creation, deletion of the live media file, restore replacement of the tree and content-hash retrieval. Target-hardware restore drills remain release acceptance (O-07).

### ADR-049: Approved single-PC demo policy defaults **[ACCEPTED & IMPLEMENTED FOR DEMO]**

**Decision:** For the client demonstration the product owner authorized these defaults over the existing architecture: single-PC loopback deployment; tax-exclusive pricing using current configured product tax rates and capitalized non-recoverable purchase tax; seeded working account classifications `4300` Purchase Price Variance and `5200` Cash Over/Short; store-wide customer credit-limit enforcement; no negative stock; backdated postings allowed only within an existing open fiscal period covering the effective business date (without auto-creating periods); minimum-sale below-price enforcement requiring `sales.price.override` with `Wholesale` as reference-only; and no secure-LAN or cloud rollout unless explicitly requested.

**Consequences:** Demo workflows and tests can treat these defaults as settled policy. They are not production accounting/security sign-off; the open items at the end of this document remain future decisions, and secure LAN/cloud scope is unchanged.

### ADR-050: Deferred workflow closure over existing schema plus consistency triggers **[ACCEPTED & IMPLEMENTED]**

**Decision:** Under ADR-049, the remaining software batch reuses existing entities/tables:
- Category and payment-method name translations are stored in existing `LocalizedResources` namespaces `CategoryName`/`PaymentMethodName` (resource key = entity GUID `D` format, lowercase language code) with before/after audit JSON. Bootstrap returns active translations; desktop applies current-language display and Settings preloads existing translations when a lookup/language is selected.
- Low-stock and expense notifications are written as `InApp`/`Sent` rows in existing `NotificationLogs` for active Owner-role users; low-stock alerts dedupe unread notifications per owner/branch/product (`LOW_STOCK`), while expense alerts use `EXPENSE_RECORDED`.
- Sales/held-bill/expense requests accept optional timestamps and `DeviceRegistrationId`; posting resolves requested timestamps (no future date), checks an existing open period covering the resulting business date (`period_not_open`; `EnsureOpenPeriodAsync` no longer auto-creates periods), resolves sale prices at the requested sale timestamp, and validates explicit device ids. Shared `PosRequestContextMiddleware` propagates correlation, HTTP/IP and validated optional `X-Device-Registration-Id`; invalid/stale headers are ignored for attribution. Desktop persists a per-user device id under `%LOCALAPPDATA%\KiryanaPOS\device-registration.txt` and sends the header; device registration/revocation auto-selects/clears the local machine device.
- Customer/supplier statements and detailed end-of-day reports query existing ledger/journal/cash/stock tables. Statements recompute chronological running balances; EOD selects the latest cash session overlapping the business date and computes expected cash through the end of that date. Desktop writes printable self-contained HTML under `MyDocuments\KiryanaPOS\Statements` or `EndOfDay` with matching `lang`/`dir` attributes.
- Finance administration (`finance.manage`) manages accounts/hierarchy and fiscal-period lifecycle (system-account protection, cycle rejection, duplicate code rejection, in-use deactivation guard, non-overlapping periods, closed-edit rejection with reopen, later-open-period close ordering, reopen-overlap rejection) with audit JSON.
- Additive migration `20270101090000_AddConsistencyTriggers` adds 15 SQLite triggers (46 total) for posted financial-field immutability, reversed-state finality and non-negative stock/batch balances; the `Purchases` reverse trigger is intentionally omitted because reversing a purchase return reopens the original purchase. No entity/table/column changes are introduced.
- Localization catalogs expand to 775 keys each; desktop Settings exposes translation/account/fiscal-period controls and Reports exposes statements/EOD/printable HTML.

**Consequences:** All deferred software workflows are implemented without destructive schema changes or new tables and covered by `DeferredWorkflowTests`/`SecurityWorkflowTests`/schema tests. Hardware/UI/RTL/font/printer/separate-machine restore and secure LAN/cloud remain unverified or deferred as recorded in `KNOWN_ISSUES.md` and `IMPLEMENTATION_STATUS.md`.

## Open decisions summary (production sign-off or explicitly deferred scope)

1. Final production tax model/rates (inclusive vs exclusive, recoverable purchase tax, invoice-discount taxable base) and minimum-sale/wholesale policy beyond the approved demo default (ADR-020/028/029/044/049). Owner: product owner/accountant.
2. Final production chart-of-accounts codes and variance/cash-short classification; approved demo uses seeded `4300`/`5200` (ADR-029/049). Owner: accountant.
3. Purchase-return final variance classification (negotiated credits are implemented; production accounting sign-off remains) (BUSINESS_RULES 8; ADR-021/038). Owner: product owner/accountant.
4. LAN binding, TLS trust, device trust enforcement and host hardening before any non-loopback API binding (ADR-005). Secure LAN is deferred unless explicitly approved. Owner: technical lead/deployment.
5. Target-hardware restore drill for scheduled/encrypted backups including media archive sidecars, printer/spooler output and packaged Urdu/Sindhi font shaping verification (ADR-030/031/046/048). Owner: technical lead/deployment.
6. Per-branch vs store-wide credit-limit checks (demo default store-wide), backdated posting policy beyond the current open period (demo default only inside current existing open period), and whether negative-stock authorization should ever be offered (demo default none). Owner: product owner/accountant.
7. Cloud sync/conflict policy and PostgreSQL migration strategy (ADR-032). Deferred unless explicitly requested. Owner: product owner/technical lead.
