# KiryanaPOS

Offline-first point-of-sale and retail accounting for Pakistani kiryana stores, built with **.NET 10**, **Avalonia**, **ASP.NET Core**, **EF Core** and **SQLite**. Every dependency is free/open-source and commercially usable at **zero licence cost**.

> **Milestone status: core business workflows and desktop POS screens implemented; authentication, printing, purchase returns and LAN mode are not built yet.**
> The repository contains the Clean Architecture solution, validated 65-table SQLite schema with migrations and integrity triggers, tested integer money/quantity/weighted-average-cost math, transactional posting services and REST API for products, parties, sales, sale returns, purchases, customer/supplier payments, cash sessions, expenses and reports, and an Avalonia desktop application for those workflows with English/Urdu/Sindhi localization. It runs in local single-operator mode (`owner` seeded with sentinel `!local-operator-mode`, no login). Authentication, purchase returns, stock counts/transfers, receipt printing, backups, cloud sync and LAN binding/TLS remain future work.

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

# Run all tests (28 unit + 23 integration, including 7 end-to-end workflow tests and documentation sync)
dotnet test KiryanaPOS.sln -c Release
```

### Run the API

```powershell
dotnet run --project src/KiryanaPOS.Api
```

- Default address: `http://127.0.0.1:5187` (loopback only; do not expose on LAN before authentication is implemented).
- On startup the API applies pending EF Core migrations (`Database:ApplyMigrationsOnStartup`, default `true`) and creates `App_Data/kiryana.db` under the API working directory (gitignored).
- On first startup a fresh database is seeded idempotently with the local operator (`owner`), store `MAIN` / `Main Branch` (store name configurable via `Store:Name`), default system accounts `1000`-`6400`, units, categories, payment methods, expense categories, roles/permissions, an open `FY{year}` fiscal period and an open zero-float cash session.
- Development Swagger UI: `http://127.0.0.1:5187/swagger` (the root URL redirects there).
- Health endpoints: `GET /api/health/live` and `GET /api/health/ready` (checks database connectivity and pending migrations).
- Business endpoints under `/api`: `GET /bootstrap`, `GET|POST /products`, `GET|POST /customers`, `POST /customers/{id}/payments`, `GET|POST /suppliers`, `POST /suppliers/{id}/payments`, `GET /sales`, `GET /sales/{id}`, `POST /sales`, `POST /sales/{id}/returns`, `GET /purchases`, `GET /purchases/{id}`, `POST /purchases`, `GET /cash/status`, `POST /cash/open`, `POST /cash/close`, `POST /expenses`, `GET /reports/dashboard`, `GET /reports/overview?from=&to=`.
- Validation failures return RFC 7807 ProblemDetails with a machine `code` (for example `insufficient_cash`, `credit_requires_customer`, `supplier_invoice_duplicate`) that the desktop maps to localized messages.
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

### Run the desktop application

```powershell
dotnet run --project src/KiryanaPOS.Desktop
```

- The desktop talks to the API via `ApiClient` (default `http://127.0.0.1:5187`; override with the `KIRYANA_API_URL` environment variable). It never opens SQLite.
- Pages: **Dashboard**, **POS** (product search/add, customer selection, discounts, multi-tender including payment-less customer sales with credit/advance and blank/zero tenders, receipt summary and product receipt text), **Sales** (list, detail with line discounts/taxes/payments, sale returns), **Products** (list, search, create/edit with optional opening stock), **Purchases** (list, supplier invoice purchase entry with tenders and supplier hints), **Parties** (customers/suppliers list, create/edit, customer receipts, supplier payments), **Cash & Expenses** (open/close session with float/count/variance, cash movements, expense posting) and **Reports** (date-filtered overview with KPIs, daily sales, payment methods, top products, trial balance and party balances).
- Pages are cached for the application lifetime so a POS cart survives navigation; data refreshes when a page is navigated to. The shell refreshes store/business-date/cash-drawer bootstrap after navigation and after page postings.
- All visible text is localized through embedded JSON catalogs in `src/KiryanaPOS.Desktop/Localization/{en,ur,sd}.json`; switching language updates labels and sets LTR/RTL flow direction. Server error codes are mapped to localized messages. XAML contains no hardcoded user-facing labels.
- If the API is unreachable, the shell shows a retryable connection banner.
- Cash drawer safety: cash-out postings (cash purchases, supplier payments, cash expenses and cash sale refunds) require enough expected drawer cash and otherwise fail with localized `insufficient_cash`; closing a session whose expected cash is negative fails with `cash_drawer_overdrawn` instead of posting an invalid variance.

