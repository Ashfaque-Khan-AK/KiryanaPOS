# Architecture and Product Decisions

Status values: **Accepted & implemented** (in this milestone), **Accepted, not yet implemented** (schema/design fixed, workflow pending), **Proposed** (needs confirmation), **Open** (unresolved).

| ADR | Decision | Status |
|---|---|---|
| 001 | Zero-cost, open-source-only technology stack | Accepted & implemented |
| 002 | Clean Architecture with six source projects | Accepted & implemented |
| 003 | .NET 10 LTS and pinned SDK/toolchain | Accepted & implemented |
| 004 | Avalonia 12.2.2 + CommunityToolkit.Mvvm for Desktop | Accepted & implemented; fallback noted |
| 005 | SQLite host-only access; loopback API by default | Accepted & implemented; LAN policy open |
| 006 | EF Core 10 + SQLite, WAL, immediate write transactions | Accepted & implemented |
| 007 | UUIDv7 application-generated identifiers | Accepted & implemented |
| 008 | Scaled integer money, quantity and costing; no decimal/float persistence | Accepted & implemented |
| 009 | UTC timestamps stored as ticks; DateOnly as ISO text | Accepted & implemented |
| 010 | 65-table modular schema with metadata and sync tables | Accepted & implemented |
| 011 | Base types, audit foreign keys and RowVersion concurrency | Accepted & implemented |
| 012 | Soft deletion for masters, never for transactions | Accepted & implemented |
| 013 | Immutable posted records enforced by ORM and SQLite triggers | Accepted & implemented |
| 014 | Weighted-average perpetual inventory; every change is a StockMovement | Accepted & implemented in schema/math; workflow pending |
| 015 | Transaction-bound document numbering with rollback safety | Accepted & implemented |
| 016 | Double-entry journals and party subledgers tied to control accounts | Accepted & implemented in schema; posting rules proposed |
| 017 | Sales/purchase settlement model: Paid + AdvanceApplied + Credit | Accepted & implemented in schema/checks |
| 018 | One unified Payments table plus CashTransactions for cash methods | Accepted & implemented in schema |
| 019 | Historical document snapshots and configurable localized resources | Accepted & implemented in schema |
| 020 | Integer basis-point tax and rounding rules | Partially decided; tax model open |
| 021 | Decimal-free weighted-average cost with purchase-return variance | Accepted & implemented in schema/math; variance account open |
| 022 | Dependency licence gate: MIT/Apache-2.0/BSD only, no paid controls | Accepted & verified |
| 023 | Serilog + ProblemDetails + Swagger in Development | Accepted & implemented |
| 024 | Embedded JSON localization catalogs (en/ur/sd), RTL support | Accepted & implemented |
| 025 | API startup applies migrations by default; single host deployment | Accepted & implemented |
| 026 | Legacy NuGet package choices: Avalonia, Serilog, xUnit | Decided; review triggers noted |
| 027 | Password/PIN hashing library and authentication scheme | Open |
| 028 | Tax scope, inclusive/exclusive pricing and tax accounts | Open |
| 029 | Chart-of-accounts codes and variance/cash-over-short classification | Proposed |
| 030 | Backup/restore automation and encryption at rest | Proposed/open |
| 031 | Receipt template JSON format and print transports | Open |
| 032 | Sync architecture and PostgreSQL migration strategy | Future/deferred |

---

### ADR-001: Zero-cost, open-source-only technology stack

**Context:** The product must be commercially usable without paid SDKs, component suites, hosted services or mandatory subscriptions. Many POS UI suites and reporting controls are commercial.

**Decision:** Restrict dependencies to free/open-source licences that permit commercial use. Use .NET 10, Avalonia (MIT), CommunityToolkit.Mvvm (MIT), EF Core/SQLite (MIT/Apache-2.0; SQLite public domain), Serilog (Apache-2.0), Swashbuckle (MIT) and xUnit (Apache-2.0). Do not use Avalonia Plus/Pro/Enterprise, DevExpress/Telerik/Syncfusion commercial controls, paid SDKs or paid cloud APIs.

