# KiryanaPOS Audit Report

**Audit date:** 2026-12-31  
**Scope:** Current working tree (foundation commits plus Phase 1 security/catalog/inventory/sales/purchasing completion, reversal/transfer/backup/idempotency completion and audit fixes).  
**Auditor verification baseline:** `dotnet restore KiryanaPOS.sln`, `dotnet build KiryanaPOS.sln -c Release` (0 warnings, 0 errors), and `dotnet test KiryanaPOS.sln -c Release` (36 unit + 64 integration = **100 passed, 0 failed, 0 skipped**).  
**Deployment status:** Local single-PC loopback only. No LAN exposure is approved by this audit.

Every finding below records severity, affected file/module, observed behavior, expected behavior, recommended correction, and corrected/tested status. Open findings are also tracked in `docs/KNOWN_ISSUES.md`; sequencing is in `docs/UPDATED_ROADMAP.md`.

## 1. Verified delivered scope

- 66-table SQLite schema with additive migrations (permission overrides, reversal/reporting/transfers, cashier discount limit), 31 integrity triggers, integer paisa/milli-unit/cost arithmetic, UTC ticks, UUIDv7 IDs and optimistic concurrency.
- First-run Owner setup (loopback-only), PBKDF2 password login, hashed opaque sessions with expiry/lockout/revocation, Owner/Cashier roles, per-user permission overrides, API permission enforcement, per-cashier discount ceilings and Owner user management.
- Store settings, categories/brands, product units/effective retail prices/barcodes, barcode lookup (active products/units only), POS unit selection and captured-price held bills.
- Sales with split tenders/credit/advance/discounts/tax, partial/full sale returns with capped external refunds, full sale reversal; purchases with supplier credit/advance/discounts/tax; purchase returns with current-average inventory relief, `4300` variance posting, supplier refunds and purchase-return reversal.
- Manual stock adjustments, physical stock counts, inter-branch transfers through `1210 Inventory In Transit`, standalone customer/supplier payment reversal, expense reversal, cash sessions with drawer availability guards, opening float journaling, verified online backup/restore, HTTP idempotency middleware, SQLite busy-lock retry, reports/dashboard and persisted invoice-discount reporting.
- Avalonia desktop pages (including transfer, refund/reversal and backup controls) and English/Urdu/Sindhi localization (593 keys each), RTL switching and localized error mapping.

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
- **Corrected/tested status:** Corrected; catalogs have 593 identical keys each; `Localization_catalogs_have_identical_keys_and_placeholders` passes; desktop Release build succeeds. Manual UI/RTL smoke of these labels/controls remains a release check.

### R-11 [Medium] Desktop POS/purchase/product preview and input regressions
- **Severity:** Medium (UI calculation/validation inconsistency).
- **Affected file/module:** `PosViewModel`, `PurchasesViewModel`, `ProductsViewModel`, `Formatters`, related views.
- **Observed behavior:** Earlier audit found stale hidden tender state affecting POS previews, purchase cost/tax preview not refreshing, opening-stock cost required contrary to API, and formatter quantityÃ—price overflow risk.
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
- **Corrected/tested status:** Corrected in this pass; `DocumentationTests` verifies 66-table coverage and all 100 Release tests pass. Root files point to `docs/` versions.

### R-14 [Medium] Automated coverage for 16 business scenarios and new workflows was incomplete
- **Severity:** Medium (regression risk).
- **Affected file/module:** `tests/KiryanaPOS.IntegrationTests/*`, `tests/KiryanaPOS.UnitTests/*`.
- **Observed behavior:** Earlier baseline lacked explicit scenario/accounting coverage for some newly added flows (purchase returns variance/rollback, held lifecycle, inactive barcode, localization).
- **Expected behavior:** Automated coverage asserts accounting invariants, rollback, permissions, cumulative limits, localization parity and the 16 supplied business scenarios.
- **Recommended correction:** Add scenario/accounting/service workflow tests and calculator/localization parity tests; keep documentation sync test.
- **Corrected/tested status:** Added/extended tests; full Release run passes 36 unit + 64 integration = 100 tests (see `docs/TEST_RESULTS.md`).

