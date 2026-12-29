# KiryanaPOS Architecture

## 1. Purpose and current status

KiryanaPOS is an offline-first point-of-sale and retail accounting system for Pakistani kiryana (neighbourhood grocery) stores. It is designed for a single Windows PC first and a small LAN of terminals second, with a future path to PostgreSQL/cloud sync. It must run with zero recurring licence cost using only free, open-source, commercially usable components.

**Current milestone status (foundation):**

- Implemented: solution/six source projects/two test projects, Domain entities and money/quantity/costing math, EF Core SQLite model with 65 tables, initial migration with 31 integrity triggers, transaction-bound document number allocator, UTC timestamp converter, unit tests (math/costing), integration tests (schema, constraints, immutability, numbering/concurrency).
- Implemented as minimal shells: API host with Serilog, ProblemDetails, health endpoints and development Swagger UI; Avalonia desktop shell with a three-language embedded localization catalog and RTL flow direction. There are **no sale/purchase screens or business workflows yet**.
- Documented for the next milestone: business rules, chart-of-accounts proposal, receipt template format, authentication hashing, backup automation and unresolved product decisions (see `DECISIONS.md`).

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

No Avalonia Plus/Pro/Enterprise controls, commercial component libraries, paid SDKs, paid APIs, cloud hosting or mandatory subscriptions are used. `docs/LICENSES.md` lists every restored direct and transitive package with its licence (all MIT, Apache-2.0, or BSD-3-Clause; the bundled SQLite engine is public domain). See `DECISIONS.md` ADR-022 for the zero-cost gate.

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
  KiryanaPOS.Application/    ApplicationLayer marker; future use cases and interfaces (currently no workflows)
  KiryanaPOS.Contracts/      shared DTOs (HealthResponse)
  KiryanaPOS.Infrastructure/ KiryanaDbContext, configurations by module, initial migration, SqliteSchemaSql triggers,
                             DatabaseInitializer, SqliteTransactionManager, NumberSequenceAllocator, DI extension
  KiryanaPOS.Api/            Program.cs, appsettings, launchSettings, health endpoints, Serilog, Swagger
  KiryanaPOS.Desktop/        Avalonia app, MainWindow, MainWindowViewModel, LocalizationService + embedded en/ur/sd JSON
tests/
  KiryanaPOS.UnitTests/           MoneyMath/QuantityMath and WeightedAverageCost tests
  KiryanaPOS.IntegrationTests/    real SQLite file-per-test migration, constraint, trigger, numbering/concurrency tests
docs/                         REQUIREMENTS, ARCHITECTURE, DATABASE, ERD, BUSINESS_RULES, DECISIONS, LICENSES
```

### 3.2 Layer responsibilities

- **Domain** owns entity state, invariants expressible without infrastructure, enum definitions, and pure integer math (`MoneyMath`, `QuantityMath`, `WeightedAverageCost`). It must remain UI- and database-independent.
- **Application** (next milestone) will implement command/query handlers: posting sales/purchases/returns/payments/expenses/adjustments/transfers, validation, journal construction, subledger updates, number allocation via interfaces, idempotency and authorization checks. Each command is one atomic transaction.
- **Infrastructure** owns EF mapping, SQLite specifics (UTC ticks, WAL, `BEGIN IMMEDIATE`), migrations, triggers, allocator implementation, initializer and repositories/unit-of-work adapters.
- **Api** exposes versioned REST endpoints, maps exceptions to RFC 7807 ProblemDetails, configures auth (future), Swagger in Development, health checks and structured logging. It is the only DB writer/reader process.
- **Desktop** contains views/viewmodels only, binds to `Contracts` DTOs and localized resources. MVVM via CommunityToolkit.Mvvm source generators. No business rules, no direct SQL. (The current minimum shell has no API client yet; the Desktop project does not yet reference `Contracts` until the first real endpoint is integrated.)

## 4. Data architecture

- **Database:** SQLite file (`App_Data/kiryana.db` by default) with WAL, foreign keys ON, and a busy timeout. All schema changes are EF Core migrations; the initial migration creates 65 tables, 31 triggers and seed language rows.
- **Single writer:** `SqliteTransactionManager.BeginImmediateAsync` issues `BEGIN IMMEDIATE` to take the write lock before reading stock/balances/sequence values. This serializes short posting transactions on one host and prevents lost updates and negative stock without relying on optimistic retries. Readers use WAL snapshots.
- **Timestamps:** every `DateTimeOffset` is converted to UTC ticks (`INTEGER`) by `UtcDateTimeOffsetConverter`; the model snapshot/migration use `INTEGER`, not SQLite text dates, because EF Core cannot translate `ORDER BY` on `DateTimeOffset` text columns. `DateOnly` stays ISO text.
- **Money and quantity:** integer paisa/milli-unit/micro-paisa/basis points only. `Int128` intermediates prevent overflow. Tests cover rounding and weekly-average behaviour.
- **IDs:** UUIDv7 generated in the application (`Guid.CreateVersion7()`) so disconnected terminals can create globally unique keys. SQLite stores them as TEXT.
- **Immutability:** append-only tables and posted headers are protected in the ORM (`SaveChanges` rejects deletes of protected types) and by 31 SQLite triggers (append-only UPDATE/DELETE bans, header DELETE bans, draft-only DELETE conditions). Corrections are linked reversals.
- **Numbering:** `NumberSequences` unique per branch/document type/series/period; allocator runs inside the caller's transaction and increments `RowVersion`; rollback returns the number. Document format and policies are in `BUSINESS_RULES.md` section 14.
- **Concurrency:** `RowVersion` on mutable rows (updated automatically by EF) plus the immediate write lock. Stale client versions will surface as HTTP 409 once update endpoints exist.
- **Subledgers and control accounts:** `CustomerLedgerEntries`/`SupplierLedgerEntries` are append-only running-balance ledgers; `JournalLines` tag customer/supplier on AR/AP control lines. `Customers.BalancePaisa`/`Suppliers.BalancePaisa` are projections maintained in the same transaction. `BUSINESS_RULES.md` section 13.2 defines the tie-out.

See `DATABASE.md` for all 65 tables, exact columns/indexes/checks, and `ERD.md` for diagrams.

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

Planned rule: if any step throws (stock shortage, constraint/trigger, numbering, journal imbalance, concurrency conflict), the transaction rolls back completely and no number is consumed. The API process also applies migrations at startup (configurable with `Database:ApplyMigrationsOnStartup`; default true).

## 6. API surface in this milestone

- `GET /api/health/live` — liveness JSON (`HealthResponse` from `Contracts`).
- `GET /api/health/ready` — verifies SQLite connectivity and no pending migrations; returns 200 or ProblemDetails 503.
- `GET /` — redirects to `/swagger` (Swagger UI is enabled in Development only).
- Startup: Serilog request/host logging to console and rolling daily file logs (`logs/kiryana-.log`, 14 files retained), ProblemDetails for unhandled exceptions and status codes, migration initializer.
- Binding: `http://127.0.0.1:5187` by default (loopback only) until authentication and the LAN binding policy are implemented. Do not expose the API on `0.0.0.0` before auth/TLS decisions.
- No business endpoints exist yet. Authentication, authorization, rate limiting, CORS, API versioning and idempotency middleware are part of the next milestone.