**Consequences:** Every package restoration is auditable in `docs/LICENSES.md`; no licence fees. Some premium controls (advanced data grids, schedulers) are unavailable; build equivalent screens with open controls or native Avalonia primitives. The VS Code recommendation excludes proprietary C# Dev Kit (the open-source C# extension/base language support can be used if needed).

### ADR-002: Clean Architecture with six source projects

**Context:** Business rules must be independent of UI and database technology so tests and future PostgreSQL/sync targets are possible.

**Decision:** `Domain`, `Application`, `Infrastructure`, `Api`, `Desktop`, `Contracts`; two test projects. Dependencies point inward to Domain. Desktop uses Contracts and HTTP only; Infrastructure depends on Application/Domain; Api is composition root. (Current code has no Application business logic yet; the marker class establishes the layer.)

**Consequences:** A few more projects and DTO mappings, but business rules remain testable and the UI cannot bypass the application boundary.

### ADR-003: .NET 10 LTS and pinned SDK/toolchain

**Decision:** Target `net10.0`; pin .NET SDK `10.0.401` in `global.json` (roll-forward disabled unless changed deliberately); pin NuGet versions centrally in `Directory.Packages.props`; include local tool manifest `dotnet-tools.json` with `dotnet-ef` 10.0.16.

**Consequences:** Reproducible builds. Upgrading requires deliberate version edits and test runs.

### ADR-004: Avalonia 12.2.2 + CommunityToolkit.Mvvm for Desktop

**Context:** The Desktop app needs a free, cross-platform, XAML/MVVM UI framework with RTL support.

**Decision:** Use Avalonia 12.2.2 packages (`Avalonia.Desktop`, `Avalonia.Themes.Fluent`) and CommunityToolkit.Mvvm 8.4.2. Keep `11.3.24` as a fallback if a real API incompatibility appears during desktop feature work. Current shell compiles with 0 warnings/errors on 12.2.2.

**Consequences:** Free/MIT UI stack with RTL layout support and no premium controls. Avalonia 12 is newer than the widely documented 11.x line; confirm control APIs during UI milestone.

### ADR-005: SQLite host-only access and loopback binding first

**Context:** SQLite is ideal for a single-PC offline POS but unsafe when multiple machines open the same file on a network share. LAN terminals need concurrency control.

**Decision:** Only the host API process opens the SQLite file. Desktop terminals talk HTTP to the API. Default API binding is `http://127.0.0.1:5187` (loopback). LAN binding (`0.0.0.0` or a specific LAN IP) is intentionally deferred until authentication, TLS/trust, firewall guidance and permission model are in place; no API endpoints for data access exist yet.

**Consequences:** Single-PC mode works fully offline today (API + desktop shell). LAN mode requires host startup plus auth work before exposing the service. Never place the DB file on SMB/NFS.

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

### ADR-010: 65-table modular schema with metadata and sync tables

**Decision:** Eight modules (Core 13, Catalog 10, Inventory 8, Sales 6, Purchasing 4, Parties 4, Finance 11, System 9). Include metadata/support tables beyond the original brief: `Languages`, `LocalizedResources`, `ReceiptTemplates`, `ProductTranslations`, `StockTransfers`, `StockTransferItems`, `FiscalPeriods`, `SyncConflicts`, `IdempotencyKeys`, `BackupHistories`, `PrintJobs`, `DeviceRegistrations`, etc.

**Consequences:** Covers offline/LAN, zero-cost localization, printing, backup audit and future sync without schema churn. Some tables are intentionally unused in this milestone (see `DATABASE.md` section 8).

### ADR-011: Base types, audit foreign keys and RowVersion

