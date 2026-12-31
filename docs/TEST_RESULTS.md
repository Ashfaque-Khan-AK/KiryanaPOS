# KiryanaPOS Test Results

**Run date:** 2026-12-31  
**Configuration:** Release (`net10.0`) on Windows  
**Environment:** Working tree at `D:\Projects\KiryanaPOS`

## Commands and observed results

```powershell
dotnet restore KiryanaPOS.sln
dotnet build KiryanaPOS.sln -c Release
dotnet test KiryanaPOS.sln -c Release
```

Observed final Release result after all follow-up changes:

| Test assembly | Failed | Passed | Skipped | Total |
|---|---:|---:|---:|---:|
| KiryanaPOS.UnitTests.dll | 0 | 36 | 0 | 36 |
| KiryanaPOS.IntegrationTests.dll | 0 | 64 | 0 | 64 |
| **Total** | **0** | **100** | **0** | **100** |

The Release solution build completed with 0 warnings and 0 errors. Integration tests use temporary file-backed SQLite databases and apply production EF migrations through the integration host. Tests are intentionally serialized because each test owns a real migrated database.

## Coverage summary

### Unit tests (36)
- `LocalizationAndCalculatorTests` (4): sale invoice-discount/tax allocation, purchase invoice-discount/tax capitalization, calculator overflow rejected as validation error, localization key/placeholder parity and referenced-key/placeholder checks across `en`/`ur`/`sd` (593 keys each).
- `MoneyAndQuantityMathTests`: integer money/line/tax rounding, proration, range validation, exact rational quantity conversion.
- `WeightedAverageCostTests`: first receipt, blended receipt, issue at current average, zero-stock reset, zero-cost receipt, depletion/invalid cases.

### Integration tests (64)
- `BusinessScenarioTests` (20): supplied business scenarios plus accounting/regression cases, opening float/expected cash, expired price rejection, party payment reference/trimming, return allocation rounding, rollback and concurrency checks.
- `FeatureWorkflowTests` (5): purchase-return weighted-average accounting/variance and duplicate-line stock rollback, held-bill lifecycle/captured-price stability/replay/void, inactive barcode rejection, credit-sale refund cap/customer-credit accounting.
- `WorkflowTests` (8): sales/purchases/parties/cash/expenses/reports posting, cash overdraw/variance, opening float and drawer math, journal-backed statements, discounted-sale partial-return top-product revenue.
- `ReversalTransferAndBackupTests` (8): supplier refund plus purchase-return reversal, expense reversal, standalone party payment reversal with document-linked rejection, inter-branch transfer draft/dispatch/receive through `1210` with branch validation, verified backup/restore with pre-restore copy and audit, SQLite busy-lock retry, multi-product discount/full-return top-product reconciliation, sequential partial returns on a partially paid credit sale.
- `SecurityWorkflowTests` (7): HTTP Owner setup/login/session/logout, failed-login lockout/account deactivation, permission enforcement and Owner-granted cashier permissions, cashier discount ceiling, idempotency replay/body mismatch/concurrent retry/restart persistence, idempotency expiry/in-progress/failed collision, authenticated workflow endpoint exposure.
- `ConstraintTests` (8): SQLite check/unique/formula/stock constraints.
- `ImmutabilityAndNumberingTests` (4): append-only/delete triggers, posted immutability, transaction-bound numbering and rollback.
- `SchemaTests` (3): expected 66 application tables (49 permissions, 24 system accounts), migrations/model snapshot, seed/baseline data.
- `DocumentationTests` (1): all 66 tables documented exactly once in `docs/DATABASE.md` and defined in `docs/ERD.md`.

### Business scenarios covered
Cartons-to-bottles conversion, kg/grams conversion, fractional kg sale, weighted-average purchase cost, credit sale with customer balance, partial customer payment, customer advance application, supplier credit purchase/payable, partial supplier payment, sale return with restock/refund or credit, multi-tender cash sale with change, expense reducing expected drawer cash, insufficient stock rollback, duplicate supplier invoice rejection, simulated failed posting rollback, concurrent numbering/postings, held-bill captured pricing, credit-sale refund caps, reversals, inter-branch transfers, backup/restore and idempotency.

## Not covered by this automated run

- Desktop GUI interaction automation and fresh manual UI/RTL smoke on Windows hardware, including the new purchase-return refund/reversal, payment reversal, expense reversal and transfer controls.
- Real printer/receipt output and bundled Urdu/Sindhi font shaping.
- Windows installer/service installation behavior.
- Scheduled backups, retention, encryption-at-rest and target-hardware restore drills (automated verified backup/restore round-trip passes).
- Genuine non-loopback network rejection, LAN/TLS/device-trust behavior and two-terminal contention/acceptance.
- Full batch/expiry allocation, deferred by policy.

These remain open verification/release items in `docs/KNOWN_ISSUES.md` and require approval/implementation per `docs/UPDATED_ROADMAP.md`.
