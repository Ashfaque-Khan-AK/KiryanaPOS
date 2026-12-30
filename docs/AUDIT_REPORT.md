# KiryanaPOS Audit Report

**Audit date:** 2026-12-30  
**Scope:** Current working tree (foundation commits plus Phase 1 security/catalog/inventory/sales/purchasing completion and audit fixes).  
**Auditor verification baseline:** `dotnet restore KiryanaPOS.sln`, `dotnet build KiryanaPOS.sln -c Release` (0 warnings, 0 errors), and `dotnet test KiryanaPOS.sln -c Release` (32 unit + 50 integration = **82 passed, 0 failed, 0 skipped**).  
**Deployment status:** Local single-PC loopback only. No LAN exposure is approved by this audit.

Every finding below records severity, affected file/module, observed behavior, expected behavior, recommended correction, and corrected/tested status. Open findings are also tracked in `docs/KNOWN_ISSUES.md`; sequencing is in `docs/UPDATED_ROADMAP.md`.

## 1. Verified delivered scope

- 66-table SQLite schema with additive permission-override migration, 31 integrity triggers, integer paisa/milli-unit/cost arithmetic, UTC ticks, UUIDv7 IDs and optimistic concurrency.
- First-run Owner setup (loopback-only), PBKDF2 password login, hashed opaque sessions with expiry/lockout/revocation, Owner/Cashier roles, per-user permission overrides, API permission enforcement and Owner user management.
- Store settings, categories/brands, product units/effective retail prices/barcodes, barcode lookup (active products/units only), POS unit selection and held bills.
- Sales with split tenders/credit/advance/discounts/tax, partial/full sale returns, full sale reversal, purchases with supplier credit/advance/discounts/tax, purchase returns with current-average inventory relief and `4300` variance posting.
- Manual stock adjustments, physical stock counts, cash sessions/expenses with drawer availability guards, opening float journaling, reports/dashboard.
- Avalonia desktop pages and English/Urdu/Sindhi localization (538 keys each), RTL switching and localized error mapping.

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
- **Corrected/tested status:** Corrected; catalogs have 538 identical keys each; `Localization_catalogs_have_identical_keys_and_placeholders` passes; desktop Release build succeeds. Manual UI/RTL smoke of these new labels remains a release check.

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
- **Corrected/tested status:** Corrected in this pass; `DocumentationTests` verifies 66-table coverage and all 82 Release tests pass. Root files now point to `docs/` versions.

### R-14 [Medium] Automated coverage for 16 business scenarios and new workflows was incomplete
- **Severity:** Medium (regression risk).
- **Affected file/module:** `tests/KiryanaPOS.IntegrationTests/*`, `tests/KiryanaPOS.UnitTests/*`.
- **Observed behavior:** Earlier baseline lacked explicit scenario/accounting coverage for some newly added flows (purchase returns variance/rollback, held lifecycle, inactive barcode, localization).
- **Expected behavior:** Automated coverage asserts accounting invariants, rollback, permissions, cumulative limits, localization parity and the 16 supplied business scenarios.
- **Recommended correction:** Add scenario/accounting/service workflow tests and calculator/localization parity tests; keep documentation sync test.
- **Corrected/tested status:** Added/extended tests; full Release run passes 32 unit + 50 integration = 82 tests (see `docs/TEST_RESULTS.md`).

### R-15 [Low] New authentication/admin localization keys were missing/parity risk
- **Severity:** Low (UI localization).
- **Affected file/module:** `src/KiryanaPOS.Desktop/Localization/{en,ur,sd}.json`, `LocalizationAndCalculatorTests`.
- **Observed behavior:** New security/settings/catalog/held screens introduced keys that needed parity across all three catalogs and placeholder checks.
- **Expected behavior:** All catalogs contain identical keys and placeholders; referenced keys exist.
- **Recommended correction:** Add missing keys to all catalogs and keep dynamic parity/reference tests.
- **Corrected/tested status:** Corrected; 538 keys in each catalog; parity/reference test passes.

### R-16 [Low] Null-safe login/change-password input handling
- **Severity:** Low (error handling).
- **Affected file/module:** `src/KiryanaPOS.Api/SecurityApi.cs`.
- **Observed behavior:** Missing username/password fields could hit null paths instead of clean validation/authentication failure.
- **Expected behavior:** Null credentials produce stable ProblemDetails, no server error/secret leakage.
- **Recommended correction:** Validate nullable credential fields before hashing/session creation.
- **Corrected/tested status:** Corrected; Release build and `SecurityWorkflowTests` pass.

## 3. Open findings (not fixed in this pass)

