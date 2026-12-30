# KiryanaPOS Test Results

**Run date:** 2026-12-30  
**Configuration:** Release (`net10.0`) on Windows  
**Environment:** Working tree at `D:\Projects\KiryanaPOS`

**Package:** Release portable Windows output published to `artifacts/windows-x64` after the verified Release test run.

## Commands and observed results

```powershell
dotnet restore KiryanaPOS.sln
```

Observed: restore completed for solution projects (all projects up-to-date on final run).

```powershell
dotnet test KiryanaPOS.sln -c Release -m:1
```

Observed final result:

| Test assembly | Failed | Passed | Skipped | Total | Duration |
|---|---:|---:|---:|---:|---|
| KiryanaPOS.UnitTests.dll | 0 | 36 | 0 | 36 | 975 ms |
| KiryanaPOS.IntegrationTests.dll | 0 | 54 | 0 | 54 | 2 m 35 s |
| **Total** | **0** | **90** | **0** | **90** | — |

The latest Release test run completed on 2026-12-30 after the cashier discount limit migration and nullable-reference cleanup. The solution build reported no warnings or errors. Integration tests use temporary file-backed SQLite databases and apply production EF migrations through the integration host.

**Environment footnote:** An earlier invocation of the exact test command stalled in MSBuild worker startup and was terminated by the command timeout. The final Release run completed with 90 passed, 0 failed, 0 skipped.

## Coverage summary

### Unit tests (36)
- `LocalizationAndCalculatorTests` (4): sale invoice-discount/tax allocation, purchase invoice-discount/tax capitalization, calculator overflow rejected as validation error, localization key/placeholder parity and referenced-key/placeholder checks across `en`/`ur`/`sd` (559 keys each).
- `MoneyAndQuantityMathTests`: integer money/line/tax rounding, proration, range validation, exact rational quantity conversion.
- `WeightedAverageCostTests`: first receipt, blended receipt, issue at current average, zero-stock reset, zero-cost receipt, depletion/invalid cases.

### Integration tests (54)
- `BusinessScenarioTests` (20): 16 supplied business scenarios plus accounting/regression scenarios, opening float/expected cash, expired price rejection, party payment reference/trimming, return allocation rounding and rollback/concurrency checks.
- Financial statement integration coverage verifies period income/expense totals, net income and balance sheet reconciliation to posted journal balances.
- `FeatureWorkflowTests` (5): purchase-return weighted-average accounting/variance and partial/full reversal status, duplicate-product cumulative stock rejection/rollback, held-bill lifecycle/no-posting/resume/completion/replay/void/expiry and captured price stability, inactive product barcode lookup rejection, credit-sale refund cap/customer-credit accounting.
- `SecurityWorkflowTests` (5): HTTP Owner setup/login/session/logout, failed-login lockout/account deactivation, permission enforcement and Owner-granted cashier permissions plus workflow endpoints, cashier discount ceiling enforcement, idempotency replay/body mismatch/concurrent retry/restart persistence.
- `WorkflowTests` (8): sales/purchases/parties/cash/expenses/reports posting, cash overdraw and variance, opening float and drawer math, journal-backed statement reconciliation, discounted-sale partial-return top-product revenue reconciliation.
- `ConstraintTests` (8): SQLite check/unique/formula/stock constraints.
- `ImmutabilityAndNumberingTests` (4): append-only/delete triggers, posted immutability, transaction-bound numbering and rollback.
- `SchemaTests` (3): expected 66 application tables, migrations/model snapshot, seed/baseline data.
- `DocumentationTests` (1): all 66 tables documented exactly once in `docs/DATABASE.md` and defined in `docs/ERD.md`.

### Business scenarios covered
Cartons-to-bottles conversion, kg/grams conversion, fractional kg sale, weighted-average purchase cost, credit sale with customer balance, partial customer payment, customer advance application, supplier credit purchase/payable, partial supplier payment, sale return with restock/refund or credit, multi-tender cash sale with change, expense reducing expected drawer cash, insufficient stock rollback, duplicate supplier invoice rejection, simulated failed posting rollback and concurrent numbering/postings. Purchase-return, held-bill and barcode regressions are additional coverage in `FeatureWorkflowTests`.

## Not covered by this automated run

- Desktop GUI interaction automation and fresh manual UI/RTL smoke on Windows hardware, including the newer receipt print, CSV export and refund-limit messaging.
- Real printer/receipt output and bundled Urdu/Sindhi font shaping.
- Windows installer/service installation behavior.
- Scheduled backup, restore drill and backup encryption.
- Windows publish/installer scripts were added after this recorded test run. The publish package completed successfully; the installer has not been run on a target profile. The current localization catalogs contain additional labels beyond those covered by the recorded test run.
- Genuine non-loopback network rejection, LAN/TLS/device-trust behavior and two-terminal concurrency/acceptance.
- SQLite multi-process/LAN contention stress with retry/backoff.

These remain open verification/release items in `docs/KNOWN_ISSUES.md` and require approval/implementation per `docs/UPDATED_ROADMAP.md`.