**Decision:** `Entity` (`Id`), `AuditableEntity` (+ `CreatedAtUtc`, `CreatedByUserId`, `UpdatedAtUtc`, `UpdatedByUserId`, `RowVersion`), `SoftDeletableEntity` (+ `IsDeleted`, `DeletedAtUtc`, `DeletedByUserId`). Mutable audited entities get optional restrictive FKs for created/updated/deleted-by users automatically. `SaveChanges` fills timestamps and increments `RowVersion`; EF concurrency tokens protect mutable rows.

**Consequences:** Consistent audit metadata and optimistic concurrency. Append-only ledgers don't inherit audit columns and configure their creator fields manually.

### ADR-012: Soft deletion for masters only

**Decision:** Masters (`Branches`, `Products`, `Customers`, `Suppliers`, `Accounts`, `PaymentMethods`, `Roles`, `Users`, etc.) use soft delete. Financial/inventory transactions never do. Filtered unique indexes account for `IsDeleted` where reuse matters (e.g. branch head office, default receipt templates); most natural codes remain unique.

**Consequences:** History is never cascade-deleted; deletion is an update requiring authorization. Existing queries must filter `IsDeleted = 0` by default.

### ADR-013: Immutable posted records enforced by ORM and triggers

**Decision:** Append-only tables (`StockMovements`, customer/supplier ledgers, `JournalLines`, `AuditLogs`, `CashTransactions`, all sale/purchase/return item tables) have `BEFORE UPDATE`/`BEFORE DELETE` triggers raising ABORT. Headers (`Sales`, `SaleReturns`, `Purchases`, `PurchaseReturns`, `Payments`, `Expenses`, `JournalEntries`) and `StockBalances` have delete-block triggers; draft-only headers (`StockAdjustments`, `StockCounts`, `StockTransfers`) block deletion once not Draft. EF `SaveChanges` also rejects deletes of protected types. 31 triggers total.

**Consequences:** Direct SQL cannot rewrite ledger history. Header status updates (e.g. posting/reversal flags) remain possible by design; application rules forbid editing economic fields. Corrections use linked opposite entries (unique filtered reversal indexes).

### ADR-014: Weighted-average perpetual inventory

**Decision:** Maintain branch/product `StockBalances` (quantity, average cost, reorder level) updated only alongside a `StockMovement`. Purchases/openings/returns-in use actual cost or original sale cost; issues and purchase returns use current average; sale returns restore original cost; transfer dispatch/receipt move carrying value. No negative stock. Algorithm implemented in `WeightedAverageCost` and unit-tested.

**Consequences:** Real-time COGS/inventory value without layers; purchase returns can create price variance. Batch/expiry tracking is additive and does not replace product-level valuation. Workflow layer must enforce transactionality and stock checks.

### ADR-015: Transaction-bound document numbering

**Decision:** `NumberSequences` keyed by `(BranchId, DocumentType, SeriesCode, PeriodKey)`; allocator requires an active EF transaction, increments `NextNumber` and `RowVersion`, saves in the caller's transaction; rollback returns the number. Format `Prefix + PeriodKey + "-" + paddedNumber` (with conditional dash). Integration tests cover sequential, rollback and concurrent allocation.

**Consequences:** Gap-free committed numbers per sequence, no duplicates across terminals; lock is held during the business transaction. Gaps do not occur from rollbacks, only if a committed number's document is later deleted (which is prohibited for posted documents).

### ADR-016: Double-entry journals and party subledgers tied to control accounts

**Decision:** Every financial posting creates a balanced `JournalEntry`/`JournalLine` set (header check enforces equal positive totals; lines enforce single direction). `CustomerLedgerEntries` and `SupplierLedgerEntries` are append-only subledgers with running balances; `Customers.BalancePaisa`/`Suppliers.BalancePaisa` are their concurrency-protected projections. AR/AP control `JournalLines` carry optional `CustomerId`/`SupplierId`. Source-document fields and `JournalEntryId` on ledger rows provide traceability.

**Consequences:** Complete audit trail and trial balance. The workflow layer must construct journals and verify control=subledger tie-out; account seeding is still needed. A zero-value document cannot have a journal (header total must be positive) - the posting rules call this out explicitly.

