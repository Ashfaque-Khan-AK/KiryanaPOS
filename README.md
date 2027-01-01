# KiryanaPOS

Offline-first point-of-sale and retail accounting for Pakistani kiryana stores, built with **.NET 10**, **Avalonia**, **ASP.NET Core**, **EF Core** and **SQLite**. Every dependency is free/open-source and commercially usable at **zero licence cost**.

> **Milestone status: local single-PC retail workflows, authentication and permissions are implemented and tested; this is not yet a finished production retail suite.**
> The solution contains a 66-table SQLite schema with 46 integrity/consistency triggers, transactional retail workflows, an Avalonia desktop client with English/Urdu/Sindhi localization, first-run Owner setup, hashed password login, expiring/revocable sessions, API-enforced Owner/Cashier permissions (50 permissions including `finance.manage`), cashier management, Owner store settings, product package conversions/barcodes and batch/expiry flags, FEFO batch tracking, held bills, atomic stock adjustments and physical counts, inter-branch transfers with batch propagation plus draft/in-transit cancellation and partial receipt, purchase returns with negotiated credits/supplier refunds/reversal and weighted-average variance posting, payment/expense/purchase-return reversals, effective-dated price-type administration, product/category/payment-method Urdu/Sindhi translations, product image management, store-defined localization overrides, bundled OFL Urdu/Sindhi fonts, verified manual/scheduled/encrypted SQLite backup with retention and matching product-image media archive, durable receipt templates/print jobs, device registration/attribution, in-app plus automated Owner low-stock/expense notifications, optional backdated sales/expenses within an existing open fiscal period, minimum-sale/credit/no-negative-stock policy enforcement, customer/supplier chronological statements, detailed date-aware end-of-day reporting with printable HTML, finance account/fiscal-period administration, stock/slow-moving/expiry reports and full sale reversal. The API remains loopback-only with startup URL and runtime remote-IP guards. Physical printer output and font-shaping acceptance, cloud sync, secure LAN deployment, target-hardware GUI/installer acceptance and production tax/accounting sign-off beyond approved demo defaults remain environment-/policy-blocked items rather than silently implemented features.

## Documentation

| Document | Contents |
|---|---|
| [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) | Functional/non-functional requirements, status and traceability |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Clean Architecture, stack, transaction flow, deployment, security and testing strategy |
| [docs/DATABASE.md](docs/DATABASE.md) | All 66 tables, columns, indexes, check constraints, triggers and numbering |
| [docs/ERD.md](docs/ERD.md) | Module ER diagrams covering every table |
| [docs/BUSINESS_RULES.md](docs/BUSINESS_RULES.md) | Normative posting, settlement, inventory, accounting and reversal rules |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Architecture decision records and open decisions |
| [docs/API.md](docs/API.md) | Authentication, authorization and API endpoints |
| [docs/SECURITY.md](docs/SECURITY.md) | Security controls and deployment boundaries |
| [docs/PERMISSIONS.md](docs/PERMISSIONS.md) | Owner/Cashier roles and permission codes |
| [docs/LICENSES.md](docs/LICENSES.md) | Complete third-party licence audit (93 packages, all permissive) |
| [docs/TESTING.md](docs/TESTING.md) | Automated coverage and manual acceptance checks |
| [docs/DEMO_CHECKLIST.md](docs/DEMO_CHECKLIST.md) | Client demo walkthrough and hardware/manual acceptance checklist |
| [docs/TEST_RESULTS.md](docs/TEST_RESULTS.md) | Recorded Release build/test results and coverage summary |
| [docs/AUDIT_REPORT.md](docs/AUDIT_REPORT.md) | Audited findings, corrections and open release risks |
| [docs/KNOWN_ISSUES.md](docs/KNOWN_ISSUES.md) | Open high/medium/low issues with status and correction plan |
| [docs/IMPLEMENTATION_STATUS.md](docs/IMPLEMENTATION_STATUS.md) | Verified delivered features and remaining gaps |
| [docs/DATABASE_GAP_ANALYSIS.md](docs/DATABASE_GAP_ANALYSIS.md) | Schema baseline, active vs deferred tables and database risks |
| [docs/SECURITY_GAP_ANALYSIS.md](docs/SECURITY_GAP_ANALYSIS.md) | Implemented security controls, fixes and open security gaps |
| [docs/UPDATED_ROADMAP.md](docs/UPDATED_ROADMAP.md) | Phased roadmap and approval gates |
| [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) | Supported local deployment and LAN boundary |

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

