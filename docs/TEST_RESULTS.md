# KiryanaPOS Test Results

**Run date:** 2027-01-01  
**Configuration:** Release (`net10.0`) on Windows  
**Environment:** Working tree at `D:\Projects\KiryanaPOS`

## Commands and observed results

```powershell
dotnet restore KiryanaPOS.sln
dotnet build KiryanaPOS.sln -c Release
dotnet test KiryanaPOS.sln -c Release
```

Observed final Release result after all changes:

| Test assembly | Failed | Passed | Skipped | Total |
|---|---:|---:|---:|---:|
| KiryanaPOS.UnitTests.dll | 0 | 43 | 0 | 43 |
| KiryanaPOS.IntegrationTests.dll | 0 | 89 | 0 | 89 |
| **Total** | **0** | **132** | **0** | **132** |

The Release solution build completed with 0 warnings and 0 errors. Integration tests use temporary file-backed SQLite databases and apply production EF migrations through the integration host. Tests are intentionally serialized because each test owns a real migrated database.

## Coverage summary

### Unit tests (43)
- `ApiClientTests` (4): stable idempotency-key reuse across transport retries, new key per explicit command, bounded timeout retries mapped to `ApiTimeout`, unreachable retries mapped to `ApiUnreachable`, and GET requests without an idempotency key.
- `LocalizationAndCalculatorTests` (4): sale invoice-discount/tax allocation, purchase invoice-discount/tax capitalization, calculator overflow rejected as validation error, localization key/placeholder parity and referenced-key/placeholder checks across `en`/`ur`/`sd` (776 keys each).
- `DesktopPresentationTests` (3): localized product display/search preference, per-language/store override fallback with inactive override suppression, and POS unit-price override parsing, reset and invalid-input flags.
- `MoneyAndQuantityMathTests`: integer money/line/tax rounding, proration, range validation, exact rational quantity conversion, spend-to-quantity conversion.
- `WeightedAverageCostTests`: first receipt, blended receipt, issue at current average, zero-stock reset, zero-cost receipt, depletion/invalid cases.

### Integration tests (89)
- `BusinessScenarioTests` (20): supplied business scenarios plus accounting/regression cases, opening float/expected cash, expired price rejection, party payment reference/trimming, return allocation rounding, rollback and concurrency checks.
- `FeatureWorkflowTests` (6): purchase-return weighted-average accounting/variance and duplicate-line stock rollback, negotiated purchase-return credit validation/variance/refund cap/reversal, held-bill lifecycle/captured-price stability/replay/void, inactive barcode rejection, credit-sale refund cap/customer-credit accounting.
- `WorkflowTests` (8): sales/purchases/parties/cash/expenses/reports posting, cash overdraw/variance, opening float and drawer math, journal-backed statements, discounted-sale partial-return top-product revenue.
- `ReversalTransferAndBackupTests` (8): supplier refund plus purchase-return reversal, expense reversal, standalone party payment reversal with document-linked rejection, inter-branch transfer draft/dispatch/receive through `1210` with branch validation, verified backup/restore with pre-restore copy and audit, SQLite busy-lock retry, multi-product discount/full-return top-product reconciliation, sequential partial returns on a partially paid credit sale.
- `BatchTrackingTests` (1): batch/expiry opening stock, purchase receipts, FEFO sale allocation across batches, cross-batch sale returns, batch purchase return/reversal, adjustment, physical count, expiry report and batch-preserving inter-branch transfer.
- `BackupEncryptionAndPrintTests` (3): scheduled/encrypted backup policy, AES-256-GCM file envelope, retention pruning of database and media sidecar, key-required restore/pre-restore safety backup, encrypted product-image media archive restore replacing the local media tree; receipt templates/default switching/duplicate validation, durable render of sale/payment print jobs, status transitions, failure/retry and template deletion behavior.
- `ReportTests` (1): stock valuation/reorder quantities and slow-moving report excluding recently sold products with remaining stock valuation.
- `SystemManagementTests` (3): device registration upsert/fingerprint conflict/type validation/revocation/audit; in-app notification creation/channel rejection/recipient listing/unread filtering/mark-read/audit; localized-resource validation, upsert, active-only filtering, deactivation and audit.
- `SecurityWorkflowTests` (8): HTTP Owner setup/login/session/logout, failed-login lockout/account deactivation, permission enforcement and Owner-granted cashier permissions, cashier discount ceiling, idempotency replay/body mismatch/concurrent retry/restart persistence, idempotency expiry/in-progress/failed collision, authenticated workflow endpoint exposure, and HTTP price-history/translation/transfer-cancel/localization-override/product-image/category-payment-translation/finance-account-period/statement/EOD/device endpoints plus correlation/device audit attribution and ignored invalid/stale `X-Device-Registration-Id` headers.
- `DeferredWorkflowTests` (8): category/payment-method translation namespaces/audit/bootstrap mapping; minimum-sale/wholesale-reference/store-wide credit-limit/insufficient-stock policy; validated sale/held/expense device links with automated low-stock Owner dedupe and expense Owner alerts; backdated sales/expenses requiring an existing open fiscal period and rejecting future timestamps; finance account protections/hierarchy/cycle guards and fiscal-period overlap/close-order/reopen-conflict rules; customer/supplier statements and end-of-day reconciliation; chronological out-of-order backdated statement balances with historical overlapping cash-session open status/expected cash; and direct-SQL rejection by the 15 additive consistency triggers.
- `ClosureWorkflowTests` (4): draft/in-transit transfer cancellation with weighted-average source restoration, batch preservation and `1210` journal reversal plus wrong-branch/replay rejection; effective-dated price types and product translations; partial transfer receipt with proportional cost/batch/journal updates, over-receipt/cancel guards and final receipt; product-image content validation, local file storage, single-primary switching, SHA-256 retrieval and deletion.
- `ConstraintTests` (8): SQLite check/unique/formula/stock constraints.
- `ImmutabilityAndNumberingTests` (4): append-only/delete triggers, posted immutability, transaction-bound numbering and rollback.
- `SchemaTests` (3): expected 66 application tables, 46 triggers (50 permissions, 24 system accounts), migrations/model snapshot, seed/baseline data.
- `DocumentationTests` (1): all 66 tables documented exactly once in `docs/DATABASE.md` and defined in `docs/ERD.md`.
- `DemoDataSeederTests` (2): rejects a setup-pending Owner before creating demo data; seeds 3 cashiers (active/inactive and `sales.discount.item` override), 15 translated demo products, 4 customers, 3 suppliers, 3 purchases, 5 sales across cash/card/wallet/credit, 2 expenses and 1 held bill through production services; verifies balanced journals, expected cash, party balances, low-stock ghee alert, marker-based idempotent rerun, marker-loss resume without duplication and automatic current-year open fiscal period creation when the prior period is behind the business date.
- `DesktopTemplateTests` (1): static regression check that `App.axaml` registers `vm:UsersViewModel` -> `views:UsersView`, `UsersView` binds active/inactive Cashier and Owner state properties plus `Users.OwnerProtected`, and all `en`/`ur`/`sd` catalogs contain the new key.

