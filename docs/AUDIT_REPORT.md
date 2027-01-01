# KiryanaPOS Audit Report

**Audit date:** 2027-01-01  
**Scope:** Current working tree (foundation commits, earlier security/catalog/inventory/purchasing/reversal/transfer/backup work, the first closure pass covering batch/expiry/FEFO, negotiated credits, scheduled/encrypted backup, durable printing, reports, devices, notifications, desktop retry hardening and loopback guards, the final closure pass covering transfer cancellation/partial receipt, POS override, price history, product translations/images, localization overrides, bundled fonts and automated backup/restore of the product-image media archive, and the deferred single-PC batch covering category/payment-method translations, automated notifications, backdating/open-period enforcement, device attribution/links, chronological statements, date-aware end-of-day, finance administration and additive consistency triggers, plus the follow-up pass covering the Users & permissions page fix and explicit `--seed-demo` fixture).

**Auditor verification baseline:** `dotnet restore KiryanaPOS.sln`, `dotnet build KiryanaPOS.sln -c Release` (0 warnings, 0 errors), and `dotnet test KiryanaPOS.sln -c Release` (43 unit + 89 integration = **132 passed, 0 failed, 0 skipped**).

**Deployment status:** Local single-PC loopback only. Startup rejects non-loopback configured URLs and runtime non-loopback requests return `403 loopback_only`; no LAN exposure is approved by this audit.

Every finding below records severity, affected file/module, observed behavior, expected behavior, recommended correction, and corrected/tested status. Open findings are also tracked in `docs/KNOWN_ISSUES.md`; sequencing is in `docs/UPDATED_ROADMAP.md`.

## 1. Verified delivered scope

- 66-table SQLite schema with additive migrations (permission overrides, reversal/reporting/transfers, cashier discount limit, consistency triggers), 46 integrity/consistency triggers, integer paisa/milli-unit/cost arithmetic, UTC ticks, UUIDv7 IDs and optimistic concurrency.
- First-run Owner setup (loopback-only), PBKDF2 password login, hashed opaque sessions with expiry/lockout/revocation, Owner/Cashier roles, 50-permission catalog including `finance.manage`, per-user permission overrides, API permission enforcement, per-cashier discount ceilings and Owner user management.
- Store settings, categories/brands, product units/effective-dated price-type history (`Retail`/`Wholesale`/`MinimumSale`/`PurchaseReference`), product Urdu/Sindhi translations, category/payment-method name translations through `LocalizedResources` (`CategoryName`/`PaymentMethodName` with bootstrap mapping and Settings editor), validated local product images (JPEG/PNG/WebP, 2 MB, SHA-256, single primary), barcodes, barcode lookup (active products/units only), POS unit selection/unit-price override, minimum-sale enforcement (`sales.price.override`; `Wholesale` reference-only for demo), captured-price held bills and optional validated device links.
- Sales with split tenders/credit/advance/discounts/tax, partial/full sale returns with capped external refunds, full sale reversal; purchases with supplier credit/advance/discounts/tax; purchase returns with current-average inventory relief, `4300` variance posting, supplier refunds and purchase-return reversal.
- Batch/expiry/FEFO tracking across opening stock, purchases, sales, returns/reversals, adjustments, counts, inter-branch transfers and batch/expiry reports; negotiated purchase-return credits with refund caps and reversal.
- Manual stock adjustments, physical stock counts, inter-branch transfers through `1210 Inventory In Transit` with batch propagation, partial receipt and draft/in-transit cancellation restoring source weighted-average stock/batch/journal, standalone customer/supplier payment reversal, expense reversal with optional backdating and Owner alerts, cash sessions with drawer availability guards, opening float journaling, optional backdated sales/expenses requiring an existing open fiscal period (future dates rejected, sale prices resolved at requested timestamp), verified manual/scheduled/encrypted online backup with retention and matching product-image media archive, durable receipt templates/rendered print jobs, local device registration/attribution, durable in-app notification logs with automated deduplicated Owner low-stock/expense alerts, finance account hierarchy and fiscal-period create/close/reopen administration, store-defined localization overrides with sign-in precedence, HTTP idempotency middleware with desktop stable-key retry, SQLite busy-lock retry, reports/dashboard, stock valuation/reorder, slow-moving, expiry, persisted invoice-discount reporting, chronological customer/supplier statements and date-aware detailed end-of-day reporting with printable self-contained HTML (`lang`/`dir`).
- Avalonia desktop pages (including batch, transfer cancellation/partial receipt, refund/reversal, negotiated-credit, backup policy/restore, receipt template/print-job, device, notification, price-history, product/category/payment-method translation, finance account/fiscal-period, statement/EOD HTML, image preview, localization-override, POS-override and report/CSV controls), English/Urdu/Sindhi localization (776 keys each), RTL switching, bundled OFL Noto Urdu/Sindhi fonts and localized error mapping; startup URL guard and runtime non-loopback rejection. The Owner-only Users & permissions page now resolves through its registered DataTemplate and protects the Owner from cashier activation/deactivation actions.
- Explicit idempotent demo fixture (`DemoDataSeeder`, `--seed-demo`) creating audited cashier identity rows/marker via the shared scoped context and posting translated products, parties, purchases, sales, held bill, expenses, cash movements, low-stock adjustment and Owner alert through production services; marker-based reruns/resumes and current-business-date open fiscal period support; never enabled on normal startup.

## 2. Resolved findings

### R-01 [Critical] Purchase-return feature broke the Release build
- **Severity:** Critical (build blocker).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/PurchasingService.cs` (`PurchaseReturnItem` creation).
- **Observed behavior:** Code assigned `CreatedAtUtc` and `CreatedByUserId` to `PurchaseReturnItem`, but that entity has no audit fields; Release build failed to compile.
- **Expected behavior:** Purchase-return posting compiles against the existing entity model without schema churn.
- **Recommended correction:** Remove the non-existent audit-field assignments; keep audit evidence on the purchase-return header/movement/audit log.
- **Corrected/tested status:** Corrected; Release build succeeds 0 warnings/0 errors; purchase-return tests pass.

### R-02 [High] Loopback-only guard was attached to cashier creation instead of initial Owner setup
- **Severity:** High (initial account takeover risk if API became reachable beyond loopback).
- **Affected file/module:** `src/KiryanaPOS.Api/SecurityApi.cs`.
- **Observed behavior:** The loopback check existed on cashier creation while `/api/auth/setup-owner` lacked it.
- **Expected behavior:** Initial Owner setup is local-only; cashier management is governed by `users.manage`.
- **Recommended correction:** Move the loopback check to `/api/auth/setup-owner`, keep permission checks on user-management routes and validate null credentials.
- **Corrected/tested status:** Corrected. `SecurityWorkflowTests` verifies setup/login/logout/permissions; a genuine non-loopback network test remains open (O-07/O-02).

### R-03 [High] Duplicate-product purchase-return lines could pass stock checks then overdraw stock
- **Severity:** High (inventory integrity/transaction failure).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/PurchasingService.cs` (`CreatePurchaseReturnAsync`).
- **Observed behavior:** Each requested return line was checked against the original stock balance before any lines were applied, so two lines of the same product could each pass while their sum exceeded available stock; posting would then drive the balance negative or fail with a database error.
- **Expected behavior:** Cumulative requested base quantity per product is validated before posting and rejected cleanly with `insufficient_stock`, with complete rollback.
- **Recommended correction:** Track reserved/returned base quantity per product across all request lines during planning; validate cumulative availability; keep posting inside `BEGIN IMMEDIATE`.
- **Corrected/tested status:** Corrected with per-product reserved quantity tracking; `FeatureWorkflowTests.Purchase_return_checks_cumulative_stock_for_duplicate_product_lines_and_rolls_back` passes (no return rows/movements, stock/status unchanged).