### R-15 [Low] New authentication/admin localization keys were missing/parity risk
- **Severity:** Low (UI localization).
- **Affected file/module:** `src/KiryanaPOS.Desktop/Localization/{en,ur,sd}.json`, `LocalizationAndCalculatorTests`.
- **Observed behavior:** New security/settings/catalog/held screens introduced keys that needed parity across all three catalogs and placeholder checks.
- **Expected behavior:** All catalogs contain identical keys and placeholders; referenced keys exist.
- **Recommended correction:** Add missing keys to all catalogs and keep dynamic parity/reference tests.
- **Corrected/tested status:** Corrected; 593 keys in each catalog; parity/reference test passes.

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
- **Corrected/tested status:** Resolved; `IdempotencyMiddleware` added and `SecurityWorkflowTests` covers replay, hash mismatch, invalid key, concurrent request, expiry, in-progress/failed collision and restart persistence. Desktop automatic retry with a stable key remains future (L-2).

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
- **Expected behavior:** Each workflow posts atomically with mirrored journals/ledgers/stock/cash, dedicated permissions, desktop controls and integration tests; deferred batch/expiry, print queue, sync and scheduled/encrypted backups remain clearly documented as deferred.
- **Recommended correction:** Implement transactional services/endpoints, add API methods/UI controls and localization keys, and add integration tests for each workflow.
- **Corrected/tested status:** Resolved for implemented workflows; `ReversalTransferAndBackupTests`, `SecurityWorkflowTests`, desktop Release build and localization parity pass (100 tests total). Batch/expiry, in-transit cancellation/return, printing queue, sync and backup scheduling/encryption remain open/deferred.

### R-24 [Low] Held-bill checkout recalculated current prices instead of captured prices (former O-10)
- **Severity:** Low (business policy/UI consistency).
- **Affected file/module:** `SalesService.CreateSaleAsync` held-bill resume path, `PosViewModel` held flow, docs ADR-037.
- **Observed behavior:** Resumed checkout resolved current catalog prices/tax, so price changes between hold and resume could alter totals.
- **Expected behavior:** Checkout honors captured held-item unit price/discounts/invoice discount consistently with UI status messaging.
- **Recommended correction:** Carry captured held-item prices/discounts into checkout, document the policy and add a price-change test.
- **Corrected/tested status:** Resolved; `FeatureWorkflowTests.Held_bill_lifecycle_has_no_posting_effect_and_resumes_to_a_completed_sale` changes price after resume and verifies captured price is used.

## 3. Open findings (current)

### O-02 [High] LAN security/deployment controls remain unimplemented
- **Severity:** High if API is exposed beyond loopback.
- **Affected file/module:** API binding/TLS/device enrollment/rate limiting, deployment configuration, tests.
- **Observed behavior:** API binds `http://127.0.0.1:5187`; TLS trust, device enrollment, network rate limiting and multi-terminal acceptance are not implemented. `setup-owner` loopback enforcement is implemented in code, but genuine non-loopback network rejection lacks an automated network test.
- **Expected behavior:** Secure authenticated/TLS LAN operation with device trust, rate limiting, explicit host configuration and acceptance testing before exposure.
- **Recommended correction:** Keep loopback-only; implement LAN transport/device trust/rate limiting/firewall guidance and non-loopback tests in an approved future phase.
- **Corrected/tested status:** Open/deferred; loopback boundary maintained and documented in `KNOWN_ISSUES.md` H-1.

### O-06 [Medium] Database triggers do not mirror all application-level economic invariants
- **Severity:** Medium (defense-in-depth/residual risk).
- **Affected file/module:** Migrations/triggers, journal/stock/return services.
- **Observed behavior:** Header economic calculations, journal line/header sum equality, cumulative return limits and stock balance recomputation are enforced in services/tests, not by triggers. Header status updates remain possible through services as designed.
- **Expected behavior:** Application rules forbid economic edits; stronger triggers would add direct-SQL protection.
- **Recommended correction:** Keep posted writes through services; consider additive triggers for header economic immutability and journal-line/header sum checks in a later migration with tests.
- **Corrected/tested status:** Open residual risk; documented in `DATABASE_GAP_ANALYSIS.md` DB-02 and `KNOWN_ISSUES.md` M-3.

### O-07 [Medium] Release verification gaps remain for UI, printing, deployment and backup policy
- **Severity:** Medium (release readiness).
- **Affected file/module:** Desktop UI automation/manual smoke, printing, installer/deployment, scheduled/encrypted backups, genuine non-loopback network tests.
- **Observed behavior:** Automated tests are service/API/SQLite integration with temp databases, now including verified backup/restore round-trip, reversal/transfer workflows, idempotency and localization parity. No fresh manual GUI interaction smoke on target hardware for newer refund/reversal/transfer/backup controls, real printer output, Windows installer behavior, scheduled backup/retention/encryption, target-hardware restore drill or genuine non-loopback HTTP rejection test has been recorded.
- **Expected behavior:** Release acceptance includes target-hardware UI smoke/automation, printer output, restore drill, installer and network boundary checks.
- **Recommended correction:** Execute the recorded manual/automated checklist in `TESTING.md`/`DEPLOYMENT.md` before production; implement scheduled/encrypted backup policy and hardware verification in the roadmap phase.
- **Corrected/tested status:** Partially resolved; automated backup/restore, desktop build and localization parity pass; manual/hardware/deployment items remain open (`KNOWN_ISSUES.md` M-4).

