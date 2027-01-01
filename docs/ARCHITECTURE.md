# KiryanaPOS Architecture

## 1. Purpose and current status

KiryanaPOS is an offline-first point-of-sale and retail accounting system for Pakistani kiryana (neighbourhood grocery) stores. It is designed for a single Windows PC first and a small LAN of terminals second, with a future path to PostgreSQL/cloud sync. It must run with zero recurring licence cost using only free, open-source, commercially usable components.

**Current milestone status (core workflows + security + catalog/inventory completion):**

- Implemented foundation: solution/six source projects/two test projects, Domain entities and money/quantity/costing math, EF Core SQLite model with 66 current tables, initial migration plus additive permission-override, reversal/reporting/transfers and cashier-discount-limit migrations, 31 integrity triggers, transaction-bound document number allocator and UTC timestamp converter.
- Implemented posting workflows and API: idempotent local store baseline seed, products (with optional opening stock, package units, effective-dated Retail/Wholesale/MinimumSale/PurchaseReference price history, Urdu/Sindhi translations, product images stored under the database `media/` directory with byte-signature/SHA-256 validation, barcodes and batch/expiry flags), batch/expiry/FEFO workflows across receipts/issues/returns/reversals/adjustments/counts/transfers, categories/brands, store settings, customers/suppliers, customer receipts/supplier payments with standalone reversal, sales (multi-tender, customer credit/advance, payment-less customer sales, captured-price held bills, permission-checked unit-price override), capped-refund sale returns and full sale reversal, purchases (discounts, tax, tenders, batch/expiry, duplicate supplier invoice check, partial/full purchase returns with weighted-average variance, negotiated credits, supplier refunds and return reversal), stock adjustments, physical stock counts, inter-branch transfers through `1210` with batch propagation plus partial receipt and draft/in-transit cancellation, cash sessions (open/close with variance journal and cash-availability guard), expenses and expense reversal, verified manual/scheduled/encrypted backup with retention and matching product-image media archive, durable receipt templates/print jobs, local device registration, durable in-app notification logs, localized-resource override API (`LocalizedResources`), HTTP idempotency and busy-lock retry, stock/slow-moving/expiry/dashboard/statement reports; RFC 7807 errors with machine `code`; Serilog, health endpoints and development Swagger UI.
- Implemented desktop application: Avalonia MVVM pages for Dashboard, POS (barcode/held bills/unit-price override/durable receipt print job), Sales, Products (units/prices/price history/translations/images/barcodes/batch flags), Inventory (batches/adjustments/counts/movements/transfers with partial receipt and cancellation), Purchases (batch fields/returns/negotiated credits/refunds/reversals), Parties (payment history/reversal), Cash & Expenses (expense reversal), Reports (including stock/slow-moving/expiry and CSV export) and Owner-only Users & permissions and Settings (backup policy/restore, receipt templates, print jobs, devices, notifications, localized-resource overrides, store/categories/brands); first-run Owner setup/login, English/Urdu/Sindhi catalogs, RTL switching, bundled OFL Noto Urdu/Sindhi fonts and stable idempotency retry keys. Desktop talks HTTP only.
- Implemented security: `PasswordHasher<User>` PBKDF2 hashes, local-only Owner setup, random hashed opaque bearer sessions, expiry/lockout/revocation, API-side Owner/Cashier permission enforcement, per-cashier overrides, actor attribution, startup non-loopback URL rejection and runtime `403 loopback_only` middleware.
- Still deferred/blocked: secure LAN/TLS/device trust, physical print transport, target-hardware GUI/printer/font-shaping/installer verification, cross-row SQLite triggers for service-level invariants, cloud sync/PostgreSQL, and production tax/accounting sign-off beyond approved demo defaults (see `DECISIONS.md`). Category/payment-name translations, low-stock/expense notification automation, printable statements/EOD detail, finance account/fiscal-period administration and posted-financial/finality/non-negative consistency triggers are implemented and tested.

## 2. Technology stack and zero-cost policy