### O-01 [High] Credit-sale cash refund can leave the receivable outstanding while paying cash
- **Severity:** High (financial policy/ledger correctness).
- **Affected file/module:** `SalesService.CreateSaleReturnAsync`, `SalesViewModel` return flow, `docs/BUSINESS_RULES.md` ADR-035.
- **Observed behavior:** For an identified customer sale on credit, choosing `RefundMethodId` posts a return credit to AR/customer and an external refund payment that debits AR/customer again; the customer balance can remain as a receivable while cash leaves the drawer. Omitting `RefundMethodId` credits the customer as intended.
- **Expected behavior:** Policy decision required: external cash refunds on unpaid credit sales should be blocked, capped to paid/advance portions, or automatically credited to the customer account with clear UI/API behavior.
- **Recommended correction:** Obtain product-owner/accountant decision; add validation/ledger logic and tests for cash vs credit returns on credit sales, partial payments and advances; update docs/UI.
- **Corrected/tested status:** Open, documented in `docs/KNOWN_ISSUES.md` and requirements/decisions; not changed in this pass.

### O-02 [High] LAN security/deployment controls remain unimplemented
- **Severity:** High if API is exposed beyond loopback.
- **Affected file/module:** API binding/TLS/device enrollment/rate limiting, deployment configuration.
- **Observed behavior:** API binds loopback; TLS trust, device enrollment, network rate limiting and multi-terminal acceptance are not implemented. Setup-owner loopback code path is corrected but non-loopback network rejection lacks an automated network test.
- **Expected behavior:** Secure authenticated/TLS LAN operation with explicit host configuration and verification before exposure.
- **Recommended correction:** Keep loopback-only; implement LAN transport/device trust/rate limiting/firewall guidance and tests in an approved future phase.
- **Corrected/tested status:** Open/deferred; loopback boundary maintained.

### O-03 [High] Posting retries lack idempotency-key enforcement
- **Severity:** High (duplicate financial documents on retry/timeout).
- **Affected file/module:** API middleware/endpoints, `IdempotencyKeys`, posting services.
- **Observed behavior:** Schema exists, but requests have no `Idempotency-Key` behavior; timeout retry can duplicate a sale/purchase/return/payment.
- **Expected behavior:** Same key+hash returns stored response; different hash rejected; no duplicate side effects.
- **Recommended correction:** Implement idempotency middleware/service with request hash, response persistence, in-progress expiry and integration tests before LAN or unreliable-network use.
- **Corrected/tested status:** Open/deferred; documented in `docs/KNOWN_ISSUES.md`.