### ADR-017: Settlement formula Paid + AdvanceApplied + Credit = GrandTotal

**Decision:** Sales and purchases store `GrandTotalPaisa`, `PaidTotalPaisa` (external `Payments` only), `AdvanceAppliedPaisa` (consumes party credit balance) and `CreditPaisa` (changes party balance). Check constraints enforce the formula. For identified customers/suppliers, the subledger debits/credits the full invoice and offsets only external payments, so advance application is implicit in the running balance - no payment row or separate ledger row. Derived rules are detailed in `BUSINESS_RULES.md` sections 4-8.

**Consequences:** Clean distinction between cash movement, credit consumption and new receivable/payable. Credit requires a customer on sales (DB check). UI/posting commands must validate credit limits and compute `AdvanceApplied` from current party balance.

### ADR-018: Unified Payments table plus CashTransactions for cash methods

**Decision:** One `Payments` table with `Purpose`, `Direction`, method, optional links to customer/supplier/sale/sale-return/purchase/purchase-return and status/reversal link handles every external tender/refund. Check constraints enforce purpose/direction pairs and positive amount. Cash-drawer methods (`PaymentMethod.IsCashDrawer`) additionally create linked immutable `CashTransactions` in an open `CashSession`; expenses do not create `Payments` rows but create `CashTransactions` when paid in cash.

**Consequences:** One ledger interface for tenders and refunds, consistent reporting by method/purpose. Some purpose/party combinations are structurally possible at DB level and must be validated in the application layer. Reversal payments must use an opposite-direction purpose.

### ADR-019: Historical document snapshots and localized resources

**Decision:** Transaction lines store product name, unit name, barcode, conversion factors, price/cost, tax rate and amounts at time of posting; documents store document numbers and optional document-number snapshots in downstream rows (`StockMovements`, ledgers, `CashTransactions`, `PrintJobs`). `ReceiptTemplates.TemplateBody` is JSON, keyed by language and document type; `PrintJobs` stores rendered payload. `ProductTranslations` and `LocalizedResources` hold translations/overrides.

**Consequences:** Reprints and history remain accurate after master edits; localization is data-driven. Template JSON schema/versioning and full workflow usage remain open.

### ADR-020: Integer basis-point tax and rounding **[partially open]**

**Decision:** `Product.TaxRateBasisPoints` (0..10000) and line snapshots; `TaxPaisa = round(Net * bp / 10000)` per line with half-away-from-zero; invoice tax = sum of line taxes. Tax fields are separate from net and gross on all documents.

**Open:** inclusive vs exclusive retail pricing, default tax rates, recoverable purchase tax, invoice-discount effect on taxable base, and tax accounts. Until confirmed, `BUSINESS_RULES.md` uses the exclusive, non-recoverable-purchase-tax model as a documented working assumption.

### ADR-021: Weighted-average costing with purchase-return variance

**Decision:** Purchases capitalize actual cost (including non-recoverable tax and allocated invoice discounts); sales/purchase returns issue at current weighted-average cost except sale returns that restock at original sale cost. Purchase return header stores `InventoryValueRemovedPaisa` at current average and `PurchasePriceVariancePaisa = GrandTotalPaisa - InventoryValueRemovedPaisa`. Checks enforce all formulas.

**Consequences:** Economic cost differences from supplier returns are transparent. The variance account classification and negative-variance presentation are proposed but not seeded/finalized; see ADR-029.

### ADR-022: Dependency licence gate

**Decision:** Every direct/transitive NuGet dependency must be MIT, Apache-2.0, BSD or similarly permissive, commercially usable without fees. `docs/LICENSES.md` records the audit from NuGet metadata/nuspec files. The build/CI (when added) should fail or flag new dependencies not in the allow-list until manually reviewed.

