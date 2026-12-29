# KiryanaPOS

Offline-first point-of-sale and retail accounting for Pakistani kiryana stores, built with **.NET 10**, **Avalonia**, **ASP.NET Core**, **EF Core** and **SQLite**. Every dependency is free/open-source and commercially usable at **zero licence cost**.

> **Milestone status: foundation complete; business workflows and POS screens are not built yet.**
> This repository currently contains the Clean Architecture scaffold, a validated 65-table SQLite schema with migrations and integrity triggers, tested integer money/quantity/weighted-average-cost math, minimal API and Avalonia desktop shells, and full design/licence documentation. It does **not** yet contain sale/purchase screens, posting workflows, authentication or reports.

## Documentation

| Document | Contents |
|---|---|
| [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) | Functional/non-functional requirements, status and traceability |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Clean Architecture, stack, transaction flow, deployment, security and testing strategy |
| [docs/DATABASE.md](docs/DATABASE.md) | All 65 tables, columns, indexes, check constraints, triggers and numbering |
| [docs/ERD.md](docs/ERD.md) | Module ER diagrams covering every table |
| [docs/BUSINESS_RULES.md](docs/BUSINESS_RULES.md) | Normative posting, settlement, inventory, accounting and reversal rules |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Architecture decision records and open decisions |
| [docs/LICENSES.md](docs/LICENSES.md) | Complete third-party licence audit (93 packages, all permissive) |

## Prerequisites