### Business scenarios covered
Cartons-to-bottles conversion, kg/grams conversion, fractional kg sale, weighted-average purchase cost, credit sale with customer balance, partial customer payment, customer advance application, supplier credit purchase/payable, partial supplier payment, sale return with restock/refund or credit, multi-tender cash sale with change, expense reducing expected drawer cash, insufficient stock rollback, duplicate supplier invoice rejection, simulated failed posting rollback, concurrent numbering/postings, held-bill captured pricing, credit-sale refund caps, negotiated purchase-return credits, reversals, inter-branch transfers, batch/expiry FEFO flows, encrypted scheduled backup/restore with product-image media archive, durable print job rendering/status transitions, stock/slow-moving reports, device/notification management, idempotency and desktop retry-key behavior, transfer cancellation and partial receipt, price history, product/category/payment-method translations/images, localization overrides, minimum-sale/credit/stock/backdating policies, automated Owner notifications, finance administration, chronological statements, historical end-of-day, validated device attribution, consistency triggers and the explicit idempotent demo fixture/fiscal-year rollover plus Users-page template state regression.

## Not covered by this automated run

- Desktop GUI interaction automation and fresh manual UI/RTL smoke on target Windows hardware, including interactive Owner login and navigation to the Users & permissions page, batch, refund, reversal, transfer cancellation/partial receipt, product/category/payment-method translation and image/price editors, POS override, localization overrides, finance account/fiscal-period controls, statement/end-of-day printable HTML, device, notification, template and print-job controls. `DesktopTemplateTests` is a static regression check, not full GUI automation. Use `docs/DEMO_CHECKLIST.md`.
- Physical printer/spooler output and manual verification of bundled Noto Urdu/Sindhi font shaping on target machines.
- Windows installer/service startup and launcher behavior on a clean target machine.
- Target-hardware restore drills for scheduled/encrypted backups and the product-image media archive on a separate machine (automated database/media round-trip, retention and media-replacement tests pass; see `BackupEncryptionAndPrintTests`).
- Genuine two-machine non-loopback network rejection, LAN/TLS/device-trust behavior and multi-terminal contention/acceptance (startup URL guard and loopback middleware path are implemented; automated tests use local TestServer).
- Cloud sync/conflict resolution and PostgreSQL migration.

These remain open verification/release items in `docs/KNOWN_ISSUES.md` and require approval/implementation/hardware per `docs/UPDATED_ROADMAP.md`.