### Add or regenerate EF Core migrations

```powershell
dotnet ef migrations add <Name> --project src/KiryanaPOS.Infrastructure --startup-project src/KiryanaPOS.Infrastructure --output-dir Persistence/Migrations
```

**Important:** if the initial migration is ever regenerated, re-add `migrationBuilder.Sql(SqliteSchemaSql.InitialImmutabilityTriggers);` to its `Up` method (and ensure the `UX_ProductUnits_*` named filtered indexes exist). Never edit an already-applied migration; add a new migration instead.

## Solution layout

```
src/
  KiryanaPOS.Domain/          Entities, enums, MoneyMath, QuantityMath, WeightedAverageCost (no dependencies)
  KiryanaPOS.Application/     Use-case contracts, calculators (sale/purchase discount and tax), AppException, discount allocation
  KiryanaPOS.Contracts/       Shared DTOs for setup, catalog, parties, sales, purchasing, cash, reports, health
  KiryanaPOS.Infrastructure/  EF Core DbContext/configurations, migration, triggers, posting services, reports, SQLite transactions
  KiryanaPOS.Api/             ASP.NET Core host, Minimal API endpoints, Serilog, ProblemDetails, Swagger, health checks
  KiryanaPOS.Desktop/         Avalonia + CommunityToolkit.Mvvm MVVM app, ApiClient, localized views/viewmodels, embedded catalogs
tests/
  KiryanaPOS.UnitTests/       Integer math, weighted-average-cost, sale/purchase calculator tests
  KiryanaPOS.IntegrationTests/ Fresh file-backed SQLite per test; schema, constraints, immutability, numbering, end-to-end workflows, docs sync
docs/                         Required design and licence documentation
```

## What is implemented and verified

- **Clean Architecture** with six source projects and two test projects; `Domain` has no project references and `Desktop` accesses data only through HTTP.
- **65 SQLite application tables** covering Core, Catalog, Inventory, Sales, Purchasing, Parties, Finance and System modules, plus **31 triggers** enforcing append-only ledgers and delete protection.
- **Integer-only arithmetic**: money in paisa (`long`), quantity in milli-units (scale 3), weighted-average cost in micro-paisa per base unit, tax in basis points. No floating point or `decimal` persisted money/quantity columns; desktop parsing/formatting uses integer-safe paths.
- **UUIDv7 identifiers**, UTC `DateTimeOffset` stored as ticks (`INTEGER`), optimistic `RowVersion`, soft deletion for masters, immutable/reversed posted transactions, historical line snapshots.
- **Weighted-average perpetual inventory** and **transaction-bound document numbering** (`BEGIN IMMEDIATE`); rollback returns the number and concurrent allocation cannot duplicate.
- **Posting workflows**: sale (cash/card/bank/wallet, split tenders, customer credit/advance, payment-less customer sale), sale return (restock/non-restock, external refund or customer credit), purchase (line/invoice discounts, tax, tenders including supplier credit), customer receipt, supplier payment, expense, cash session open/close with variance journal, product save with optional opening stock. Cash out cannot overdraw the drawer.
- **Reports**: dashboard KPIs and date-filtered overview including daily sales, payment-method totals, top products (net of posted sale returns), trial balance and party balances; integration tests assert totals and balanced journals.
- **Local seed baseline**: store/branch (`MAIN`), local `owner` operator, roles/permissions (`owner`, `cashier`), chart of accounts `1000`-`6400` including `4300` purchase price variance and `5200` cash over/short, units `PC/KG/GM/LTR/ML/DOZEN`, categories `GEN/BEV/GRO/DAI/SNA/HOU`, payment methods `CASH/CARD/BANK/WALLET`, expense categories `RENT/UTIL/SAL/TRANS/OTHER`, open fiscal year and initial zero-float cash session.
- **Avalonia desktop app** covering dashboard, POS, sales, products, purchases, parties, cash/expenses and reports with English/Urdu/Sindhi switching, RTL, localized API error mapping, connection retry banner and shell refresh on data changes.
- **Dependency licence audit**: 93 restored packages - 71 MIT, 21 Apache-2.0, 1 BSD-3-Clause; no paid or copyleft packages.