**Verified:** 93 distinct restored packages: 71 MIT, 20 Apache-2.0, 1 BSD-3-Clause (`Avalonia.Angle.Windows.Natives`), 1 Apache-2.0 via legacy `licenseUrl` (`xunit.abstractions`). SQLite bundled native engine is public domain. No GPL/AGPL/paid licences.

### ADR-023: Serilog + ProblemDetails + Swagger

**Decision:** Serilog.AspNetCore 10.0.0 with Console/File sinks and rolling logs; built-in `AddProblemDetails`/`UseExceptionHandler`/`UseStatusCodePages` for RFC 7807 errors; Swashbuckle 11.0.1 with Swagger UI enabled only in Development; health endpoints live/ready. Log files live under API `logs/` (gitignored).

**Consequences:** Production does not expose Swagger UI. Future API endpoints must use ProblemDetails consistently and avoid leaking stack traces/internal SQL details.

### ADR-024: Localization catalogs and RTL

**Decision:** Embedded JSON catalogs per language in Desktop, loaded by `LocalizationService`; XAML contains no literal UI strings; language switch updates all bound text and sets `FlowDirection` RTL for `ur`/`sd`, LTR for `en`. Database seeds corresponding `Languages` rows and provides translation/override tables; receipts and print jobs capture language.

**Consequences:** Adding a UI language requires a catalog and `LanguageOption`; adding store-custom text uses `LocalizedResources`. Full resource coverage for every future screen and receipt must be enforced during UI work. Bundled fonts pending.

### ADR-025: Migrations at startup; single host deployment

**Decision:** `DatabaseInitializer` applies pending migrations and PRAGMAs at API startup when `Database:ApplyMigrationsOnStartup` is true (default). Only the host API accesses SQLite; the default connection string and bind address are local. `Data Source` defaults to `App_Data/kiryana.db`, logs to `logs/`.

**Consequences:** Single-PC startup is zero-configuration. In a future multi-process/LAN host, migration at startup must remain single-instance (avoid racing app instances); configuration flag allows turning it off.

### ADR-026: Package-line choices under review

**Decision:** Use central package versions currently pinned: EF Core/Design/Sqlite 10.0.16, Serilog.AspNetCore 10.0.0, Serilog.Sinks.Console 6.1.2, Serilog.Sinks.File 8.0.0, Swashbuckle.AspNetCore 11.0.1, Avalonia 12.2.2, CommunityToolkit.Mvvm 8.4.2, xunit 2.9.3, xunit.runner.visualstudio 3.1.5, Microsoft.NET.Test.Sdk 18.13.0. The project currently builds with these versions. Avalonia 11.3.24 is the fallback; newer Serilog.AspNetCore 11.x may be considered later after checking its dependency licence/compatibility.

**Consequences:** Pinned restore is reproducible. Version bumps require rebuilding/testing and updating `LICENSES.md`.

### ADR-027: Password/PIN hashing and authentication **[OPEN]**

**Context:** `Users` has `PasswordHash`, `PinHash`, `SecurityStamp`, lockout fields; `UserSessions` has hashed refresh tokens. No implementation exists yet.

**Options (all free/open source):** ASP.NET Core Identity's `PasswordHasher<T>` (built into the shared framework, PBKDF2, MIT/.NET licence) with a simple custom user store; or a free OSS Argon2 library. JWT bearer tokens (built-in) vs cookie+refresh token sessions. PIN hashing for quick unlock.

**Decision needed before LAN exposure:** auth mechanism, token lifetimes, refresh rotation, lockout thresholds, PIN policy, first-run admin bootstrap. Recommendation: ASP.NET Core `PasswordHasher<User>` + short-lived JWT access tokens + hashed rotating refresh tokens in `UserSessions`; no paid identity provider.

### ADR-028: Tax scope and inclusive/exclusive pricing **[OPEN]**

See ADR-020. Needs product owner/accountant input: sales tax registration, rate(s), inclusive pricing, purchase input tax, further/withholding tax. Schema does not change for inclusive vs exclusive (fields Net/Tax/Gross exist), but formulas and receipts do.