### O-08 [Medium] Remaining schema-present workflows are deferred by design
- **Severity:** Medium (scope gap, not regression).
- **Affected file/module:** Batch/expiry allocation, in-transit transfer cancellation/return, negotiated purchase-return credits, durable print queue/templates, cloud sync, device enrollment, notification logs.
- **Observed behavior:** Transfers, supplier refunds, payment/expense/purchase-return reversals, verified backups and idempotency are implemented. Batch/expiry-tracked lines are explicitly rejected with `batch_tracking_not_supported`; the remaining areas have schema but no active API/UI workflow.
- **Expected behavior:** Each remaining workflow stays clearly documented as deferred until implemented transactionally with tests, permissions and additive migrations only if needed.
- **Recommended correction:** Sequence per roadmap; implement one workflow at a time with accounting invariants, permissions, rollback and tests.
- **Corrected/tested status:** Partially resolved; remaining deferred areas documented in requirements, implementation status, known issues and roadmap (`KNOWN_ISSUES.md` M-1).

### O-09 [Low/Medium] Negative-stock authorization and broad audit detail remain incomplete
- **Severity:** Low/Medium (policy/audit defense-in-depth).
- **Affected file/module:** Permission configuration, posting services, `AuditLogs` writers.
- **Observed behavior:** Per-cashier maximum discount percentages (0â€“100%) are implemented, stored, enforced for sales/held-bill completion and tested. Negative-stock authorization remains unavailable (insufficient stock is rejected); before/after master-data audit JSON and complete correlation coverage are not universal.
- **Expected behavior:** Documented sensitive thresholds and complete audit trail for configured high-risk actions.
- **Recommended correction:** Decide whether negative stock should ever be authorized; if so add policy enforcement/tests. Expand audit payload/correlation coverage as requirements mature.
- **Corrected/tested status:** Partially resolved; cashier discount cap complete, remaining audit/negative-stock items open (`KNOWN_ISSUES.md` M-5).

## 4. Business scenario coverage

`tests/KiryanaPOS.IntegrationTests/BusinessScenarioTests.cs` covers the 16 supplied scenarios (purchase cartons/bottles, kg/grams, fractional kg, weighted average, credit sale, partial customer payment, customer advance, supplier credit purchase, partial supplier payment, sale return, multi-tender cash sale, expense/drawer check, insufficient stock rollback, duplicate invoice rejection, simulated failed posting rollback, concurrent transactions) plus supplier purchase-return and regression cases. `FeatureWorkflowTests.cs` adds purchase-return variance/duplicate-line rollback, held lifecycle with captured-price check, inactive barcode and credit-sale capped refund/customer credit. `ReversalTransferAndBackupTests.cs` adds supplier refund plus purchase-return reversal, expense reversal, standalone payment reversal, inter-branch transfer accounting/role checks, verified backup/restore, SQLite busy lock retry, discounted multi-product/full-return top-product reconciliation and sequential partial credit-sale returns. `SecurityWorkflowTests.cs` covers HTTP auth/permissions, cashier discount ceiling and idempotency replay/mismatch/concurrency/restart/expiry/in-progress/failed collision plus endpoint smoke checks. Unit tests cover math/costing/calculators/localization.

## 5. Audit conclusion and approval gate

The current local single-PC working tree is **build- and test-verified** at 36 unit + 64 integration = 100 passing tests with 0 build warnings/errors and 0 failures/skips. Critical build breaks, setup-owner loopback misplacement, duplicate-line purchase-return overdraw, partial-return rounding allocation, inactive barcode lookup, credit-sale refund cap, backup relative-path restore failure, multi-branch operator context, missing reversal/transfer/backup workflows, missing idempotency middleware, top-product discount reporting, bounded SQLite busy retry, held-bill captured pricing and localization/documentation regressions identified in this audit cycle are corrected and covered by automated tests.

Remaining approval gates: keep the API loopback-only until LAN/TLS/device-trust controls are implemented and verified (O-02); complete target-hardware GUI/RTL/printer/installer/network and restore-drill acceptance plus scheduled/encrypted backup policy (O-07); address remaining database/audit defense-in-depth items as prioritized (O-06/O-09); and keep batch/expiry, print queue, sync and other deferred workflows explicitly out of current claims (O-08). No LAN exposure, production hardware rollout or unresolved financial-policy redesign is approved by this audit without product-owner review and the verification gate.