## Key domain decisions

- Settlement formula for sales and purchases: `GrandTotal = PaidTotal + AdvanceApplied + Credit`. `PaidTotal` is external `Payments` only; `AdvanceApplied` consumes customer/supplier credit; `Credit` changes the party balance. For identified parties the subledger posts the full document amount and offsets only external payments; advance application has no separate payment/ledger row.
- One unified `Payments` table handles all external money movement; cash-drawer methods also create `CashTransactions` in an open `CashSession`. Expected cash is the sum of all posted drawer `CashTransactions`, including `OpeningFloat` (session expected cash starts from zero to avoid double counting).
- Every financial posting produces a balanced `JournalEntry`/`JournalLine` set; customer/supplier subledgers reconcile to AR/AP control accounts via party-tagged journal lines.
- Sales restock returns at the original sale cost; return request `RefundMethodId` refunds the full return total externally, while omitting it credits the customer (walk-in requires external refund; split refund+credit is not exposed). Invoice discounts are allocated by line net via largest remainder; tax-exclusive pricing is the default working model and purchase tax is capitalized into inventory; purchase price variance account is `4300` and cash over/short is expense account `5200`.
- Batch/expiry tracking and purchase returns are rejected/not implemented (`batch_tracking_not_supported` for batch-tracked lines); duplicate supplier invoice numbers return HTTP 409 / `supplier_invoice_duplicate`.
- SQLite is accessed only by the host API process (never shared over a network drive). WAL mode plus `BEGIN IMMEDIATE` serializes writes. PostgreSQL/cloud sync is a future target.

Full rules, accounting mappings and formulas are in [docs/BUSINESS_RULES.md](docs/BUSINESS_RULES.md).

## Open decisions before production deployment

See [docs/DECISIONS.md](docs/DECISIONS.md) for full detail. The main ones are:

1. Tax model: final inclusive vs exclusive pricing, tax rates and recoverable purchase-tax treatment (currently tax-exclusive sales and non-recoverable purchase tax capitalized into inventory).
2. Password/PIN hashing library, authentication/authorization enforcement, first-run admin bootstrap and local operator security; LAN binding/TLS policy.
3. Purchase returns, batch/expiry allocation policy (FEFO proposed), stock counts/transfers and held-sale policy.
4. Backup automation/retention and encryption-at-rest approach.
5. Receipt template JSON schema, printing transports and bundled Urdu/Sindhi fonts.
6. Payment/expense reversal workflows and idempotency-key middleware.

## Zero-cost and licence policy

All NuGet packages are MIT, Apache-2.0 or BSD-3-Clause. The bundled SQLite engine is public domain. No Avalonia Plus/Pro/Enterprise controls, commercial component suites, paid SDKs, paid APIs, cloud hosting or subscriptions are used. Any new dependency must pass the same licence gate documented in [docs/LICENSES.md](docs/LICENSES.md).

## Repository

- Remote: `https://github.com/Ashfaque-Khan-AK/KiryanaPOS.git`
- Branch: `main`

Build outputs, SQLite databases, backups, logs and local secrets are excluded by `.gitignore`; never commit a store's live data.