| Concern | Choice | Licence / cost |
|---|---|---|
| Runtime | .NET 10 (SDK pinned `10.0.401` in `global.json`) | MIT, free |
| Desktop UI | Avalonia 12.2.2, Fluent theme, CommunityToolkit.Mvvm 8.4.2 | MIT, free |
| API | ASP.NET Core 10 Minimal APIs, built-in ProblemDetails | MIT, free |
| Data | EF Core 10.0.16, SQLite via `Microsoft.EntityFrameworkCore.Sqlite` (SQLitePCLRaw bundle) | MIT / Apache-2.0 / SQLite public domain, free |
| OpenAPI | Swashbuckle.AspNetCore 11.0.1 (development UI) | MIT, free |
| Logging | Serilog.AspNetCore 10.0.0 + Console/File sinks | Apache-2.0, free |
| Tests | xUnit 2.9.3, `Microsoft.NET.Test.Sdk` 18.13.0 | Apache-2.0 / MIT, free |
| Tooling | `dotnet` CLI, `dotnet-ef` 10.0.16, Git, VS Code + Avalonia extension | free/open source |

No Avalonia Plus/Pro/Enterprise controls, commercial component libraries, paid SDKs, paid APIs, cloud hosting or mandatory subscriptions are used. `docs/LICENSES.md` lists every restored direct and transitive package with its licence (all MIT, Apache-2.0, or BSD-3-Clause; the bundled SQLite engine is public domain) and documents the bundled SIL OFL-1.1 Noto Urdu/Sindhi fonts. See `DECISIONS.md` ADR-022 for the zero-cost gate.

## 3. Clean Architecture

```mermaid
flowchart TB
    Desktop["KiryanaPOS.Desktop\nAvalonia + MVVM"] -->|HTTP/JSON\nContracts DTOs| API["KiryanaPOS.Api\nASP.NET Core host"]
    API --> Application["KiryanaPOS.Application\nuse cases, validation, orchestration"]
    Application --> Domain["KiryanaPOS.Domain\nentities, enums, math, rules"]
    Application --> Contracts["KiryanaPOS.Contracts\nshared DTOs"]
    API --> Contracts
    Infrastructure["KiryanaPOS.Infrastructure\nEF Core, SQLite, allocator, triggers"] --> Application
    Infrastructure --> Domain
    API --> Infrastructure
    Desktop -.-> Contracts
    Desktop -.->|offline-first means no internet needed;\nnot direct DB access| API
```

**Dependency rule:** `Domain` has no project or third-party dependencies. `Application` depends only on `Domain` (and later on abstractions it defines for persistence, clock and identity). `Infrastructure` implements those abstractions with EF Core/SQLite. `Api` is the composition root and the only project that knows both Application and Infrastructure. `Desktop` talks only to the API using `Contracts`; it never opens the database or references Infrastructure/Domain entities.

### 3.1 Solution layout

```
src/
  KiryanaPOS.Domain/          entities (Core, Catalog, Inventory, Sales, Purchasing, Parties, Finance, SystemManagement),
                             MoneyMath, QuantityMath, WeightedAverageCost, Entity/Auditable/SoftDeletable, enums
  KiryanaPOS.Application/    service interfaces, AppException, sale/purchase calculators, discount allocator
  KiryanaPOS.Contracts/      shared DTOs for setup, catalog, parties, sales, purchasing, cash, reports and health
  KiryanaPOS.Infrastructure/ KiryanaDbContext, configurations by module, initial migration, SqliteSchemaSql triggers,
                             DatabaseInitializer, SqliteTransactionManager, NumberSequenceAllocator,
                             services (Catalog, Party, Sales, Purchasing, Cash, Report, StoreSetupSeeder, PostingSupport), DI extension
  KiryanaPOS.Api/            Program.cs, PosApiEndpoints, ProblemWriter, appsettings, launchSettings, health endpoints, Serilog, Swagger
  KiryanaPOS.Desktop/        Avalonia app, MainWindow, shell/page viewmodels+views, ApiClient, Formatters,
                             LocalizationService/LocalizationManager/LocalizedText + embedded en/ur/sd JSON
tests/
  KiryanaPOS.UnitTests/           MoneyMath/QuantityMath, WeightedAverageCost and Sale/Purchase calculator tests
  KiryanaPOS.IntegrationTests/    real SQLite file-per-test migration, constraint, trigger, numbering/concurrency tests,
                                 end-to-end WorkflowTests and DocumentationTests
docs/                         REQUIREMENTS, ARCHITECTURE, DATABASE, ERD, BUSINESS_RULES, DECISIONS, LICENSES
```

### 3.2 Layer responsibilities