- Windows 10/11 (development is on Windows; Avalonia is cross-platform capable)
- [.NET 10 SDK](https://dotnet.microsoft.com/) **10.0.401** (pinned in `global.json`)
- Git
- Optional: VS Code with the recommended `AvaloniaTeam.vscode-avalonia` extension

No paid IDE, controls, SDKs, cloud services or subscriptions are required.

## Quick start

```powershell
# Restore local tools (dotnet-ef 10.0.16) and packages
dotnet tool restore
dotnet restore KiryanaPOS.sln

# Build (expected: 0 warnings, 0 errors)
dotnet build KiryanaPOS.sln -c Release

# Run all tests (28 unit + 16 integration, including documentation sync)
dotnet test KiryanaPOS.sln -c Release
```

### Run the API

```powershell
dotnet run --project src/KiryanaPOS.Api
```

- Default address: `http://127.0.0.1:5187` (loopback only; do not expose on LAN before authentication is implemented).
- On startup the API applies pending EF Core migrations and creates `App_Data/kiryana.db` under the API working directory (gitignored).
- Development Swagger UI: `http://127.0.0.1:5187/swagger` (the root URL redirects there).
- Health endpoints: `GET /api/health/live` and `GET /api/health/ready` (checks database connectivity and pending migrations).
- Logs: console and rolling daily files under `logs/kiryana-.log`.

Configuration lives in `src/KiryanaPOS.Api/appsettings.json`:

```json
{
  "Urls": "http://127.0.0.1:5187",
  "ConnectionStrings": {
    "Default": "Data Source=App_Data/kiryana.db;Foreign Keys=True;Default Timeout=15;Pooling=True"
  },
  "Database": {
    "ApplyMigrationsOnStartup": true
  }
}
```

### Run the desktop shell

```powershell
dotnet run --project src/KiryanaPOS.Desktop
```

The current desktop window is a localization shell: it shows English, Urdu (`ur`) and Sindhi (`sd`) language options and switches all labels plus layout direction (LTR/RTL) at runtime. There are no POS data screens yet. Catalog strings live in `src/KiryanaPOS.Desktop/Localization/{en,ur,sd}.json`; XAML contains no hardcoded user-facing labels.

### Add or regenerate EF Core migrations

```powershell
dotnet ef migrations add <Name> --project src/KiryanaPOS.Infrastructure --startup-project src/KiryanaPOS.Infrastructure --output-dir Persistence/Migrations
```

**Important:** if the initial migration is ever regenerated, re-add `migrationBuilder.Sql(SqliteSchemaSql.InitialImmutabilityTriggers);` to its `Up` method (and ensure the `UX_ProductUnits_*` named filtered indexes exist). Never edit an already-applied migration; add a new migration instead.

## Solution layout

```
src/
  KiryanaPOS.Domain/          Entities, enums, MoneyMath, QuantityMath, WeightedAverageCost (no dependencies)
  KiryanaPOS.Application/     Use-case layer placeholder (workflows belong here next)
  KiryanaPOS.Contracts/       Shared DTOs (HealthResponse)
  KiryanaPOS.Infrastructure/  EF Core DbContext, module configurations, migration, triggers, SQLite services
  KiryanaPOS.Api/             ASP.NET Core host, Serilog, ProblemDetails, Swagger, health checks
  KiryanaPOS.Desktop/         Avalonia + CommunityToolkit.Mvvm shell, embedded localization catalogs
tests/
  KiryanaPOS.UnitTests/       Integer math and weighted-average-cost tests
  KiryanaPOS.IntegrationTests/ Fresh file-backed SQLite per test; schema, constraints, immutability, numbering
docs/                         Required design and licence documentation
```

## What is implemented and verified

- **Clean Architecture** with six source projects and two test projects; `Domain` has no project references.
- **65 SQLite application tables** covering Core, Catalog, Inventory, Sales, Purchasing, Parties, Finance and System modules, plus **31 triggers** enforcing append-only ledgers and delete protection.
- **Integer-only arithmetic**: money in paisa (`long`), quantity in milli-units (scale 3), weighted-average cost in micro-paisa per base unit, tax in basis points. No floating point or `decimal` persisted money/quantity columns.
- **UUIDv7 identifiers**, UTC `DateTimeOffset` stored as ticks (`INTEGER`), optimistic `RowVersion`, soft deletion for masters, immutable/reversed posted transactions, historical line snapshots.
- **Weighted-average perpetual inventory** formulas in `WeightedAverageCost` and **document numbering allocator** bound to an active transaction (`BEGIN IMMEDIATE`); concurrent-terminal allocation and rollback tests pass.
- **Minimal API** with Serilog, RFC 7807 ProblemDetails, Swagger in Development, health endpoints, startup migrations.
- **Minimal Avalonia desktop shell** with embedded `en`/`ur`/`sd` catalogs and RTL switching.
- **Dependency licence audit**: 93 restored packages - 71 MIT, 21 Apache-2.0, 1 BSD-3-Clause; no paid or copyleft packages.

## Key domain decisions

- Settlement formula for sales and purchases: `GrandTotal = PaidTotal + AdvanceApplied + Credit`. `PaidTotal` is external `Payments` only; `AdvanceApplied` consumes customer/supplier credit; `Credit` changes the party balance. Advance application has no separate payment/ledger row; it is reflected in the running balance.
- One unified `Payments` table handles all external money movement; cash methods also create `CashTransactions` and require an open `CashSession`.
- Every financial posting produces a balanced `JournalEntry`/`JournalLine` set; customer/supplier subledgers reconcile to AR/AP control accounts via party-tagged journal lines.
- Sales restock returns at the original sale cost; purchase returns issue at current weighted average and record `PurchasePriceVariancePaisa`.
- SQLite is accessed only by the host API process (never shared over a network drive). WAL mode plus `BEGIN IMMEDIATE` serializes writes. PostgreSQL/cloud sync is a future target.

Full rules, accounting mappings and formulas are in [docs/BUSINESS_RULES.md](docs/BUSINESS_RULES.md).

## Open decisions before business workflows

See [docs/DECISIONS.md](docs/DECISIONS.md) for full detail. The main ones are:

1. Tax model: inclusive vs exclusive retail prices, rates, purchase-tax recoverability (currently tax-exclusive sales and non-recoverable purchase tax are documented working assumptions).
2. Final chart-of-accounts codes and classification of Purchase Price Variance and Cash Over/Short.
3. Purchase/sale return discount-allocation policy, and batch allocation policy (FEFO proposed).
4. Password/PIN hashing library and authentication scheme; LAN binding/TLS policy.
5. Backup automation/retention and encryption-at-rest approach.
6. Receipt template JSON schema, printing transports and bundled Urdu/Sindhi fonts.
7. Seed/onboarding data (store, branch, admin user, roles, units, accounts, payment methods, number sequences) - only `Languages` is seeded today.

## Zero-cost and licence policy

All NuGet packages are MIT, Apache-2.0 or BSD-3-Clause. The bundled SQLite engine is public domain. No Avalonia Plus/Pro/Enterprise controls, commercial component suites, paid SDKs, paid APIs, cloud hosting or subscriptions are used. Any new dependency must pass the same licence gate documented in [docs/LICENSES.md](docs/LICENSES.md).

## Repository

- Remote: `https://github.com/Ashfaque-Khan-AK/KiryanaPOS.git`
- Branch: `main`

Build outputs, SQLite databases, backups, logs and local secrets are excluded by `.gitignore`; never commit a store's live data.