# Run all tests (43 unit + 89 integration = 132, including HTTP security workflows)
dotnet test KiryanaPOS.sln -c Release
```

### Run the API

```powershell
dotnet run --project src/KiryanaPOS.Api
```

- Default address: `http://127.0.0.1:5187` (loopback only; LAN use remains unsupported until TLS and device trust are implemented).
- On startup the API applies pending EF Core migrations (`Database:ApplyMigrationsOnStartup`, default `true`) and creates `App_Data/kiryana.db` under the API working directory (gitignored).
- On first startup a fresh database is seeded idempotently with a setup-pending Owner account, store `MAIN` / `Main Branch` (store name configurable via `Store:Name`), default system accounts `1000`-`6400`, units, categories, payment methods, expense categories, exactly two roles (Owner and Cashier) and permissions, an open `FY{year}` fiscal period and an open zero-float cash session. The desktop prompts the Owner to choose a username and password on first launch; no universal password is used.
- Development Swagger UI: `http://127.0.0.1:5187/swagger` (the root URL redirects there).
- Health endpoints: `GET /api/health/live` and `GET /api/health/ready` (checks database connectivity and pending migrations).
- Authentication endpoints: `GET /api/auth/setup-status`, `POST /api/auth/setup-owner`, `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`, `POST /api/auth/change-password`. User management routes are documented in `docs/API.md`.
- Business endpoints under `/api` require an authenticated bearer session and endpoint permissions. The desktop stores the token in memory for the current run only.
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
  },
  "Backup": {
    "Directory": "backups",
    "ScheduleEnabled": false,
    "ScheduleIntervalMinutes": 1440,
    "RetentionDays": 30,
    "RetentionCount": 30,
    "EncryptionKey": ""
  }
}
```

### Optional demo data fixture (`--seed-demo`, explicit CLI only)

For client demonstrations and manual walkthroughs, an initialized loopback database with a completed Owner setup can be populated through the shared scoped DbContext, with every posted business workflow using the production application services and no raw SQL or direct posted-document mutation:

```powershell
dotnet run --project src/KiryanaPOS.Api -c Release -- --seed-demo
```

- The explicit switch applies pending migrations, rejects a setup-pending Owner account, creates/uses an open fiscal period covering the current business date, seeds the fixed demo fixture, prints a summary and exits without starting the web host. Normal startup never runs the fixture.
- Idempotency is guarded by `AppSettings` marker `demo.seed.version = "1"` plus deterministic `DEMO-*`/`CUS-DEMO*`/`SUP-DEMO*`/document lookups, so rerunning or resuming after an interruption does not duplicate accounts/products/parties/purchases/sales/expenses/held bills.
- Seeded records: 3 cashier accounts (`cashier1` active, `cashier2` active with an extra `sales.discount.item` grant and 10% discount ceiling, `cashier3` inactive; shared demo password `DemoCashier#2027`); 15 `DEMO-*` products across grocery/dairy/snacks/beverages/household with Urdu/Sindhi translations, barcodes, batch/expiry flags for milk and yogurt and 2 minimum-sale prices; 4 customers (`CUS-DEMO01..04`); 3 suppliers (`SUP-DEMO01..03`); 3 purchases (bank-paid and supplier credit, `DEMO-SI-*`); 5 sales covering cash/card/wallet/partially paid customer credit; 2 expenses (cash `DEMO-EXP-CASH-01` and bank `DEMO-EXP-UTIL-01`); 1 held bill; and a low-stock ghee stock adjustment with one unread `LOW_STOCK` Owner alert.
- Demo-only warning: the fixture uses synthetic data and a documented fixed password. Do not run it against live store data and never reuse `DemoCashier#2027` for production accounts. SQLite databases, backups and logs remain gitignored.
- Cashier identity rows (hashing, role assignment, override and audit), translation/lookup helpers and the completion marker use the shared scoped context with Owner attribution; every purchase, sale, expense, payment, stock adjustment, held bill, stock movement, journal and notification is posted by the normal transactional services.

### Run the desktop application

```powershell
dotnet run --project src/KiryanaPOS.Desktop
```