- **Domain** owns entity state, invariants expressible without infrastructure, enum definitions, and pure integer math (`MoneyMath`, `QuantityMath`, `WeightedAverageCost`). It must remain UI- and database-independent.
- **Application** defines service abstractions (`IApplicationServices.cs`), `AppException` (machine code + validation/conflict/not-found semantics), deterministic `DiscountAllocator`, and integer-safe `SaleCalculator`/`PurchaseCalculator`. Concrete transactional posting services live in Infrastructure behind those interfaces; business rules stay UI-independent and Domain has no infrastructure dependencies.
- **Infrastructure** owns EF mapping, SQLite specifics (UTC ticks, WAL, `BEGIN IMMEDIATE`), migrations, triggers, allocator implementation, initializer, `PostingSupport` (posting context, cash availability, journals, audit, numbering, backdated timestamp/open-period/device validation), posting services (`CatalogService`, `PartyService`, `SalesService`, `PurchasingService`, `CashService`, `FinanceAdminService`), `NotificationSupport`, `ReportService` and `StoreSetupSeeder`.
- **Api** exposes REST endpoints under `/api` (`PosApiEndpoints`), maps exceptions to RFC 7807 ProblemDetails with machine `code` (`ProblemWriter`), enforces bearer-session authentication and per-endpoint permissions, propagates correlation/HTTP/device request context via shared `PosRequestContextMiddleware` (`UsePosRequestContext`) after session authorization and before idempotency, provides Swagger in Development, health checks and structured logging. It is the only DB writer/reader process.
- **Desktop** contains views/viewmodels, `ApiClient`, `Formatters` and localized embedded catalogs; it binds to `Contracts` DTOs and server DTOs over HTTP only. MVVM via CommunityToolkit.Mvvm. No business rules, no direct SQL, no direct SQLite access.

## 4. Data architecture

- **Database:** SQLite file (`App_Data/kiryana.db` by default) with WAL, foreign keys ON, and a busy timeout. All schema changes are EF Core migrations; migrations create 66 current tables and 46 triggers (31 initial plus 15 additive consistency triggers in `20270101090000_AddConsistencyTriggers`). `StoreSetupSeeder` adds/upgrades the idempotent Owner/Cashier baseline and permission catalog (50 permissions) without overwriting store data.
- **Single writer:** `SqliteTransactionManager.BeginImmediateAsync` issues `BEGIN IMMEDIATE` to take the write lock before reading stock/balances/sequence values. This serializes short posting transactions on one host and prevents lost updates and negative stock without relying on optimistic retries. Readers use WAL snapshots.
- **Timestamps:** every `DateTimeOffset` is converted to UTC ticks (`INTEGER`) by `UtcDateTimeOffsetConverter`; the model snapshot/migration use `INTEGER`, not SQLite text dates, because EF Core cannot translate `ORDER BY` on `DateTimeOffset` text columns. `DateOnly` stays ISO text.
- **Money and quantity:** integer paisa/milli-unit/micro-paisa/basis points only. `Int128` intermediates prevent overflow. Tests cover rounding and weekly-average behaviour.
- **IDs:** UUIDv7 generated in the application (`Guid.CreateVersion7()`) so disconnected terminals can create globally unique keys. SQLite stores them as TEXT.
- **Immutability:** append-only tables and posted headers are protected in the ORM (`SaveChanges` rejects deletes of protected types) and by 46 SQLite triggers: the initial 31 (append-only UPDATE/DELETE bans, header DELETE bans, draft-only DELETE conditions) plus 15 additive triggers rejecting posted financial-field mutation, reopening reversed rows (except intentional purchase-return reversal reopening) and negative `StockBalances`/`ProductBatches`. Corrections are linked reversals.
- **Numbering:** `NumberSequences` unique per branch/document type/series/period; allocator runs inside the caller's transaction and increments `RowVersion`; rollback returns the number. Document format and policies are in `BUSINESS_RULES.md` section 14.
- **Concurrency:** `RowVersion` on mutable rows (updated automatically by EF) plus the immediate write lock. Concurrency failures map to HTTP 409 `concurrency_conflict`.
- **Subledgers and control accounts:** `CustomerLedgerEntries`/`SupplierLedgerEntries` are append-only running-balance ledgers; `JournalLines` tag customer/supplier on AR/AP control lines. `Customers.BalancePaisa`/`Suppliers.BalancePaisa` are projections maintained in the same transaction. `BUSINESS_RULES.md` section 13.2 defines the tie-out.

See `DATABASE.md` for all 66 tables, exact columns/indexes/checks, and `ERD.md` for diagrams.

## 5. Request and posting transaction flow