## 7. Desktop architecture

- `Program.cs` starts Avalonia with platform detection (Windows/macOS/Linux). Avalonia 12.2.2 is pinned; 11.3.24 remains a documented fallback if API incompatibility is found later.
- `App.axaml` uses `FluentTheme` only — no premium theme or control package.
- `MainWindow.axaml` uses compiled bindings to `MainWindowViewModel`. All visible text is bound from `LocalizationService`; there are no literal UI strings in XAML. Selecting a language switches all labels and sets `FlowDirection` to `RightToLeft` for Urdu/Sindhi and `LeftToRight` for English.
- `LocalizationService` loads embedded JSON catalogs (`en.json`, `ur.json`, `sd.json`) from the assembly and falls back to English for missing keys; a missing key in both throws. Adding a language means adding a catalog and `LanguageOption`, not editing views.
- The Desktop project does not yet reference an HTTP client package; when API integration begins the preferred free choice is built-in `System.Net.Http.HttpClient` (with `IHttpClientFactory` if needed) rather than a paid SDK.
- Fonts: the initial shell relies on platform font fallback for Urdu/Sindhi; bundling OFL-licensed Noto fonts is recommended for consistent shaping on all machines (zero cost, but a packaging decision).

## 8. Offline-first and LAN deployment

- **Single-PC mode:** API and Desktop run on the same Windows machine. API binds loopback; SQLite file is local. No internet connection is needed.
- **LAN mode:** one host PC runs the API + SQLite; other terminals run Desktop and call the host API over the LAN. Only the host API process touches the SQLite file; never place the database file on a Windows/SMB share for multiple terminals to open directly (SQLite locking over network filesystems is unsafe).
- **Security before LAN exposure [OPEN]:** authentication (JWT or cookie with refresh sessions), password/PIN hashing, per-store/per-branch authorization, HTTPS certificate/trust for LAN, host firewall rules and binding policy must be decided before allowing non-loopback binding. `Users`, `Roles`, `Permissions`, `UserRole`, `RolePermission`, `UserSessions` and `DeviceRegistrations` tables are ready.
- **Device identity:** each terminal registers a `DeviceRegistration` with a machine fingerprint; sales/payments/returns carry `DeviceRegistrationId` where applicable.
- **Cloud sync (future):** `SyncQueue` (outbox), `SyncHistories`, `SyncConflicts`, `IdempotencyKeys` and UUIDv7 IDs prepare for a future PostgreSQL/cloud service. Financial conflicts are explicit records, never silent overwrites. No network dependency exists today.

## 9. Security and privacy design