### R-04 [High] Partial sale-return cumulative tax/cost/discount allocations did not assign final rounding remainder
- **Severity:** High (posted return/accounting line mismatch).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/SalesService.cs` (`CreateSaleReturnAsync` planning).
- **Observed behavior:** Prorating each partial return independently could lose or over-allocate remainder paisa/tax/cost on final cumulative returns.
- **Expected behavior:** Final partial return consumes remaining line discount/tax/invoice-discount share/cost so cumulative allocations exactly equal original line values.
- **Recommended correction:** Track prior return allocations and assign the exact remaining amount when cumulative returned quantity reaches original quantity; keep deterministic allocation for intermediate partials.
- **Corrected/tested status:** Corrected earlier in this audit cycle; `BusinessScenarioTests.Partial_returns_assign_rounding_remainders_to_the_final_return` and sale-return workflow tests pass.

### R-05 [High] Opening cash float was not consistently represented in ledger and expected drawer cash
- **Severity:** High (cash/GL mismatch and close variance).
- **Affected file/module:** `CashService`, `PostingSupport`, cash-session workflows/docs.
- **Observed behavior:** Opening float handling in earlier code did not align the drawer `OpeningFloat` transaction, expected-cash computation and double-entry journaling.
- **Expected behavior:** Expected cash is the sum of posted drawer `CashTransactions` including `OpeningFloat` starting from zero; positive opening float posts Dr `1000` Cash / Cr `3000` Opening Balance Equity; cash-out paths enforce `insufficient_cash`; negative expected close returns `cash_drawer_overdrawn`.
- **Recommended correction:** Include opening float in drawer transactions and balanced journal, update expected-cash formula and docs, add workflow tests.
- **Corrected/tested status:** Corrected; `WorkflowTests.Cash_session_close_posts_variance_expense_and_reopen_tracks_float` and overdraw tests pass.

### R-06 [High] Expired/effective-dated price rows could be used for new sales/catalog reads
- **Severity:** High (wrong customer pricing).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/CatalogService.cs`, `SalesService` price resolution.
- **Observed behavior:** Price resolution could return rows outside their effective window (or expired rows) instead of only active currently effective price.
- **Expected behavior:** Only active price rows whose effective interval includes the sale/business time are used; fallback follows documented policy.
- **Recommended correction:** Filter by effective-from/effective-to and active flag in product/unit/sale resolution; add regression scenario.
- **Corrected/tested status:** Corrected; `BusinessScenarioTests.Expired_price_rows_are_not_used_for_new_sales_or_catalog_reads` passes.

### R-07 [High] Sale/purchase calculator overflow could surface as HTTP 500
- **Severity:** High (posting availability/validation).
- **Affected file/module:** `SaleCalculator`, `PurchaseCalculator`, API error mapping.
- **Observed behavior:** Extreme quantities/prices/discounts could overflow unchecked arithmetic and become server errors or corrupt calculations.
- **Expected behavior:** Overflow is detected and returned as a stable validation ProblemDetails (`invalid_request`/validation code), with no postings.
- **Recommended correction:** Use checked `Int128` intermediate math and convert overflow to `AppException.Validation`; add unit parity/overflow tests.
- **Corrected/tested status:** Corrected; `LocalizationAndCalculatorTests.Sale_and_purchase_calculators_reject_overflow_as_validation_error` passes.

### R-08 [Medium] Payment reference requirement/normalization was not enforced consistently
- **Severity:** Medium (reconciliation/audit quality).
- **Affected file/module:** `PartyService`, payment validation paths.
- **Observed behavior:** Methods requiring a reference (card/bank/wallet) could accept blank/whitespace references or store untrimmed values.
- **Expected behavior:** `PaymentMethod.RequiresReference` requires non-blank reference; stored references are trimmed consistently across tenders, supplier payments and customer receipts.
- **Recommended correction:** Centralize/apply reference validation and trimming before posting; add scenario coverage.
- **Corrected/tested status:** Corrected; `BusinessScenarioTests.Party_payments_enforce_reference_requirement_and_store_trimmed_reference` and workflow tests pass.