- The desktop talks to the API via `ApiClient` (default `http://127.0.0.1:5187`; override with the `KIRYANA_API_URL` environment variable). It never opens SQLite. Mutating commands use a stable `Idempotency-Key` reused across transport retries; timeout/unreachable errors map to localized messages.
- Pages: **Dashboard**, **POS**, **Products**, **Inventory**, **Purchases**, **Sales**, **Parties**, **Cash & Expenses**, **Reports**, and Owner-only **Users & permissions** and **Settings**. POS supports barcode entry, product/package-unit selection, minimum-sale-aware unit-price override where permitted, held bills, local device-header attribution and durable receipt-job creation. Settings cover store profile, default language, receipt header/footer, categories, brands, category/payment-method translation preload/edit, localized-resource overrides, finance account hierarchy and fiscal-period create/edit/close/reopen, backup policy/restore, receipt templates, print jobs, local devices and in-app notifications. Products support package units, effective-dated Retail/Wholesale/MinimumSale/PurchaseReference prices, Urdu/Sindhi names, image upload/preview and single-primary switching, barcodes and batch/expiry flags. Inventory supports batch lists, expiring/expired views, manual stock increases/decreases, damage/expiry write-offs, physical counts, movement history and inter-branch transfers (draft/dispatch/receive with batch selection, partial receipt and draft/in-transit cancellation). Purchases support batch fields, supplier returns with negotiated credits/refunds and return reversal. Sales support detail, batch returns and full reversal. Parties include payment history and standalone payment reversal; Cash & Expenses includes expense reversal plus optional backdating. Reports include stock valuation/reorder, slow-moving stock, expiry/batches, customer/supplier statements with chronological balances, detailed end-of-day with historical session semantics, printable self-contained HTML output under `MyDocuments\KiryanaPOS\Statements` and `EndOfDay` (`lang`/`dir`), and CSV export. The desktop persists its device registration id under `%LOCALAPPDATA%\KiryanaPOS\device-registration.txt`, auto-selects the matching local machine device, and requires first-run Owner setup and login before it loads business data.
- Pages are cached for the application lifetime so a POS cart survives navigation; data refreshes when a page is navigated to. The shell refreshes store/business-date/cash-drawer bootstrap after navigation and after page postings.
- All visible text is localized through embedded JSON catalogs in `src/KiryanaPOS.Desktop/Localization/{en,ur,sd}.json` (776 keys each); switching language updates labels and sets LTR/RTL flow direction. Store-defined active `LocalizedResources` overrides are loaded after sign-in with override precedence, category/payment-method names resolve current-language active translations from the same table (`CategoryName`/`PaymentMethodName`), and bundled OFL Noto Nastaliq Urdu / Noto Naskh Arabic fonts support Urdu/Sindhi rendering. Server error codes are mapped to localized messages. XAML labels and placeholders are localized (the shell brand mark `K`/`KiryanaPOS` remains a brand identifier).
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
- **66 SQLite application tables** covering Core, Catalog, Inventory, Sales, Purchasing, Parties, Finance and System modules, plus **46 triggers** enforcing append-only ledgers, delete protection, posted financial-field immutability, reversed-state finality and non-negative stock/batch balances.
- **Integer-only arithmetic**: money in paisa (`long`), quantity in milli-units (scale 3), weighted-average cost in micro-paisa per base unit, tax in basis points. No floating point or `decimal` persisted money/quantity columns; desktop parsing/formatting uses integer-safe paths.
- **UUIDv7 identifiers**, UTC `DateTimeOffset` stored as ticks (`INTEGER`), optimistic `RowVersion`, soft deletion for masters, immutable/reversed posted transactions, historical line snapshots.
- **Weighted-average perpetual inventory** and **transaction-bound document numbering** (`BEGIN IMMEDIATE`); rollback returns the number and concurrent allocation cannot duplicate.
- **Posting workflows**: sale (cash/card/bank/wallet, split tenders, store-wide customer credit limit, customer advance, payment-less customer sale, FEFO batch issue, permission-checked unit-price override and minimum-sale check, optional backdated sale inside an existing open fiscal period, optional validated device id), sale return and full sale reversal (restock/non-restock, capped external refund by paid/advance capacity with excess customer credit, batch restore), purchase (line/invoice discounts, tax, tenders including supplier credit, batch/expiry receipt), purchase return with negotiated credit/supplier refund recording and reversal (selected-batch relief, current-average stock issue, supplier credit and `4300` purchase price variance), held bill hold/resume/void with captured prices and optional device link (no stock or accounting effect until checkout), stock adjustment, physical stock count reconciliation, inter-branch transfer draft/dispatch/full-or-partial receive and draft/in-transit cancellation through `1210` in-transit accounting with batch propagation and source weighted-average restoration, customer receipt/supplier payment and standalone payment reversal, expense and expense reversal (optional backdating and Owner alerts), cash session open/close with variance journal, verified manual/scheduled/encrypted online backup/restore with retention, pre-restore safety copy and matching product-image media archive, durable receipt templates/rendered print jobs, local device registration/attribution, in-app notifications with automated deduplicated Owner low-stock and expense alerts, product save with optional opening stock/batch, effective-dated price history, product/category/payment-method translations/images, localized-resource overrides and finance account/fiscal-period administration. Cash out cannot overdraw the drawer; negative stock is rejected in services and triggers.
- **Reports**: dashboard KPIs and date-filtered overview including daily sales, payment-method totals, top products net of returns using persisted invoice-discount allocation, journal-backed income statement/balance sheet, trial balance, party balances, chronological customer/supplier statements, detailed date-aware end-of-day (latest overlapping cash session with actual open status and expected cash through the end of the selected day), stock valuation/reorder, slow-moving stock and expiry/batch reports with printable HTML and desktop CSV export; integration tests assert totals and balanced journals.
- **Local seed baseline**: store/branch (`MAIN`), setup-pending Owner account, roles/permissions (`Owner`, `Cashier`), chart of accounts `1000`-`6400` including `1210` inventory in transit, `4300` purchase price variance and `5200` cash over/short, units `PC/KG/GM/LTR/ML/DOZEN`, categories `GEN/BEV/GRO/DAI/SNA/HOU`, payment methods `CASH/CARD/BANK/WALLET`, expense categories `RENT/UTIL/SAL/TRANS/OTHER`, open fiscal year and initial zero-float cash session.
- **Avalonia desktop app** covering dashboard, POS (held bills, barcode lookup, minimum-sale-aware unit-price override, device header and receipt print job), sales (returns/reversal), products (package units, effective-dated price types/history, translations, images, barcodes and batch flags), inventory (batches, expiry report, adjustments/counts/movements/transfers with partial receipt and cancellation), purchases (batch fields, supplier returns/negotiated credits/refunds/reversal), parties (payment history/reversal), cash/expenses (expense reversal/backdating), reports (stock/slow-moving/expiry, chronological statements, detailed end-of-day printable HTML and CSV), users/permissions and settings (category/payment-method translation editor, finance account hierarchy/fiscal periods, backup policy/restore, receipt templates, print jobs, devices, notifications, localized-resource overrides, store/categories/brands), with English/Urdu/Sindhi switching, RTL, bundled fonts, localized API error mapping, stable idempotency retry keys, connection retry banner and shell refresh on data changes. The Owner-only **Users & permissions** page is registered through the `UsersViewModel` -> `UsersView` `DataTemplate`; Owner is protected/read-only with localized guidance and Deactivate/Activate actions apply only to the appropriate Cashier state.
- **Explicit demo fixture**: optional `--seed-demo` CLI switch posting realistic catalog, party, purchase, sale, held-bill, expense, cash and low-stock data through production services with marker-based idempotency and interrupted-run resume; covered by automated tests and never executed on normal startup.
- **Owner/Cashier security** with ASP.NET Core Identity PBKDF2 password hashing, local-only one-time Owner setup, random opaque bearer sessions (12-hour absolute/30-minute idle expiry), failed-login lockout, logout/revocation, per-cashier permission overrides, Owner user management, API-side checks and cashier-specific data filtering.
- **Dependency licence audit**: 93 restored packages - 71 MIT, 21 Apache-2.0, 1 BSD-3-Clause; no paid or copyleft packages.