```mermaid
sequenceDiagram
    participant UI as Desktop terminal
    participant API as ASP.NET Core API
    participant App as Application use case
    participant DB as SQLite (host file)
    UI->>API: POST /api/... (DTO + Idempotency-Key + RowVersion)
    API->>App: dispatch command
    App->>DB: BEGIN IMMEDIATE
    App->>DB: idempotency lookup / validation reads
    App->>App: compute line amounts, tax, weighted average, journals
    App->>DB: insert header + lines + StockMovements + StockBalances
    App->>DB: allocate next number (NumberSequences row)
    App->>DB: insert JournalEntry/Lines + party ledgers + balances + Payments + CashTransactions
    App->>DB: audit log + idempotency Completed
    App->>DB: COMMIT
    API-->>UI: 201/200 DTO (or ProblemDetails on failure/rollback)
```

Implemented rule: if any step throws (stock/batch shortage, constraint/trigger, numbering, journal imbalance, insufficient drawer cash, concurrency conflict), the transaction rolls back completely and no number is consumed. Authenticated mutating `/api` requests are handled by `IdempotencyMiddleware` (stored request hash/response, replay and conflict checks retained 24 hours). The API process applies migrations at startup (configurable with `Database:ApplyMigrationsOnStartup`; default true).

## 6. API surface in this milestone

- `GET /api/health/live` — liveness JSON (`HealthResponse` from `Contracts`).
- `GET /api/health/ready` — verifies SQLite connectivity and no pending migrations; returns 200 or ProblemDetails 503.
- `GET /api/bootstrap` — store/branch/operator overview, business date, open cash session expected cash and catalogs/parties.
- Auth/security: `/api/auth/setup-status`, `/api/auth/setup-owner` (loopback only), `/api/auth/login`, `/api/auth/logout`, `/api/auth/me`, `/api/auth/change-password`, plus Owner user/permission management routes.
- Catalog/settings: `GET|POST /api/products`, product units/prices, product barcode lookup and barcode CRUD, `GET|POST /api/categories`, `GET|POST /api/brands`, category/payment-method translation routes under `/api/categories/{id}/translations` and `/api/payment-methods/{id}/translations` (`LocalizedResources` namespaces `CategoryName`/`PaymentMethodName`), `GET|PUT /api/settings/store`.
- Parties: `GET|POST /api/customers`, `POST /api/customers/{id}/payments`, `GET|POST /api/suppliers`, `POST /api/suppliers/{id}/payments`, `GET /api/payments`, `POST /api/payments/{id}/reverse`.
- Inventory: `GET /api/inventory/movements`, `GET /api/inventory/batches`, `GET /api/inventory/batches/report`, `POST /api/inventory/adjustments`, `POST /api/inventory/counts/reconcile`, `GET /api/inventory/transfer-branches`, `GET|POST /api/inventory/transfers`, `POST /api/inventory/transfers/{id}/dispatch`, `POST /api/inventory/transfers/{id}/receive`.
- Sales: `GET /api/sales`, `GET /api/sales/{id}`, `POST /api/sales` (optional `saleDateUtc`/`deviceRegistrationId`; minimum-sale and credit/stock checks), sale hold/resume/void routes under `/api/sales/holds` (optional device link), `POST /api/sales/{id}/returns`, `POST /api/sales/{id}/reverse`.
- Purchasing: `GET /api/purchases`, `GET /api/purchases/{id}`, `POST /api/purchases`, `POST /api/purchases/{id}/returns`, `GET /api/purchase-returns`, `POST /api/purchase-returns/{id}/reverse`.
- Cash and expenses: `GET /api/cash/status`, `POST /api/cash/open`, `POST /api/cash/close`, `POST /api/expenses` (optional `expenseDateUtc`/`deviceRegistrationId`, Owner alerts), `POST /api/expenses/{id}/reverse`.
- Backups: `GET|POST /api/backups`, `GET /api/backups/policy`, `POST /api/backups/scheduled/run`, `POST /api/backups/{id}/restore` (`backup.manage`); SQLite online backup with SHA-256 verification, matching `.media` product-image ZIP sidecar, mandatory pre-restore safety copy, retention pruning, optional AES-256-GCM encryption and transactional media-tree replacement on restore. `BackupSchedulerService` runs the shared due-check path.
- Printing/system: receipt template CRUD and print-job create/list/status routes, local device registration/revocation and notification create/list/read routes; see `API.md` for exact paths/permissions.
- Reports: `GET /api/reports/dashboard`, `GET /api/reports/overview?from=yyyy-MM-dd&to=yyyy-MM-dd`, `GET /api/reports/stock`, `GET /api/reports/slow-moving?days={int}`, `GET /api/reports/expiry?withinDays={int}`, customer/supplier statement routes under `/api/reports/customers/{id}/statement` and `/api/reports/suppliers/{id}/statement`, and `GET /api/reports/end-of-day?date=yyyy-MM-dd`.
- Finance administration: `GET|POST /api/finance/accounts`, `GET|POST /api/finance/fiscal-periods`, `POST /api/finance/fiscal-periods/{id}/close`, `POST /api/finance/fiscal-periods/{id}/reopen` (`finance.manage`).
- Errors use RFC 7807 ProblemDetails (`application/problem+json`) with `code` and `detail`; known codes include validation codes (`insufficient_cash`, `cash_drawer_overdrawn`, `credit_requires_customer`, `supplier_invoice_duplicate`, `cash_session_required`, `insufficient_stock`, `insufficient_batch_stock`, `batch_number_required`, `expiry_date_required`, `batch_details_conflict`, `held_sale_invalid`, `held_sale_expired`, `negotiated_credit_invalid`, `backup_encryption_key_missing`, `template_code_exists`, `print_template_invalid`, `print_job_status_invalid`, `print_copies_invalid`, `device_fingerprint_conflict`, `notification_channel_unsupported`, `loopback_only`), idempotency errors and `concurrency_conflict`, `not_found`, `invalid_request`, `invalid_json`, `server_error`.
- `GET /` redirects to `/swagger` (Swagger UI enabled in Development only).
- Startup: Serilog request/host logging to console and rolling daily file logs (`logs/kiryana-.log`, 14 files retained), ProblemDetails for unhandled exceptions and status codes, migration initializer and local baseline seeder.
- Binding: `http://127.0.0.1:5187` by default (loopback only). Startup rejects configured non-loopback URLs and runtime non-loopback requests receive `403 loopback_only`. Do not expose the API on a LAN interface until TLS, device trust and the LAN binding/deployment policy are implemented and tested.
- Implemented middleware: `PosRequestContextMiddleware` handles correlation/HTTP/device attribution; authenticated mutating `/api` requests support `Idempotency-Key` replay protection (24-hour retention, SHA-256 request hash, 409 mismatch/in-progress/failed). Deferred API work: LAN TLS/device-trust enforcement, network rate limiting, CORS and API versioning.