### R-09 [Medium] Barcode lookup could resolve inactive products or units
- **Severity:** Medium (selling discontinued/inactive items, catalog integrity).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/CatalogService.cs` (`FindProductByBarcodeAsync`).
- **Observed behavior:** Barcode lookup returned matches even when the product or unit was inactive.
- **Expected behavior:** Barcode lookup requires active barcode, active product and active unit.
- **Recommended correction:** Add active filters to barcode/product/unit query; test deactivating a product and rejecting lookup.
- **Corrected/tested status:** Corrected; `FeatureWorkflowTests.Barcode_lookup_rejects_an_inactive_product` passes.

### R-10 [Medium] Desktop POS/Settings views contained hardcoded English labels/placeholders
- **Severity:** Medium (localization regression).
- **Affected file/module:** `src/KiryanaPOS.Desktop/Views/PosView.axaml`, `SettingsView.axaml`, localization catalogs/tests.
- **Observed behavior:** `Scan barcode`, `Add barcode`, `Held bills` and `Code`/`Name` placeholders were literal English instead of localized resources.
- **Expected behavior:** Visible labels/placeholders resolve from `en`/`ur`/`sd` catalogs with key/placeholder parity; no hardcoded English placeholders.
- **Recommended correction:** Replace strings with `LocalizedText` keys/labels, add `Pos.HeldBills` to all catalogs, reuse existing keys where appropriate, and add a XAML placeholder scan test.
- **Corrected/tested status:** Corrected; catalogs have 776 identical keys each; `Localization_catalogs_have_identical_keys_and_placeholders` passes; desktop Release build succeeds. Manual UI/RTL smoke of these labels/controls remains a release check.

### R-11 [Medium] Desktop POS/purchase/product preview and input regressions
- **Severity:** Medium (UI calculation/validation inconsistency).
- **Affected file/module:** `PosViewModel`, `PurchasesViewModel`, `ProductsViewModel`, `Formatters`, related views.
- **Observed behavior:** Earlier audit found stale hidden tender state affecting POS previews, purchase cost/tax preview not refreshing, opening-stock cost required contrary to API, and formatter quantity×price overflow risk.
- **Expected behavior:** UI previews reflect active inputs and server rules; optional opening cost is allowed as API permits; integer formatting avoids overflow; invoice/line discounts validated before submit.
- **Recommended correction:** Reset tender state when hidden/cleared, recalculate purchase previews from current lines, align opening-stock cost validation with API, use checked/Int128-safe integer formatting and validation.
- **Corrected/tested status:** Corrected in code and verified by Release build plus calculator/formatter coverage; manual desktop GUI smoke of these flows was not repeated in this audit pass (O-07).

### R-12 [Medium] Readiness health check did not account for pending migrations
- **Severity:** Medium (premature ready state after deployment).
- **Affected file/module:** `src/KiryanaPOS.Api/Program.cs` health readiness registration.
- **Observed behavior:** Earlier readiness probe only checked connectivity and could report ready while migrations were pending.
- **Expected behavior:** Readiness returns 503/ProblemDetails when database unreachable or pending migrations exist.
- **Recommended correction:** Add pending-migration check to readiness health check, keep liveness separate.
- **Corrected/tested status:** Corrected in API health check and Release build; direct automated readiness test remains a gap (roll into O-07 release verification).

### R-13 [Medium] Audit/status documentation was stale and missing required deliverables
- **Severity:** Medium (assurance/deployment risk).
- **Affected file/module:** `README.md`, `docs/*.md`, root `AUDIT_REPORT.md`, `IMPLEMENTATION_STATUS.md`, `DATABASE_GAP_ANALYSIS.md`, `SECURITY_GAP_ANALYSIS.md`, `UPDATED_ROADMAP.md`.
- **Observed behavior:** Docs still claimed auth, purchase returns, held bills, counts and reversals absent; README had wrong auth paths/test counts; required `docs/AUDIT_REPORT.md`, `TEST_RESULTS.md`, `KNOWN_ISSUES.md`, `UPDATED_ROADMAP.md` and Phase 0 status docs were missing or stale.
- **Expected behavior:** Documentation matches verified current code/features/tests and records open risks honestly.
- **Recommended correction:** Update README and design/security/API/requirements/business-rules/database/decisions/testing docs; author required audit/status/test/roadmap reports and redirect root snapshots.
- **Corrected/tested status:** Corrected and refreshed again for the deferred batch, approved demo defaults, demo fixture and Users-page fix; `DocumentationTests` verifies 66-table coverage and all 132 Release tests pass. Root files point to `docs/` versions.

### R-14 [Medium] Automated coverage for 16 business scenarios and new workflows was incomplete
- **Severity:** Medium (regression risk).
- **Affected file/module:** `tests/KiryanaPOS.IntegrationTests/*`, `tests/KiryanaPOS.UnitTests/*`.
- **Observed behavior:** Earlier baseline lacked explicit scenario/accounting coverage for some newly added flows (purchase returns variance/rollback, held lifecycle, inactive barcode, localization).
- **Expected behavior:** Automated coverage asserts accounting invariants, rollback, permissions, cumulative limits, localization parity and the 16 supplied business scenarios.
- **Recommended correction:** Add scenario/accounting/service workflow tests and calculator/localization parity tests; keep documentation sync test.
- **Corrected/tested status:** Added/extended tests; final Release run passes 43 unit + 89 integration = 132 tests (see `docs/TEST_RESULTS.md`).

### R-15 [Low] New authentication/admin localization keys were missing/parity risk
- **Severity:** Low (UI localization).
- **Affected file/module:** `src/KiryanaPOS.Desktop/Localization/{en,ur,sd}.json`, `LocalizationAndCalculatorTests`.
- **Observed behavior:** New security/settings/catalog/held screens introduced keys that needed parity across all three catalogs and placeholder checks.
- **Expected behavior:** All catalogs contain identical keys and placeholders; referenced keys exist.
- **Recommended correction:** Add missing keys to all catalogs and keep dynamic parity/reference tests.
- **Corrected/tested status:** Corrected; 776 keys in each catalog; parity/reference test passes.

### R-16 [Low] Null-safe login/change-password input handling
- **Severity:** Low (error handling).
- **Affected file/module:** `src/KiryanaPOS.Api/SecurityApi.cs`.
- **Observed behavior:** Missing username/password fields could hit null paths instead of clean validation/authentication failure.
- **Expected behavior:** Null credentials produce stable ProblemDetails, no server error/secret leakage.
- **Recommended correction:** Validate nullable credential fields before hashing/session creation.
- **Corrected/tested status:** Corrected; Release build and `SecurityWorkflowTests` pass.

### R-17 [High] Backup restore failed on stored relative paths
- **Severity:** High (backup recovery unavailable).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/BackupService.cs` (`ResolveContainedBackupPath`).
- **Observed behavior:** Restoring a backup whose stored file path was relative failed with "The backup file no longer exists." because the path was resolved against the backup directory rather than the database directory and containment was not enforced consistently.
- **Expected behavior:** Stored backup paths resolve against the database directory, remain contained under the configured `Backup:Directory`, and restore succeeds only for verified completed snapshots after creating a pre-restore safety copy.
- **Recommended correction:** Resolve relative paths against the database directory, enforce containment under the configured backup directory, and verify restore through integration tests.
- **Corrected/tested status:** Corrected; `ReversalTransferAndBackupTests.Verified_backup_can_be_restored_with_pre_restore_copy_and_audit` passes and verifies restore, pre-restore copy and audit entry.

### R-18 [High] Multi-branch operator context ignored the operator's home branch
- **Severity:** High (wrong-branch posting/transfer failure).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/PostingSupport.cs` (`ResolveContextAsync`), inventory transfer workflow.
- **Observed behavior:** Posting context always fell back to head office instead of the operator's active/home branch, causing destination-branch transfer receive and branch-specific operations to resolve the wrong branch.
- **Expected behavior:** Use the operator's active home branch when available, falling back to head office; transfers enforce source/destination branch roles for dispatch and receive.
- **Recommended correction:** Resolve branch from the operator's active home branch with head-office fallback and verify multi-branch transfer dispatch/receive.
- **Corrected/tested status:** Corrected; `ReversalTransferAndBackupTests.Inter_branch_transfer_moves_stock_through_in_transit_and_enforces_branch_roles` passes.

### R-19 [High] Credit-sale external refund could exceed paid/advance capacity (former O-01)
- **Severity:** High (financial policy/ledger correctness).
- **Affected file/module:** `SalesService.CreateSaleReturnAsync`, `SalesViewModel` return flow, `docs/BUSINESS_RULES.md` ADR-035.
- **Observed behavior:** Choosing `RefundMethodId` on an identified customer credit sale refunded the full return value externally, potentially leaving the receivable outstanding while cash left the drawer.
- **Expected behavior:** External refunds are capped at `min(sale.GrandTotal, sale.PaidTotal + sale.AdvanceApplied) - priorPostedRefunds`; the remainder becomes customer credit, and walk-in returns exceeding paid capacity are rejected with `refund_exceeds_paid_amount`.
- **Recommended correction:** Enforce the cap inside the sale-return transaction, post excess to customer credit, update UI/docs and add partial-payment/sequential-return tests.
- **Corrected/tested status:** Resolved; `FeatureWorkflowTests.Credit_sale_return_caps_external_refund_and_posts_remainder_to_customer_credit` and `ReversalTransferAndBackupTests.Sequential_partial_returns_on_a_partially_paid_credit_sale_cap_refunds_and_credit_the_remainder` pass.

### R-20 [High] Posting retries lacked idempotency-key enforcement (former O-03)
- **Severity:** High (duplicate financial documents on retry/timeout).
- **Affected file/module:** `src/KiryanaPOS.Api/IdempotencyMiddleware.cs`, endpoints, `IdempotencyKeys`, posting services.
- **Observed behavior:** `IdempotencyKeys` schema existed without middleware, so retried mutating requests could duplicate sales/purchases/returns/payments.
- **Expected behavior:** Authenticated mutating `/api` requests with `Idempotency-Key` replay a completed status/body for the same method/path/query/body hash (24-hour retention); changed hash, in-progress, failed key return 409; invalid keys return 400.
- **Recommended correction:** Implement middleware with SHA-256 hashing, response persistence, expiry/in-progress handling and HTTP integration tests.
- **Corrected/tested status:** Resolved; `IdempotencyMiddleware` added and `SecurityWorkflowTests` covers replay, hash mismatch, invalid key, concurrent request, expiry, in-progress/failed collision and restart persistence. Desktop `ApiClient` retry now reuses a stable per-command key with timeout/unreachable mapping; `ApiClientTests` (4 tests) passes.

### R-21 [Medium] Top-product revenue ignored invoice-discount allocation on lines/returns (former O-04)
- **Severity:** Medium (reporting accuracy).
- **Affected file/module:** `ReportService.GetTopProductsAsync`, sale/return item schema and migration `20261230085134_AddReversalReportingAndTransfers`.
- **Observed behavior:** Top-product revenue used line net amounts without allocated invoice discount, and return items did not persist/report an invoice-discount share, causing misstatement on discounted sales.
- **Expected behavior:** Product revenue reconciles to net revenue after invoice-discount allocation, including full and partial returns.
- **Recommended correction:** Persist `InvoiceDiscountSharePaisa`/`NetRevenuePaisa` on `SaleItem` and `SaleReturnItem`, backfill legacy rows, allocate return discount shares and test reconciliation.
- **Corrected/tested status:** Resolved; additive migration added and `ReversalTransferAndBackupTests.Multi_product_invoice_discount_and_full_return_reconcile_in_top_product_report` plus workflow tests pass.

### R-22 [Medium] SQLite busy/locked handling lacked bounded retry (former O-05, partially resolved)
- **Severity:** Medium (reliability under concurrency).
- **Affected file/module:** `SqliteTransactionManager.BeginImmediateAsync`, connection configuration, tests.
- **Observed behavior:** Write transactions used only the connection timeout without explicit bounded busy/locked retry or coverage.
- **Expected behavior:** Transient SQLite busy/locked errors (5/6) retry boundedly with exponential backoff and are verified against an external write lock.
- **Recommended correction:** Add bounded retry in `SqliteTransactionManager`, verify with an external lock test, and retain LAN stress validation as an open item before multi-terminal deployment.
- **Corrected/tested status:** Partially resolved; bounded retry (up to 5 attempts) implemented and `ReversalTransferAndBackupTests.Sqlite_transaction_manager_retries_a_transient_busy_database` passes. LAN load/stress testing and metrics remain open (O-02/O-07).

### R-23 [Medium] Transfer, refund/reversal, backup and related desktop workflows were incomplete (former O-08, partially resolved)
- **Severity:** Medium (workflow scope gap).
- **Affected file/module:** `InventoryService`, `PartyService`, `PurchasingService`, `ExpenseService`/cash services, `BackupService`, API endpoints, desktop `ApiClient`/ViewModels/Views.
- **Observed behavior:** Transfers, supplier refunds, purchase-return reversal, standalone payment reversal, expense reversal, verified backup/restore and their desktop controls were absent or unwired despite schema support.
- **Expected behavior:** Each workflow posts atomically with mirrored journals/ledgers/stock/cash, dedicated permissions, desktop controls and integration tests; remaining deferred scope is clearly documented rather than implied.
- **Recommended correction:** Implement transactional services/endpoints, add API methods/UI controls and localization keys, and add integration tests for each workflow.
- **Corrected/tested status:** Resolved for implemented workflows; `ReversalTransferAndBackupTests`, `SecurityWorkflowTests`, `DeferredWorkflowTests`, desktop Release build and localization parity pass. Closure passes delivered batch/expiry/FEFO, negotiated credits, durable printing, scheduled/encrypted backup, reports, devices, notifications, in-transit cancellation/partial receipt, product images/translations, price-type history, localization overrides, bundled fonts, category/payment-method translations, automated notifications, backdating policy, chronological statements, date-aware end-of-day, finance administration and consistency triggers; physical print transport, cloud sync, genuine LAN security and target-hardware acceptance remain open/deferred (132 tests total).

### R-24 [Low] Held-bill checkout recalculated current prices instead of captured prices (former O-10)
- **Severity:** Low (business policy/UI consistency).
- **Affected file/module:** `SalesService.CreateSaleAsync` held-bill resume path, `PosViewModel` held flow, docs ADR-037.
- **Observed behavior:** Resumed checkout resolved current catalog prices/tax, so price changes between hold and resume could alter totals.
- **Expected behavior:** Checkout honors captured held-item unit price/discounts/invoice discount consistently with UI status messaging.
- **Recommended correction:** Carry captured held-item prices/discounts into checkout, document the policy and add a price-change test.
- **Corrected/tested status:** Resolved; `FeatureWorkflowTests.Held_bill_lifecycle_has_no_posting_effect_and_resumes_to_a_completed_sale` changes price after resume and verifies captured price is used.

### R-25 [High] Users & Permissions page rendered blank and exposed Owner deactivation
- **Severity:** High (Owner could not manage cashiers/permissions from the desktop; Owner could be offered a deactivate action).
- **Affected file/module:** `src/KiryanaPOS.Desktop/App.axaml`, `ViewModels/UsersViewModel.cs`, `Views/UsersView.axaml`, `Localization/{en,ur,sd}.json`.
- **Observed behavior:** `App.axaml` lacked a `DataTemplate` mapping `vm:UsersViewModel` to `views:UsersView`, so navigating to Users & permissions produced a blank content area. `UsersViewModel` selected only the first Cashier (therefore no selection when zero cashiers existed), and `UsersView` bound the Deactivate button to `SelectedUser.IsActive`, exposing that action for the active Owner.
- **Expected behavior:** `UsersViewModel` resolves to `UsersView`; selection defaults to the first Cashier or falls back to the Owner; Owner is protected/read-only with localized guidance; Activate appears only for an inactive Cashier and Deactivate only for an active Cashier.
- **Recommended correction:** Register the missing `DataTemplate`; add active/inactive Cashier and Owner selection properties; bind button visibility to those states; add `Users.OwnerProtected` in all three catalogs; add automated template/state/localization regression coverage and verify live demo seeding/login.
- **Corrected/tested status:** Corrected; `DesktopTemplateTests.Users_permissions_page_is_registered_and_handles_owner_only_state` passes; Release build has 0 warnings/errors; demo seeder tests verify 3 cashiers/15 products/3 purchases/5 sales/2 expenses/1 held bill, accounting/stock invariants, idempotent rerun and interrupted-run resume (132 Release tests pass). Live API health/ready, refreshed Release demo fixture and cashier login/inactive rejection were verified locally; full interactive Owner GUI/RTL smoke remains a target-hardware manual acceptance item (O-07).

## 3. Open findings (current)

### O-02 [High] LAN security/deployment controls remain unimplemented
- **Severity:** High if API is exposed beyond loopback.
- **Affected file/module:** API binding/TLS/device enrollment/rate limiting, deployment configuration, tests.
- **Observed behavior:** API binds `http://127.0.0.1:5187`; startup rejects configured non-loopback URLs and runtime middleware rejects non-loopback remote IPs with `403 loopback_only`. TLS trust, device-trust enforcement, network rate limiting and multi-terminal acceptance are not implemented; genuine non-loopback network rejection still lacks a two-machine acceptance test.
- **Expected behavior:** Secure authenticated/TLS LAN operation with device trust, rate limiting, explicit host configuration and acceptance testing before exposure.
- **Recommended correction:** Keep loopback-only; implement LAN transport/device trust/rate limiting/firewall guidance and non-loopback tests in an approved future phase.
- **Corrected/tested status:** Open/deferred; loopback boundary and startup/runtime guards implemented and documented in `KNOWN_ISSUES.md` H-1. LAN exposure is not approved.

### O-06 [Medium] Database triggers do not mirror all application-level economic invariants
- **Severity:** Medium (defense-in-depth/residual risk).
- **Affected file/module:** Migrations/triggers, journal/stock/return services.
- **Observed behavior:** The additive 2027-01-01 migration now enforces posted financial-field immutability on Sales/Purchases/SaleReturns/PurchaseReturns/Payments/Expenses/JournalEntries, reversed-state finality (except intentional purchase-return reopening of the original purchase) and non-negative StockBalances/ProductBatches via 15 triggers (46 total). Cross-row invariants such as journal line/header sum equality, cumulative return limits, stock balance recomputation and batch conservation remain service/test enforced.
- **Expected behavior:** Application rules forbid economic edits; local triggers enforce what SQLite can efficiently express without breaking reversal flows.
- **Recommended correction:** Keep posted writes through services; consider additional additive triggers only for cross-row invariants SQLite can express safely, with regression tests.
- **Corrected/tested status:** Partially resolved; financial-immutability/finality/non-negative triggers directly tested in `DeferredWorkflowTests`/`SchemaTests`, residual risk documented in `DATABASE_GAP_ANALYSIS.md` DB-02 and `KNOWN_ISSUES.md` M-3.

### O-07 [Medium] Release verification gaps remain for UI, printing, deployment and hardware
- **Severity:** Medium (release readiness).
- **Affected file/module:** Desktop UI automation/manual smoke, physical printing, bundled-font shaping on target hardware, installer/deployment, target-hardware restore drills, genuine non-loopback network tests.
- **Observed behavior:** Automated tests are service/API/SQLite integration with temp databases, now including verified/scheduled/encrypted backup/restore and retention, durable print-job rendering/status, batch/expiry/FEFO workflows, reports, devices/notifications, transfer cancellation/partial receipt, price history, product translations/images, localization overrides, POS override presentation logic, desktop API retry-key behavior and localization parity. No fresh manual GUI interaction smoke on target hardware for newer controls, real printer/spooler output, manual bundled-font shaping, Windows installer/service behavior, target-hardware restore drill or genuine non-loopback HTTP rejection test has been recorded.
- **Expected behavior:** Release acceptance includes target-hardware UI smoke/automation, printer output, font shaping, restore drill (including `media/` image files), installer and network boundary checks.
- **Recommended correction:** Execute the recorded manual/automated checklist in `TESTING.md`/`DEPLOYMENT.md` before production; complete hardware/environment verification in the roadmap phase.
- **Corrected/tested status:** Partially resolved; automated scheduled/encrypted backup, print-job, batch, report, device/notification/attribution, statements/EOD, finance administration, closure/deferred workflows, desktop build and localization checks pass; manual/hardware/deployment items remain open (`KNOWN_ISSUES.md` M-4 and `docs/DEMO_CHECKLIST.md`).

### O-08 [Medium] Cloud sync, cross-row DB invariants and production policy sign-offs are deferred/open
- **Severity:** Medium (scope gap, not regression).
- **Affected file/module:** `Sync*` tables, cross-row SQLite invariants, production accounting/tax policy configuration.
- **Observed behavior:** The deferred single-PC software batch is now implemented and tested under approved demo defaults: category/payment-method translations via `LocalizedResources`, automated low-stock/expense Owner notifications, per-sale/held-bill device links and validated header attribution, backdated sales/expenses restricted to an existing open period, chronological statements, date-aware EOD, finance account/fiscal-period administration and 15 additive consistency triggers. Cloud sync (`Sync*` dormant), PostgreSQL/conflict handling, cross-row triggers for service-enforced invariants and production tax/accounting policy sign-offs remain deferred/open; physical printer transport is not yet verified.
- **Expected behavior:** Each remaining workflow stays clearly documented as deferred until implemented transactionally with tests, permissions and additive migrations only if needed.
- **Recommended correction:** Sequence per roadmap; obtain production sign-off and implement remaining approved workflows one at a time with accounting invariants, permissions, rollback and tests.
- **Corrected/tested status:** Single-PC software batch resolved and verified; remaining deferred/open areas documented in requirements, implementation status, known issues and roadmap (`KNOWN_ISSUES.md` M-1/L-1/L-2).

### O-09 [Low/Medium] Negative-stock authorization and broad audit detail remain incomplete
- **Severity:** Low/Medium (policy/audit defense-in-depth).
- **Affected file/module:** Permission configuration, posting services, `AuditLogs` writers.
- **Observed behavior:** Per-cashier maximum discount percentages (0-100%) are implemented, stored, enforced for sales/held-bill completion and tested. Approved demo policy rejects negative stock in services and 2 additive DB triggers. Shared request-context middleware propagates correlation/HTTP/IP/validated device attribution; category, brand, store profile, localization, category/payment-method translation and finance account/period edits capture before/after JSON, plus device/template/print/notification/backup/batch audit entries. Some older admin writes still carry summary-only details.
- **Expected behavior:** Documented sensitive thresholds and complete audit trail for configured high-risk actions.
- **Recommended correction:** Keep negative stock rejected unless the Owner later approves a policy; continue expanding uniform before/after JSON for older admin actions as requirements mature.
- **Corrected/tested status:** Partially resolved; cashier discount cap, no-negative-stock triggers and deferred-batch audit attribution are complete; older summary-only admin payloads remain future hardening (`KNOWN_ISSUES.md` M-5).

## 4. Business scenario coverage

`tests/KiryanaPOS.IntegrationTests/BusinessScenarioTests.cs` covers the 16 supplied scenarios (purchase cartons/bottles, kg/grams, fractional kg, weighted average, credit sale, partial customer payment, customer advance, supplier credit purchase, partial supplier payment, sale return, multi-tender cash sale, expense/drawer check, insufficient stock rollback, duplicate invoice rejection, simulated failed posting rollback, concurrent transactions) plus supplier purchase-return and regression cases. `FeatureWorkflowTests.cs` adds purchase-return variance/duplicate-line rollback, negotiated purchase-return credit validation/variance/refund cap/reversal, held lifecycle with captured-price check, inactive barcode and credit-sale capped refund/customer credit. `ReversalTransferAndBackupTests.cs` adds supplier refund plus purchase-return reversal, expense reversal, standalone payment reversal, inter-branch transfer accounting/role checks, verified backup/restore, SQLite busy lock retry, discounted multi-product/full-return top-product reconciliation and sequential partial credit-sale returns. `BatchTrackingTests.cs` covers batch/expiry/FEFO allocation, returns, adjustments, counts, transfer propagation and expiry reports. `ClosureWorkflowTests.cs` covers transfer cancellation and partial receipt cost/batch/journal/status/guard behavior, effective price-type history, product translations, product image validation/storage/primary/integrity/deletion. `BackupEncryptionAndPrintTests.cs` covers scheduled encrypted backup/retention/restore, product-image media archive backup/restore and durable receipt templates/print-job transitions. `ReportTests.cs` covers stock and slow-moving reports. `SystemManagementTests.cs` covers device registration/revocation/fingerprint conflicts, notification recipient workflows and localized-resource validation/upsert/active filtering/audit. `SecurityWorkflowTests.cs` covers HTTP auth/permissions, cashier discount ceiling, idempotency replay/mismatch/concurrency/restart/expiry/in-progress/failed collision and closure endpoint exposure. Unit tests cover math/costing/calculators/localization/desktop presentation logic/desktop API retry keys.

## 6. Final closure pass findings (2027-01-01)

### F-01 [High, Resolved] Batch/expiry workflows were rejected instead of supported
- **Severity:** High (core product/inventory scope gap).
- **Affected file/module:** `BatchSupport.cs`, `PurchasingService`, `SalesService`, `InventoryService`, `CatalogService`, `ReportService`, desktop Products/Inventory/Reports.
- **Observed behavior:** Batch/expiry-tracked products and lines were rejected with `batch_tracking_not_supported`; no FEFO or batch balance workflow existed.
- **Expected behavior:** Batch and expiry metadata are validated and persisted; outbound flows use FEFO or validated explicit batches; returns/reversals/adjustments/counts/transfers preserve batch quantities and links; expiry/batch reporting works.
- **Recommended correction:** Implement shared batch allocation/receipt/issue helpers over existing `ProductBatches`/movement columns, wire services/API/desktop and add regression coverage.
- **Corrected/tested status:** Resolved; `BatchTrackingTests` passes and full Release suite is green. No migration needed.

### F-02 [Medium, Resolved] Negotiated purchase-return credits were not supported and latent invoice-discount subtotal bug existed
- **Severity:** Medium (purchasing/supplier settlement gap; latent header formula defect).
- **Affected file/module:** `PurchasingService.CreatePurchaseReturnAsync`, purchasing DTO/Desktop view.
- **Observed behavior:** Purchase returns used only calculated value with no negotiated credit; header subtotal calculation could violate `GrandTotal = Subtotal + Tax` for invoice-discount returns.
- **Expected behavior:** Optional `NegotiatedCreditPaisa` must be positive and no greater than the calculated return value (`negotiated_credit_invalid`); reduction is allocated to header subtotal then tax, preserving header totals, and negotiated credit caps the refund. Reversal mirrors all entries.
- **Recommended correction:** Fix return subtotal to `net - invoiceShare`, validate/allocate negotiated credit, cap refund, expose API/UI and test variance/ledger/journal/reversal.
- **Corrected/tested status:** Resolved; `FeatureWorkflowTests.Negotiated_purchase_return_credit_adjusts_variance_refund_cap_and_reverses_cleanly` passes.

### F-03 [Medium, Resolved] Backup scheduling/retention/encryption and durable printing were unimplemented
- **Severity:** Medium (operational resilience and printing gap).
- **Affected file/module:** `BackupService`, new `BackupSchedulerService`, `PrintService`, settings/routes/viewmodels/views.
- **Observed behavior:** Manual backups only, no policy/retention/encryption; receipt templates/print jobs existed only as unused schema.
- **Expected behavior:** Config-driven scheduled backup with retention/pruning and optional AES-256-GCM encryption/key-required restore/pre-restore protection; durable receipt template and print-job workflows with rendered payload and status transitions.
- **Recommended correction:** Implement policy/encryption/retention/scheduler and print rendering/jobs/endpoints/desktop wiring; add integration coverage.
- **Corrected/tested status:** Resolved; `BackupEncryptionAndPrintTests` (3 tests) passes, including encrypted backup/restore of product-image media. Physical printer/spooler output remains an environment acceptance item (O-07).

### F-04 [Medium, Resolved] Reports, devices and notification logs were missing
- **Severity:** Medium (reporting/system administration gap).
- **Affected file/module:** `ReportService`, `SystemManagementService`, API endpoints, desktop Reports/Settings.
- **Observed behavior:** No stock valuation/reorder, slow-moving or expiry report; no device registration or durable notification log workflow.
- **Expected behavior:** Add read-only stock/slow-moving/expiry reports with CSV export; owner-administered local device upsert/revocation with fingerprint conflict rejection; durable `InApp` notifications with caller-scoped read state and rejected external channels.
- **Recommended correction:** Implement services/endpoints/desktop wiring and integration tests.
- **Corrected/tested status:** Resolved; `ReportTests` (1) and `SystemManagementTests` (2) pass; full suite green.

### F-05 [Medium, Resolved] Desktop automatic retries did not reuse idempotency keys
- **Severity:** Medium (duplicate-posting risk on transport retry).
- **Affected file/module:** `src/KiryanaPOS.Desktop/Services/ApiClient.cs`, new `ApiClientTests.cs`.
- **Observed behavior:** Desktop blocked duplicate clicks but transport failures had no stable key reuse/timeout mapping.
- **Expected behavior:** One key per logical mutating command reused across transport retries, new key for explicit command, no key on GET, stable timeout/unreachable errors.
- **Recommended correction:** Add key lifecycle, bounded retries and test seam; add unit tests.
- **Corrected/tested status:** Resolved; `ApiClientTests` (4 tests) passes.

### F-06 [High, Resolved] Non-loopback network boundary lacked explicit guard
- **Severity:** High if API were exposed beyond loopback.
- **Affected file/module:** `src/KiryanaPOS.Api/Program.cs`, `appsettings.json`, `SECURITY.md`/`DEPLOYMENT.md`.
- **Observed behavior:** Default binding was loopback, but startup accepted arbitrary configured URLs and runtime requests were not rejected by remote address.
- **Expected behavior:** Startup fails on non-loopback configured `Urls`; runtime middleware returns `403 loopback_only` for non-loopback remote IPs; local-only Owner setup remains enforced.
- **Recommended correction:** Validate configured URLs at startup and add remote-IP guard middleware; keep LAN unsupported until TLS/device-trust controls.
- **Corrected/tested status:** Resolved in code; startup/runtime paths documented and `SecurityWorkflowTests` remain green. Genuine two-machine network acceptance remains open/deferred (O-02/O-07).

### F-07 [Medium, Resolved] Canonical docs were stale after delivered workflows
- **Severity:** Medium (misleading status/coverage).
- **Affected file/module:** `README.md`, `docs/IMPLEMENTATION_STATUS.md`, `KNOWN_ISSUES.md`, `UPDATED_ROADMAP.md`, `AUDIT_REPORT.md`, `TEST_RESULTS.md`, `TESTING.md`, `API.md`, `DATABASE.md`, `DATABASE_GAP_ANALYSIS.md`, `DECISIONS.md`, `BUSINESS_RULES.md`, `REQUIREMENTS.md`, `SECURITY.md`, `SECURITY_GAP_ANALYSIS.md`, `PERMISSIONS.md`, `ARCHITECTURE.md`, `DEPLOYMENT.md`.
- **Observed behavior:** Older baseline counts (36+64=100) and deferred descriptions did not match implemented batch/backup/print/report/device/notification/retry changes.
- **Expected behavior:** Canonical docs reflect verified 132-test baseline, implemented vs blocked/deferred scope and exact corrections.
- **Recommended correction:** Refresh all canonical docs without changing 66-table documentation coverage; rerun full gate.
- **Corrected/tested status:** Corrected in this pass; final restore/build/test verification recorded in `TEST_RESULTS.md` (43 unit + 89 integration = 132 passed).

### F-08 [High, Resolved] Transfer partial receipt and cancellation were missing
- **Severity:** High (inventory/accounting workflow gap).
- **Affected file/module:** `InventoryService`, `TransferStatus`, transfer DTOs/endpoints/`ApiClient`, `InventoryViewModel`/`InventoryView`, `ClosureWorkflowTests`.
- **Observed behavior:** Transfers supported only draft/dispatch/full receipt; no partial receipt, cancellation, derived received quantities, proportional cost allocation or source restoration.
- **Expected behavior:** `Partial` status derives received quantities from `TransferIn` movements, allocates remaining cost proportionally with final-receipt rounding, creates destination batches without mutating source batch FK, posts receipts through `1210`, allows source-only draft/in-transit cancellation restoring weighted-average stock/batch/journal, rejects over-receipt/replay/cancellation of partial/received transfers.
- **Recommended correction:** Implement shared receive core, partial/cancel endpoints/UI and tests using existing schema/enum storage.
- **Corrected/tested status:** Resolved; `ClosureWorkflowTests.Partial_transfer_receipt_updates_batches_cost_journals_and_allows_final_receipt` and cancellation coverage pass; no schema migration.

### F-09 [Medium, Resolved] Price-type history and product translation administration were absent
- **Severity:** Medium (catalog/pricing/localization gap).
- **Affected file/module:** `CatalogService`, `CatalogDtos`, product endpoints, `ProductsViewModel`/`ProductsView`, `LocalizationService`.
- **Observed behavior:** Only effective retail price via product units was managed; wholesale/minimum/purchase-reference history and product translations had schema without workflow/UI.
- **Expected behavior:** Effective-dated price rows for all four types insert new rows and close prior active rows without editing history; configured-language product translations save/display/search with blank-name deletion; desktop editor/price history exposed.
- **Recommended correction:** Implement service/DTO/API/desktop workflows and tests over existing `ProductPrices`/`ProductTranslations`.
- **Corrected/tested status:** Resolved; `ClosureWorkflowTests.Product_translations_and_effective_dated_price_types_round_trip_and_keep_history` and HTTP workflow coverage pass.

### F-10 [Medium, Resolved] Product image management was schema-only
- **Severity:** Medium (catalog/demo completeness gap).
- **Affected file/module:** `CatalogService`, `CatalogDtos`, product endpoints, `ProductsViewModel`/`ProductsView`/code-behind.
- **Observed behavior:** `ProductImages` schema existed but upload/storage/primary/delete/preview/content endpoints and UI were absent.
- **Expected behavior:** Accept base64 JPEG/PNG/WebP up to 2 MB with declared-type/magic validation, store under database `media/` path with containment, SHA-256 integrity, one-primary switching, delete row+file, permission and audit coverage, desktop browse/preview.
- **Recommended correction:** Implement service/API/desktop and tests without new schema.
- **Corrected/tested status:** Resolved; `ClosureWorkflowTests` image coverage and HTTP endpoint coverage pass; local media is now captured by the backup media archive sidecar and restored with the database (F-13).

### F-11 [Medium, Resolved] Localization overrides and bundled fonts were missing
- **Severity:** Medium (localization completeness/rendering consistency gap).
- **Affected file/module:** `SystemManagementService`, `SystemDtos`, localization routes, `LocalizationService`/`LocalizationManager`, `MainWindowViewModel`, `SettingsViewModel`/`SettingsView`, `Assets/Fonts`.
- **Observed behavior:** `LocalizedResources` had no administration/load precedence workflow; desktop relied on system font fallback for Urdu/Sindhi.
- **Expected behavior:** Store-scoped override validation/upsert/list with `settings.manage`, active override loading with `auth.session`, requested-language override precedence/fallback, inactive suppression, audit; bundle OFL Noto Nastaliq Urdu and Noto Naskh Arabic resources.
- **Recommended correction:** Implement API/service/desktop override workflow, load/clear lifecycle, bundled fonts/licences and unit/integration/HTTP tests.
- **Corrected/tested status:** Resolved in code/tests; `SystemManagementTests`, `DesktopPresentationTests`, `SecurityWorkflowTests` and localization parity pass. Manual target-hardware font shaping remains open (O-07).

### F-12 [Low, Resolved] Desktop POS price override and desktop presentation tests were absent
- **Severity:** Low (POS UX/coverage gap).
- **Affected file/module:** `PosViewModel`, `PosView`, `DesktopPresentationTests`, `ApiClient`.
- **Observed behavior:** Sale API accepted `UnitPricePaisa` under `sales.price.override`, but POS had no per-line override control and key presentation logic had no unit tests.
- **Expected behavior:** POS exposes integer-safe override input/reset/invalid flags, sends override only when enabled, maps API errors; presentation helpers covered by unit tests.
- **Recommended correction:** Add POS override state/UI/command and `DesktopPresentationTests`.
- **Corrected/tested status:** Resolved; `DesktopPresentationTests` (3 tests) pass and full suite green; minimum-sale enforcement requiring `sales.price.override` was added under ADR-050/approved demo policy with `Wholesale` reference-only.

### F-13 [Medium, Resolved] SQLite backup snapshots did not include local product image media
- **Severity:** Medium (operational recovery risk).
- **Affected file/module:** `BackupService`, `ProductImages` local `media/` directory, deployment operations.
- **Observed behavior:** Previously verified/scheduled/encrypted backups captured the SQLite database only; product image bytes live under the database directory's `media/` subtree and were not included. Restoring on a machine without the original `media/` directory left image metadata rows whose files were missing.
- **Expected behavior:** Restore procedures preserve/restore product image media together with the database, and any packaged backup captures both.
- **Recommended correction:** Include a validated/encrypted media archive alongside every database backup, prune/delete it with its backup, and restore validated media atomically with the database while retaining an operator file-level backup requirement for OS migration.
- **Corrected/tested status:** Resolved; every backup writes a matching `.media` ZIP sidecar (encrypted with the configured AES-256-GCM key), retention deletes sidecars with their backups, and restore validates/extracts the archive and replaces the local `media/` tree with rollback on failure. `BackupEncryptionAndPrintTests.Encrypted_backup_and_restore_preserves_product_image_media_files` passes; target-hardware restore drills remain O-07.

### G-01 [High, Resolved] Backdated journals could show incorrect statement/end-of-day values and fiscal reopen could silently overlap
- **Severity:** High (reporting/accounting correctness).
- **Affected file/module:** `ReportService` (customer/supplier statements, end-of-day), `FinanceAdminService.ReopenFiscalPeriodAsync`.
- **Observed behavior:** Statement lines trusted stored `BalanceAfterPaisa`, which becomes wrong for out-of-order backdated ledger entries; end-of-day always selected the current open cash session and computed expected cash from today's drawer rather than the session overlapping the requested business date; reopening a closed fiscal period that would overlap another period returned an unchanged period instead of failing.
- **Expected behavior:** Statement running balances recompute chronologically from the statement opening balance; end-of-day selects the latest cash session overlapping the selected date, reports its actual open status, and computes expected cash from that session's movements through the end of that day; overlapping reopen raises a conflict.
- **Recommended correction:** Order statement ledger lines by date/id and compute running balances sequentially; query overlapping sessions and filter cash movements by business-day end; throw `AppException.Conflict("fiscal_period_overlap", ...)` on reopen overlap.
- **Corrected/tested status:** Resolved; `DeferredWorkflowTests.Backdated_customer_sales_produce_chronological_statement_balances_and_historical_end_of_day` and finance administration overlap tests pass; docs/business rules updated.

### G-02 [Medium, Resolved] Deferred translations, automated notifications and request/device linkage were unimplemented
- **Severity:** Medium (feature/audit completeness).
- **Affected file/module:** `CatalogService`, `NotificationSupport`, `PostingSupport`, sales/cash services, `PosRequestContextMiddleware`, desktop `DeviceIdentity`/`ApiClient`/`SettingsViewModel`.
- **Observed behavior:** Category/payment-method names had no translation mechanism, low-stock/expense actions did not generate Owner alerts, sale/held-bill device links were not wired from desktop requests, and optional request headers were not consistently propagated/validated for audit attribution.
- **Expected behavior:** Reuse `LocalizedResources` namespaces `CategoryName`/`PaymentMethodName`; write deduplicated unread `LOW_STOCK` and `EXPENSE_RECORDED` in-app notifications to active Owners; persist/send validated device ids and ignore invalid/stale headers for attribution; validate explicit request device ids; preload/edit translations in Settings and map active bootstrap translations.
- **Recommended correction:** Implement service/API/desktop wiring over existing schema, add audit JSON and tests, expand catalogs to 776 keys, use shared middleware in production and test server.
- **Corrected/tested status:** Resolved; `DeferredWorkflowTests`, `SecurityWorkflowTests` and localization parity tests pass; no new tables required.

### G-03 [Medium, Resolved] Finance administration, backdating policy and consistency triggers were absent
- **Severity:** Medium (policy enforcement/direct-SQL defense).
- **Affected file/module:** `FinanceAdminService`, finance API/Settings UI, `PostingSupport` open-period resolution, migration `20270101090000_AddConsistencyTriggers`.
- **Observed behavior:** Accounts/fiscal periods had no administration UI/API, missing periods were auto-created during posting, future/out-of-period backdating was not uniformly rejected, and posted header financial fields/finality/negative balances lacked DB triggers.
- **Expected behavior:** Add `finance.manage` account hierarchy/period lifecycle with system-account protection, duplicate/cycle/in-use/overlap/close-order rules and audit; reject backdated postings without an existing open period and reject future timestamps while resolving sale prices at requested time; add 15 triggers for posted financial immutability, reversed-state finality (omitting Purchases reverse trigger so purchase-return reversal can reopen purchase) and non-negative stock/batch quantities.
- **Recommended correction:** Implement finance service/endpoints/desktop, tighten `EnsureOpenPeriodAsync`, add additive trigger migration and update schema expectations/tests.
- **Corrected/tested status:** Resolved; `DeferredWorkflowTests` and `SchemaTests` pass (66 tables, 46 triggers, 50 permissions), `SecurityWorkflowTests` covers finance endpoints.

### G-04 [Low, Resolved] New desktop controls and statement labels required localization/XAML completion
- **Severity:** Low (UI/localization completeness).
- **Affected file/module:** `SettingsViewModel`/`SettingsView.axaml`, `ReportsViewModel`/`ReportsView.axaml`, `en/ur/sd.json`, `CommonViewModels`.
- **Observed behavior:** Settings lacked translation preload/parent-account/fiscal-period controls, Reports lacked statement/EOD controls and printable HTML, statement labels `Opening`/`Closing` were hardcoded, and new keys did not exist in catalogs.
- **Expected behavior:** Desktop supports all deferred workflows with localized labels, preloads existing translations, disambiguates shared translation selection, exports self-contained printable HTML with `lang`/`dir`, and all three catalogs have parity at 776 keys.
- **Recommended correction:** Add ViewModel/XAML support, localize labels, validate/populate all catalogs, keep `DocumentationTests` schema docs intact.
- **Corrected/tested status:** Resolved; Release build succeeds, catalog JSON/key parity validated at 776 keys, desktop presentation tests and full suite pass; manual GUI/RTL acceptance remains O-07 / `docs/DEMO_CHECKLIST.md`.

## 5. Audit conclusion and approval gate

The current local single-PC working tree is **build- and test-verified** at 43 unit + 89 integration = 132 passing tests with 0 build warnings/errors and 0 failures/skips. Critical build breaks, setup-owner loopback misplacement, duplicate-line purchase-return overdraw, partial-return rounding allocation, inactive barcode lookup, credit-sale refund cap, backup relative-path restore failure, multi-branch operator context, missing reversal/transfer/backup workflows, missing idempotency middleware, top-product discount reporting, bounded SQLite busy retry, held-bill captured pricing, blank Users & permissions page/Owner action exposure and localization/documentation regressions identified in this audit cycle are corrected and covered by automated tests. The explicit `--seed-demo` fixture now supplies verifiable demo data for the running single-PC app: posted business documents go through production services, with audited cashier identity/marker rows written only via the shared context. The closure passes delivered batch/expiry/FEFO support, negotiated credits and the latent purchase-return header formula, scheduled/encrypted/retention backup with matching product-image media archive, durable receipt templates/print jobs, stock/slow-moving/expiry reports, device registration/attribution, in-app and automated notifications, desktop retry-key hardening, startup/runtime loopback guards, transfer cancellation/partial receipt, POS unit-price override and minimum-sale enforcement, effective price history, product/category/payment-method translations/images, localization overrides, bundled font resources, backdated posting policy, chronological statements, date-aware end-of-day reports, finance account/fiscal-period administration and 15 additive consistency triggers.

Remaining approval gates: keep the API loopback-only until LAN/TLS/device-trust enforcement/rate-limiting controls are implemented and verified (O-02); complete target-hardware GUI/RTL/font-shaping, physical printer/spooler output, Windows installer/service, restore-drill (including the media archive) and genuine non-loopback network acceptance (O-07) using `docs/DEMO_CHECKLIST.md`; address remaining database/audit defense-in-depth items as prioritized (O-06/O-09); and keep cloud sync, cross-row DB triggers and production tax/accounting policy sign-offs explicitly out of current claims (O-08). No LAN exposure, production hardware rollout or unresolved financial-policy redesign is approved by this audit without product-owner review and the verification gate.