- Password/PIN storage uses salted slow hashes only (`Users.PasswordHash`/`PinHash` text fields); exact free library/hash parameters are **[OPEN]** (proposed: ASP.NET Core Identity `PasswordHasher<T>`/PBKDF2 or Argon2 via a free OSS library).
- Refresh tokens are stored only as hashes (`UserSessions.RefreshTokenHash`); token family and revocation fields support rotation/reuse detection. `SecurityStamp` supports session invalidation.
- Audit trail: append-only `AuditLogs` records actor, correlation id, entity, before/after JSON for master changes (secrets excluded), outcome, request metadata.
- Least privilege: granular permission codes per role; system roles/accounts protected; financial documents immutable.
- Local data at rest is not encrypted initially (SQLite file). Encryption at rest needs an OS-level (BitLocker) or SQLCipher decision; SQLCipher adds a native dependency and must be checked for zero-cost/compatibility before adoption. **[OPEN]**
- Logs: Serilog writes application logs; do not log passwords, tokens, full payment references or sensitive audit payloads. Log directory is excluded from Git.

## 10. Observability and operability

- Serilog structured logs to console and rolling file with configurable levels in `appsettings.json` and `appsettings.Development.json`.
- Health endpoints for liveness/readiness; future API tests can use the exposed `public partial class Program` with `WebApplicationFactory`.
- Migrations: `DatabaseInitializer.InitializeAsync()` at startup; `dotnet ef` via local tool manifest for development. Backups are not automated yet; `BackupHistories` is the audit table for a future backup service. See `DATABASE.md` section 7 and `DECISIONS.md`.
- Configuration: connection string `ConnectionStrings:Default`, `Database:ApplyMigrationsOnStartup`, logging levels and bind `Urls` in `appsettings.json`. App secrets must not be committed.

## 11. Testing strategy

- **Unit tests (`tests/KiryanaPOS.UnitTests`):** pure integer math (`MoneyMath` line/tax/rounding/prorate/range errors, `QuantityMath` conversions, `WeightedAverageCost` receipt blending, issues, zero-stock reset, zero-cost receipts). No database or UI.
- **Integration tests (`tests/KiryanaPOS.IntegrationTests`):** 15 database tests create a fresh temp file-backed SQLite database each, run `MigrateAsync()`, use WAL and pooling disabled. They cover full schema/table/trigger/language seeding, core FK graph round-trip, check and unique constraint rejection, RowVersion concurrency, trigger and ORM immutability, sequential/rollback numbering and concurrent terminal allocation. A 16th test (`DocumentationTests`) asserts that `DATABASE.md` documents all 65 migrated tables exactly once and `ERD.md` defines an entity block for every table.
- **Future API tests:** `WebApplicationFactory` with a temp SQLite file for health, auth, posting transaction rollback, idempotency, ProblemDetails and authorization.
- **Future workflow tests:** per `BUSINESS_RULES.md` section 18, including ledger/control tie-outs and end-to-end posting.
- Tests use real SQLite rather than EF InMemory or SQLite in-memory because triggers, filtered indexes, immediate transactions and WAL semantics are part of the design.

## 12. Deployment and zero-cost distribution

- Development prerequisites: .NET 10 SDK (`10.0.401`), Git, optional VS Code + Avalonia extension. `dotnet tool restore` installs `dotnet-ef`.
- Build: `dotnet build KiryanaPOS.sln`; test: `dotnet test KiryanaPOS.sln`; API run: `dotnet run --project src/KiryanaPOS.Api`; Desktop run: `dotnet run --project src/KiryanaPOS.Desktop`.
- Create the first store/branch/admin and seed data via an onboarding command/UI to be built in the next milestone; the initial migration only seeds `Languages`.
- Distribution: self-contained or framework-dependent .NET 10 publish, Avalonia desktop executable, SQLite file under `App_Data` excluded from Git. No paid installers or hosted services required. Code signing certificates and paid store distribution are optional/paid and not required.
- Git: repository `https://github.com/Ashfaque-Khan-AK/KiryanaPOS.git`, branch `main`; build outputs, databases, logs, user files and local env files are ignored by `.gitignore`.

## 13. Principal risks and mitigations

| Risk | Impact | Mitigation / status |
|---|---|---|
| SQLite single-writer contention under many LAN terminals | busy waits, slow checkouts | short immediate transactions, WAL, retry/backoff, index discipline; future PostgreSQL target for larger stores. |
| Rounding mismatches between line, invoice and stock values | out-of-balance journals or value drift | integer math helpers and tests; deterministic remainder allocation; workflow integration tests required. |
| Weighted average + purchase-return variance misunderstanding | wrong COGS/inventory/accounting | documented formulas and proposed accounts; accountant sign-off is an open item before workflow implementation. |
| Tax treatment unclear | non-compliant invoices/receipts | schema supports per-product rates and separated tax fields; decision required before workflows. |
| Localization gaps/RTL layout issues | poor Urdu/Sindhi UX | no hardcoded UI strings, embedded catalogs, RTL flow direction; full catalog and font bundling in a later UI milestone. |
| Unauthorized LAN access before auth | data exposure | loopback-only default binding until authentication/HTTPS policy is implemented. |
| False confidence from a passing build | untested workflows | docs distinguish implemented schema/math/tests from planned workflows; no UI claiming unverified features. |