## 7. Desktop architecture

- `Program.cs` starts Avalonia with platform detection (Windows/macOS/Linux). Avalonia 12.2.2 is pinned; 11.3.24 remains a documented fallback if API incompatibility is found later.
- `App.axaml` uses `FluentTheme` only — no premium theme or control package.
- `MainWindowViewModel` hosts page viewmodels cached for the app lifetime (so POS cart state survives navigation), refreshes bootstrap/store/business-date/cash-drawer info on navigation and after page `DataChanged` notifications, and shows a retryable API-unreachable banner. `PageViewModel` provides the shared busy/error/data-changed pattern.
- `ApiClient` uses built-in `System.Net.Http.HttpClient` (no paid SDK), defaults to `http://127.0.0.1:5187`, honors `KIRYANA_API_URL`, generates one stable `Idempotency-Key` per logical mutating command and reuses it on transport retries, maps ProblemDetails `code` values to localized error keys and surfaces timeout/unreachable responses distinctly (unit-tested with a custom handler test seam). `Formatters` parses/formats money with integer arithmetic.
- Pages are implemented for Dashboard, POS (barcode lookup, unit selection, unit-price override, held bills and durable receipt job creation), Sales (detail/returns/reversal), Products (list/search/create/edit, package units, effective-dated price types/history, Urdu/Sindhi translations, product images with local file picker/preview, barcodes, batch/expiry flags), Inventory (batches, adjustments, physical counts, movements, transfers with partial receipt and draft/in-transit cancellation), Purchases (list/detail/create with supplier hints, batch fields, returns, negotiated credits, refunds, return reversal), Parties (customers/suppliers, editor, receipts/payments, payment history/reversal), Cash & Expenses (session/cash movements/expenses, expense reversal), Reports (KPIs, daily sales, payment methods, top products, trial balance, party balances, stock valuation/reorder, slow-moving, expiry/batches, CSV export plus customer/supplier statements, detailed end-of-day and printable self-contained HTML under `MyDocuments\KiryanaPOS\Statements`/`EndOfDay`), and Owner-only Users & permissions and Settings (store profile, language, receipt header/footer, categories, brands, category/payment-method translation editor, localized-resource overrides, finance account hierarchy/fiscal-period lifecycle, backup policy/restore, receipt templates, print jobs, devices, notifications). `DeviceIdentity` persists the local device registration id per user under `%LOCALAPPDATA%\KiryanaPOS\device-registration.txt` and `ApiClient` sends it via `X-Device-Registration-Id`, auto-selecting/clearing the matching machine registration on list/register/revoke; bootstrap category/payment-method names are mapped to active translations for the current language.
- `MainWindow.axaml` and page views use compiled bindings. All visible text resolves through `LocalizationService`/`LocalizedText` from embedded catalogs; XAML labels and placeholders are localized (the shell brand mark `K` and `KiryanaPOS` remain brand identifiers). Selecting a language switches all labels and sets `FlowDirection` to `RightToLeft` for Urdu/Sindhi and `LeftToRight` for English while preserving loaded data.
- `LocalizationService`/`LocalizationManager` load embedded JSON catalogs (`en.json`, `ur.json`, `sd.json`) and store-defined active overrides, falling back to English when a key is absent in the requested catalog; a missing key everywhere throws. Lookup precedence is override for requested language, requested catalog, default-language override, then default catalog. Adding a language means adding a catalog and `LanguageOption`, not editing views; validation checks key and placeholder parity (776 keys each) and scans referenced keys. Sign-in loads active overrides and logout clears them. Category and payment-method names resolve current-language active translations from `LocalizedResources` with stored base-name fallback; statements/EOD printable HTML include `lang` and `dir` attributes.
- Fonts: bundled OFL Google Noto variable fonts under `src/KiryanaPOS.Desktop/Assets/Fonts` provide `NotoNastaliqUrdu-Variable.ttf` for Urdu and `NotoNaskhArabic-Variable.ttf` for Sindhi, embedded as Avalonia resources with licences in `docs/LICENSES.md`; English uses the default font. Manual shaping acceptance on target Windows machines/printers remains a hardware check.