## Key domain decisions

- Settlement formula for sales and purchases: `GrandTotal = PaidTotal + AdvanceApplied + Credit`. `PaidTotal` is external `Payments` only; `AdvanceApplied` consumes customer/supplier credit; `Credit` changes the party balance. For identified parties the subledger posts the full document amount and offsets only external payments; advance application has no separate payment/ledger row.
- One unified `Payments` table handles all external money movement; cash-drawer methods also create `CashTransactions` in an open `CashSession`. Expected cash is the sum of all posted drawer `CashTransactions`, including `OpeningFloat` (session expected cash starts from zero to avoid double counting).
- Every financial posting produces a balanced `JournalEntry`/`JournalLine` set; customer/supplier subledgers reconcile to AR/AP control accounts via party-tagged journal lines.
- Sales restock returns at the original sale cost; external refunds are capped at `min(GrandTotal, PaidTotal + AdvanceApplied) - priorRefunds`, with any remainder credited to the customer. Walk-in returns exceeding paid capacity are rejected (`refund_exceeds_paid_amount`). Invoice discounts are allocated by line net via largest remainder and persisted for sale/return reporting; tax-exclusive pricing is the default working model and purchase tax is capitalized into inventory; purchase price variance account is `4300`, inventory in transit is `1210` and cash over/short is expense account `5200`.
- Purchase returns remove stock at current weighted average, reduce supplier payable/record supplier refund and post the difference against `4300`; cumulative returns cannot exceed purchased quantities or available stock. Optional negotiated credits are positive, capped at the calculated return value, applied to subtotal then tax and used as the refund cap. Inter-branch transfers move stock and batch quantities through `1210` between dispatch and receive; partial receipts allocate remaining cost proportionally and final receipt closes the transfer, while draft/in-transit cancellation from the source branch restores weighted-average source stock, batch remaining quantity and reverses in-transit journals. Batch/expiry-tracked products use `ProductBatches` with FEFO issue and batch-preserving returns/reversals/adjustments/counts/transfers; duplicate supplier invoice numbers return HTTP 409 / `supplier_invoice_duplicate`.
- SQLite is accessed only by the host API process (never shared over a network drive). WAL mode plus `BEGIN IMMEDIATE` serializes writes with bounded busy/locked retry. The API is loopback-only at startup and runtime; LAN/TLS and PostgreSQL/cloud sync are future targets.