### ADR-029: Chart of accounts and variance classification **[PROPOSED]**

**Proposed:** Seed system accounts listed in `BUSINESS_RULES.md` section 13.2. Classify `Purchase Price Variance` as a system account that can carry both debit and credit balances (proposed normal credit, income statement line); classify `Cash Over/Short` as an expense-normal account for shortages and credit for overages, or separate accounts. Needs store/accountant approval before seeding; codes/names can be renumbered.

### ADR-030: Backup/restore and encryption at rest **[PROPOSED/OPEN]**

**Proposed:** Backup via SQLite online backup API or `VACUUM INTO` to a separate directory while WAL is active, verify with SHA-256, record in `BackupHistories`, keep N daily + M pre-migration/pre-restore copies, never back up a half-written WAL file by simple copy while connections are active. Restore only through a maintenance flow with integrity check and audit entry. Encryption at rest: initially rely on Windows BitLocker for the device; database-level encryption needs SQLCipher or similar, whose native licensing/compatibility must be reviewed before adoption. No backup code exists yet.

### ADR-031: Receipt template format and print transports **[OPEN]**

`ReceiptTemplates.TemplateBody` is JSON (default `{}`), `PaperWidthMm` 58 or 80, per language/document type. Proposed schema: versioned layout document with header/footer, sections, field/column list, widths/alignment, conditional text, QR/barcode slots; rendered payload persisted in `PrintJobs`. Print transports: Windows print spooler, ESC/POS over USB/network/serial for thermal printers, or browser/PDF fallback. Needs decision before receipt work.

### ADR-032: Sync architecture **[DEFERRED]**

Tables `SyncQueue`, `SyncHistories`, `SyncConflicts`, `IdempotencyKeys` and UUIDv7 IDs prepare for future cloud sync. Target: host API syncs through an outbox to a cloud/PostgreSQL service; no terminal talks to cloud directly in initial design; financial conflicts become `SyncConflicts` and are never silently overwritten. No sync code is in scope for the foundation milestone.

---

## Resolved in this milestone

- Avalonia 12.2.2 compiles and runs the minimal shell with 0 warnings/errors, so the 11.3.24 fallback is not currently needed.
- Serilog.AspNetCore 10.0.0 resolves and builds with the .NET 10 API; no package-line blocker found.
- SQLite ordering/DateTimeOffset issue resolved via UTC ticks converter; migration regenerated.
- Three filtered unique product-unit indexes now generate correctly using named `HasIndex` overloads; verified in regenerated migration and passing constraint tests.
- SQLite concurrency test passes with `BEGIN IMMEDIATE` serialization (no manual retry logic required in the test).
- All 93 restored packages have permissive licences (MIT/Apache-2.0/BSD-3-Clause); zero paid dependencies.

## Open decisions summary (must be closed before or during the next milestone)

1. Tax model and rates (ADR-020/028). Owner: product owner/accountant.
2. Chart of accounts codes and variance/cash-short classification (ADR-029). Owner: accountant.
3. Purchase-return valuation and invoice-discount allocation policy (BUSINESS_RULES 6, 8). Owner: product owner/accountant.
4. Authentication/hash/JWT/refresh policy and first-run bootstrap (ADR-027). Owner: technical lead.
5. LAN binding, TLS trust and host hardening policy (ADR-005). Owner: technical lead/deployment.
6. Backup retention, restore procedure and encryption at rest (ADR-030). Owner: technical lead.
7. Receipt template JSON schema/printing integration (ADR-031). Owner: product owner/technical lead.
8. Localized font bundling (Noto Nastaliq Urdu/Sindhi) and full catalog coverage (ADR-024). Owner: UI lead.
9. `HeldSales.HoldNumber` format and draft document numbering policy. Owner: technical lead.
10. Per-store vs per-branch credit-limit checks and backdated ledger entry policy. Owner: product owner/accountant.