## 8. Offline-first and LAN deployment

- **Single-PC mode:** API and Desktop run on the same Windows machine. API binds loopback; SQLite file is local. No internet connection is needed.
- **LAN mode:** one host PC runs the API + SQLite; other terminals run Desktop and call the host API over the LAN. Only the host API process touches the SQLite file; never place the database file on a Windows/SMB share for multiple terminals to open directly (SQLite locking over network filesystems is unsafe).
- **Security before LAN exposure [OPEN]:** authentication, Owner/Cashier API permissions, startup URL guard and runtime remote-IP rejection are implemented. HTTPS certificate/trust, device-trust enforcement, host firewall rules and binding policy must be decided before allowing non-loopback binding. `Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `UserPermissionOverrides`, `UserSessions` and `DeviceRegistrations` support the current/future design.
- **Device identity:** local device registration records normalized code, type, fingerprint hash and trusted/active/revocation state with active-fingerprint conflict checks and audit. Print jobs link to an active trusted device; sales/held bills store validated optional `DeviceRegistrationId` or validated header attribution, and audit rows carry the validated device/correlation context. Expenses have no device column, so device linkage is recorded via request context/audit metadata. Device attribution is local bookkeeping, not network trust enforcement.
- **HTTP idempotency:** `IdempotencyKeys` protects authenticated mutating commands carrying `Idempotency-Key`; replay/mismatch/concurrency/restart/expiry/in-progress/failed behavior is integration-tested and desktop retries reuse the same key per logical command.
- **Cloud sync (future):** `SyncQueue` (outbox), `SyncHistories`, `SyncConflicts` and UUIDv7 IDs prepare for a future PostgreSQL/cloud service. Financial conflicts are explicit records, never silent overwrites. No network dependency exists today.

## 9. Security and privacy design

- Password storage uses ASP.NET Core Identity `PasswordHasher<User>` PBKDF2 hashes; PIN login remains deferred.
- Refresh tokens are stored only as hashes (`UserSessions.RefreshTokenHash`); token family and revocation fields support rotation/reuse detection. `SecurityStamp` supports session invalidation.
- Audit trail: append-only `AuditLogs` records actor, entity, action and summary for implemented postings/master changes (`PostingSupport.AddAudit`), with correlation id, HTTP method/path/IP and validated device id from request context. Category/brand/store profile, localization, category/payment-method translation and finance account/period changes capture before/after JSON. Older admin audit actions that still carry summary-only details remain a residual hardening item. Secrets are excluded.
- Least privilege: granular permission codes per role; system roles/accounts protected; financial documents immutable.
- Local live SQLite file is not encrypted by the app; encryption at rest needs an OS-level (BitLocker) or SQLCipher decision (SQLCipher adds a native dependency requiring zero-cost/compatibility review). Backup files, including matching `.media` product-image archives, can be encrypted with optional AES-256-GCM via `Backup:EncryptionKey`; key management remains an operator responsibility. **[OPEN for live database]**
- Logs: Serilog writes application logs; do not log passwords, tokens, full payment references or sensitive audit payloads. Log directory is excluded from Git.

## 10. Observability and operability

- Serilog structured logs to console and rolling file with configurable levels in `appsettings.json` and `appsettings.Development.json`.
- Health endpoints for liveness/readiness; workflow integration tests exercise services against fresh SQLite files and `SecurityWorkflowTests` exercise HTTP auth/permission workflows plus `SystemManagementTests`/`BackupEncryptionAndPrintTests`/`ReportTests`/`BatchTrackingTests` cover new workflows. Broader GUI automation and genuine non-loopback network tests remain acceptance work.
- Migrations: `DatabaseInitializer.InitializeAsync()` applies migrations, PRAGMAs and the idempotent local baseline seed at startup; `dotnet ef` via local tool manifest for development. Verified manual and scheduled online backup/restore is implemented through `BackupService`/`BackupHistories` (SHA-256 verification, containment checks, matching `.media` product-image archive sidecar, mandatory pre-restore backup, migration re-run, retention pruning and optional AES-256-GCM encryption). See `DATABASE.md` section 7 and `DECISIONS.md`.
- Configuration: connection string `ConnectionStrings:Default`, `Database:ApplyMigrationsOnStartup`, `Store:Name`/`Store:BranchName`/`Store:OperatorName` overrides, `Backup:Directory`/`Backup:ScheduleEnabled`/`Backup:ScheduleIntervalMinutes`/`Backup:RetentionDays`/`Backup:RetentionCount`/`Backup:EncryptionKey`, logging levels and bind `Urls` in `appsettings.json`. App secrets/backup keys must not be committed.

## 11. Testing strategy

- **Unit tests (`tests/KiryanaPOS.UnitTests`):** 43 tests covering pure integer math (`MoneyMath` line/tax/rounding/prorate/range errors, `QuantityMath` conversions, `WeightedAverageCost` receipt blending, issues, zero-stock reset, zero-cost receipts), discount allocation, sale/purchase calculators, localization parity/referenced-key scanning (776 keys each), localization hardcoded-placeholder checks, desktop presentation logic (localized product preference/search and per-language resource override precedence including inactive suppression, POS unit-price override parsing/reset/validation) and `ApiClient` idempotency retry/timeout/unreachable behavior. No database or UI.
- **Integration tests (`tests/KiryanaPOS.IntegrationTests`):** 89 tests using fresh temp file-backed SQLite per test; cover full schema and migrations (66 tables, 46 triggers), constraints, concurrency, business scenarios/workflows, held bills, sale returns/reversal with capped credit refunds, purchase returns/refunds/reversal/negotiated credits and weighted-average variance, batch/expiry/FEFO workflows, stock adjustments/counts/transfers including cancellation and partial receipt, product/category/payment-method translations, effective price types/product images, localized-resource overrides, payment/expense reversals, verified/scheduled/encrypted backup and retention with media archive restore, durable print templates/jobs, device registration/attribution and automated notification workflows, stock/slow-moving statements/EOD finance administration reports, backdated posting/open-period enforcement, SQLite busy-lock retry, barcode rules, discounted multi-product top-product reporting, documentation sync and HTTP authentication/permission/idempotency/closure endpoint workflows (`SecurityWorkflowTests`), the 8 deferred workflow tests (`DeferredWorkflowTests`), the explicit demo fixture's idempotency/resume/fiscal-period rollover/accounting checks (`DemoDataSeederTests`), and static Users-page template/state/localization regression checks (`DesktopTemplateTests`).
- **Desktop verification status:** desktop Release build succeeds and localization catalog/placeholder/override logic checks pass. A fresh manual end-to-end UI smoke on target Windows hardware (English/Urdu/Sindhi switching with loaded data and bundled font shaping, RTL, products/search/edit/duplicate errors, price history, translations including category/payment-method selection/preload/save, image upload/preview/primary/delete, batch flags/selectors, POS cash/credit/advance/payment-less flows and unit-price override, held bills, barcode lookup, sale returns/reversal, purchases/returns/negotiated credits/refunds/reversal, inventory counts/transfers/partial receipt/cancellation, parties/payment reversal, cash session/expense reversal, backup policy/restore, templates/print jobs/devices/notifications/localization overrides, finance account hierarchy/fiscal period create/close/reopen, reports including stock/slow-moving/expiry/statements/EOD printable HTML and CSV, readiness and API-unreachable retry banner) remains a required release acceptance step; automated desktop UI tests are future work. See `docs/DEMO_CHECKLIST.md`.
- **Future automated tests:** expanded ProblemDetails coverage, desktop UI automation, target-hardware printer/installer/font-shaping/network checks, and deferred policy/cloud workflows if approved.
- Tests use real SQLite rather than EF InMemory or SQLite in-memory because triggers, filtered indexes, immediate transactions and WAL semantics are part of the design.

## 12. Deployment and zero-cost distribution

- Development prerequisites: .NET 10 SDK (`10.0.401`), Git, optional VS Code + Avalonia extension. `dotnet tool restore` installs `dotnet-ef`.
- Build: `dotnet build KiryanaPOS.sln`; test: `dotnet test KiryanaPOS.sln`; API run: `dotnet run --project src/KiryanaPOS.Api`; Desktop run: `dotnet run --project src/KiryanaPOS.Desktop`.
- First API startup migrates and seeds the idempotent baseline: store `MAIN`/Main Branch, setup-pending Owner, exactly Owner/Cashier roles and permissions, chart of accounts `1000`-`6400`, units, categories, payment methods, expense categories, open fiscal year and initial zero-float cash session. The first local desktop launch prompts for Owner credentials. Store/branch defaults can be configured with `Store:Name` and `Store:BranchName`.
- Distribution: self-contained or framework-dependent .NET 10 publish, Avalonia desktop executable, SQLite file under `App_Data` excluded from Git. No paid installers or hosted services required. Code signing certificates and paid store distribution are optional/paid and not required.
- Git: repository `https://github.com/Ashfaque-Khan-AK/KiryanaPOS.git`, branch `main`; build outputs, databases, logs, user files and local env files are ignored by `.gitignore`.