Full rules, accounting mappings and formulas are in [docs/BUSINESS_RULES.md](docs/BUSINESS_RULES.md).

## Approved demo defaults and production sign-off items

The client demonstration uses the approved single-PC policy defaults recorded in [docs/DECISIONS.md](docs/DECISIONS.md) (ADR-049): loopback-only deployment, tax-exclusive pricing with current configured product rates and capitalized non-recoverable purchase tax, seeded `4300`/`5200` classification, store-wide customer credit limit, no negative stock, backdating only within an existing open fiscal period, and minimum-sale enforcement requiring `sales.price.override` with `Wholesale` reference-only.

These production sign-off items remain open beyond the demo defaults:

1. Final production tax model (inclusive vs exclusive pricing, recoverable purchase tax, rates, invoice-discount taxable base) and any change to minimum-sale/wholesale or per-branch credit-limit policy.
2. LAN binding/TLS, device-trust enforcement, rate limiting and network deployment policy (loopback guards are implemented; real LAN deployment remains unsupported/unapproved).
3. Final production accounting classification/sign-off for `4300` purchase price variance and `5200` cash over/short, plus target-hardware restore/printer/installer/GUI/font-shaping acceptance.
4. Physical printing transports/spooler output and receipt template format evolution beyond HTML/JSON `{"body":"..."}`.
5. Cloud sync/conflict policy and PostgreSQL migration strategy; automatic period-end closing/retained-earnings entries, opening-balance import and remaining soft-delete/category/discount report detail.

## Zero-cost and licence policy

All NuGet packages are MIT, Apache-2.0 or BSD-3-Clause. The bundled SQLite engine is public domain. No Avalonia Plus/Pro/Enterprise controls, commercial component suites, paid SDKs, paid APIs, cloud hosting or subscriptions are used. Any new dependency must pass the same licence gate documented in [docs/LICENSES.md](docs/LICENSES.md).

## Repository

- Remote: `https://github.com/Ashfaque-Khan-AK/KiryanaPOS.git`
- Branch: `main`

Build outputs, SQLite databases, backups, logs and local secrets are excluded by `.gitignore`; never commit a store's live data.