### O-04 [Medium] Top-product report revenue ignores invoice-discount allocation on lines/returns
- **Severity:** Medium (reporting accuracy).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/ReportService.cs` (`GetTopProductsAsync`), sale/return item schema.
- **Observed behavior:** Top-product revenue sums `SaleItem.NetAmountPaisa` / `SaleReturnItem.NetAmountPaisa` (gross minus line discount) without subtracting allocated invoice discount; return items do not store an invoice-discount share, so returns and overview net revenue can disagree on invoice-discounted sales.
- **Expected behavior:** Product revenue should reconcile to net revenue including allocated invoice discounts, including partial returns.
- **Recommended correction:** Allocate invoice discounts per sale item in reporting and store/derive return invoice-discount allocation (additive schema/field if required); add report reconciliation tests.
- **Corrected/tested status:** Open; documented in `docs/KNOWN_ISSUES.md`; current report tests pass for non-invoice-discount cases.

### O-05 [Medium] SQLite busy retry/backoff and LAN load verification missing
- **Severity:** Medium (reliability under concurrency).
- **Affected file/module:** SQLite transaction manager/connection configuration, tests.
- **Observed behavior:** Default 15-second timeout and immediate write transactions are used; no custom bounded retry with jitter or multi-terminal stress test.
- **Expected behavior:** Transient busy/locked errors retry bounded with jitter and are verified under realistic LAN concurrency.
- **Recommended correction:** Add retry policy, metrics/logging and stress/acceptance tests before LAN.
- **Corrected/tested status:** Open/deferred; single-process rollback/concurrency tests pass.

### O-06 [Medium] Database triggers do not mirror all application-level economic invariants
- **Severity:** Medium (defense-in-depth/residual risk).
- **Affected file/module:** Migrations/triggers, journal/stock/return services.
- **Observed behavior:** Header economic calculations, journal line/header sum equality, cumulative return limits and stock balance recomputation are enforced in services/tests, not by triggers. Header status updates remain possible via ORM/SQL as designed.
- **Expected behavior:** Application rules forbid economic edits; stronger triggers would add direct-SQL protection.
- **Recommended correction:** Keep posted writes through services; consider additive triggers for header economic immutability and journal/stock checks in a later migration with tests.
- **Corrected/tested status:** Open residual risk; documented in `docs/DATABASE_GAP_ANALYSIS.md`/`docs/KNOWN_ISSUES.md`.

### O-07 [Medium] Release verification gaps: desktop UI, printing, backups, installer, network rejection
- **Severity:** Medium (release readiness).
- **Affected file/module:** Desktop UI/test automation, printing, backup/restore, installer/deployment, network tests.
- **Observed behavior:** Automated tests are service/API-level with temp SQLite; no desktop UI automation, real printer validation, backup/restore drill, Windows installer test, backup encryption or genuine non-loopback HTTP rejection test was run. Desktop changes in this pass are build/catalog verified only.
- **Expected behavior:** Release acceptance must include target-hardware UI smoke/automation, printer output, backup restore, installer and network boundary checks.
- **Recommended correction:** Execute recorded manual acceptance checklist before production; add UI automation where feasible; implement backup/print features first.
- **Corrected/tested status:** Open release item; see `docs/TESTING.md`, `docs/KNOWN_ISSUES.md`, roadmap.

### O-08 [Medium] Deferred workflows remain unimplemented by design
- **Severity:** Medium (scope gap, not regression).
- **Affected file/module:** Inventory transfers, batch/expiry, supplier refunds on purchase returns, payment/expense reversals, backups, cloud sync.
- **Observed behavior:** Schema exists for transfers/batches/refunds/reversals/backups/sync, but API/UI/post services are absent; batch/expiry lines are explicitly rejected; purchase returns post supplier credit only.
- **Expected behavior:** Each workflow must remain clearly documented as deferred until implemented transactionally with tests and permissions.
- **Recommended correction:** Sequence per roadmap; implement one workflow at a time with accounting invariants, permissions, rollback and additive migrations only if needed.
- **Corrected/tested status:** Open/deferred; documented in requirements/implementation status/roadmap.

### O-09 [Low/Medium] Cashier quantitative limits and broad audit detail remain incomplete
- **Severity:** Low/Medium (policy/audit defense-in-depth).
- **Affected file/module:** Permission configuration, posting services, `AuditLogs` writers.
- **Observed behavior:** Overrides are yes/no permission grants/denials; no maximum discount percentage/amount caps or negative-stock authorization; before/after master-data audit JSON and complete correlation coverage are not universal.
- **Expected behavior:** Documented sensitive thresholds and complete audit trail for configured high-risk actions.
- **Recommended correction:** Add configurable store/user limits enforced in services and broaden audit payloads/tests as requirements mature.
- **Corrected/tested status:** Open/deferred; documented in `docs/KNOWN_ISSUES.md`.

### O-10 [Low] Held-bill resume uses current product pricing at checkout
- **Severity:** Low (business policy/UI consistency).
- **Affected file/module:** `PosViewModel` held resume, `SalesService` price resolution.
- **Observed behavior:** Held bills store line price snapshots, but resumed checkout resolves current prices/tax at completion, so totals can change if prices change between hold and resume.
- **Expected behavior:** Policy should document and enforce whether held bills honor stored prices or recalculate at current prices, with UI showing updated totals consistently.
- **Recommended correction:** Confirm policy; if snapshot pricing is required, carry stored unit price into checkout with appropriate price-override handling; otherwise update held-list totals/UX messaging and add test.
- **Corrected/tested status:** Open policy note; held lifecycle tests pass for unchanged prices; documented in `docs/KNOWN_ISSUES.md`.

## 4. Business scenario coverage

`tests/KiryanaPOS.IntegrationTests/BusinessScenarioTests.cs` covers the 16 supplied scenarios (purchase cartons/bottles, kg/grams, fractional kg, weighted average, credit sale, partial customer payment, customer advance, supplier credit purchase, partial supplier payment, sale return, multi-tender cash sale, expense/drawer check, insufficient stock rollback, duplicate invoice rejection, simulated failed posting rollback, concurrent transactions) plus supplier purchase-return and regression cases. `FeatureWorkflowTests.cs` adds purchase-return variance/duplicate-line rollback, held lifecycle, inactive barcode; `SecurityWorkflowTests.cs` covers HTTP auth/permissions and API workflows; unit tests cover math/costing/calculators/localization.

## 5. Audit conclusion and approval gate

The current local single-PC working tree is **build- and test-verified** at 32 unit + 50 integration passing with 0 build warnings/errors. The critical build break, setup-owner loopback misplacement, duplicate-line purchase-return overdraw, inactive barcode lookup and localization/documentation regressions identified in this audit cycle are corrected and covered. Outstanding high-risk items are the credit-sale cash-refund policy (O-01), unimplemented LAN/TLS controls (O-02), and missing idempotency middleware (O-03). No new major implementation phase, LAN exposure, backup/printing rollout or payment/expense reversal work should begin without product-owner approval of the roadmap and resolution of O-01 policy.