## 13. Principal risks and mitigations

| Risk | Impact | Mitigation / status |
|---|---|---|
| SQLite single-writer contention under many LAN terminals | busy waits, slow checkouts | short `BEGIN IMMEDIATE` transactions, WAL, connection timeout, index discipline and bounded busy/locked retry (5 attempts, exponential backoff; integration-tested against an external lock); LAN stress testing remains future work; PostgreSQL is the future target for larger stores. |
| Rounding mismatches between line, invoice and stock values | out-of-balance journals or value drift | integer math helpers and tests; deterministic largest-remainder discount allocation; workflow integration tests assert balanced journals and report totals. |
| Weighted average + purchase-return variance misunderstanding | wrong COGS/inventory/accounting | documented formulas, seeded `4300` purchase price variance; purchase returns, negotiated credits and variance posting implemented and covered by `FeatureWorkflowTests`/`BatchTrackingTests`; final variance classification still needs accountant sign-off (ADR-029). |
| Tax treatment unclear | non-compliant invoices/receipts | tax-exclusive pricing and capitalized non-recoverable purchase tax implemented as working defaults; final treatment remains open in ADR-020/028. |
| Localization gaps/RTL layout issues | poor Urdu/Sindhi UX | full implemented-screen catalogs `en/ur/sd` with parity checks, localized error code mapping, RTL flow direction, product translations, store-defined resource overrides with precedence and bundled OFL Noto Nastaliq Urdu / Noto Naskh Arabic fonts; manual target-hardware shaping acceptance remains open. |
| LAN transport without TLS/device trust | credential/data exposure | loopback-only default binding; LAN deployment remains unsupported. |
| False confidence from a passing build | untested workflows | docs distinguish implemented workflows from deferred ones; automated unit/integration tests and manual UI smoke checks cover current screens; remaining gaps listed in REQUIREMENTS.md/DECISIONS.md. |
