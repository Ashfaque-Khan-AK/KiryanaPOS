# KiryanaPOS Known Issues

**Status date:** 2026-12-30  
**Baseline:** Release build passes with no warnings or errors; **36 unit + 54 integration = 90 tests** pass (see `docs/TEST_RESULTS.md`). A refreshed Release portable Windows package is published.
**Boundary:** These are known open findings after the current audit fixes. Items marked policy/deferred are not regressions and were deliberately not silently redesigned.

Each finding includes severity, affected file/module, observed behavior, expected behavior, recommended correction, and corrected/tested status.

## High priority

### H-1 [High] Capped customer refund edge cases need broader coverage
- **Severity:** High (financial correctness/business policy).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/SalesService.cs` (`CreateSaleReturnAsync`), `src/KiryanaPOS.Desktop/ViewModels/SalesViewModel.cs` return flow, `docs/BUSINESS_RULES.md` section 7/19, ADR-035.
- **Observed behavior:** External refunds are capped to original tendered/advance value after earlier refunds; any return value above that cap becomes customer credit. The return UI explains the cap, and credit-sale cap/customer-credit posting now has regression coverage. Partial-payment, advance and prior-return combinations still need coverage.
- **Expected behavior:** The implemented rule should be visible before the operator confirms a return and covered for credit, partial-payment and advance cases.
- **Recommended correction:** Add targeted regression cases for partial payment, advance and earlier returns; keep operator messaging and business rules aligned.
- **Corrected/tested status:** **Partially verified.** Main credit-sale cap and customer-credit accounting pass integration coverage. Documented in `docs/AUDIT_REPORT.md` O-01 and `docs/BUSINESS_RULES.md`.

### H-2 [High] LAN exposure is not secure or supported
- **Severity:** High if API is exposed beyond loopback.
- **Affected file/module:** `src/KiryanaPOS.Api/Program.cs`, launch/appsettings binding, deployment/security docs.
- **Observed behavior:** API is intentionally bound to `http://127.0.0.1:5187`; there is no TLS termination/trust, device enrollment/trust, network rate limiting, multi-terminal deployment hardening or genuine non-loopback network integration test. Owner setup loopback guard is corrected in code, but local-only rejection has only service/loopback-path verification, not a real second-host/network test.
- **Expected behavior:** Secure LAN mode requires TLS, device trust/enrollment, rate limiting/firewall guidance, non-loopback setup rejection tests and multi-terminal acceptance on target Windows hardware.
- **Recommended correction:** Keep loopback-only until a dedicated LAN milestone is approved; then implement and test transport/device security before changing binding.
- **Corrected/tested status:** **Open/deferred.** Loopback-only boundary preserved and documented.

### H-3 [High] Idempotency expiry behavior needs extra coverage
- **Severity:** High (duplicate financial documents on retry/timeout).
- **Affected file/module:** API middleware/endpoints, `IdempotencyKeys` table, posting services.
- **Observed behavior:** `Idempotency-Key` middleware is active for authenticated API mutations. Tests cover replay, changed-body conflict, concurrent same-key calls and persistence across server restart. Expiry and explicit in-progress collision behavior remain untested.
- **Expected behavior:** Repeated request with the same key and request hash returns the stored response without re-posting; same key with a different hash returns conflict; in-progress/expired keys behave per documented rules.
- **Recommended correction:** Add expiry and in-progress collision tests before external deployment.
- **Corrected/tested status:** **Partially verified.** Replay, body mismatch, concurrency and restart persistence are covered by HTTP integration tests.

## Medium priority

### M-1 [Medium] Top-product discounted multi-item allocation needs broader regression coverage
- **Severity:** Medium (reporting accuracy).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/ReportService.cs` (`GetTopProductsAsync`), sale/return item models/schema.
- **Observed behavior:** Top-product revenue uses stored `NetRevenuePaisa`, including the allocated invoice-discount share; return lines also store their allocated share. A discounted single-product sale with a partial return now reconciles to the report, but multi-product discount remainder allocation and full-return cases still need coverage.
- **Expected behavior:** Product-level revenue reconciles to net invoice revenue including allocated invoice discounts, with return reversals consistent with the sale allocation.
- **Recommended correction:** Add multi-product and full-return reconciliation cases.
- **Corrected/tested status:** **Partially verified.** Single-product discounted partial return regression passes.

### M-2 [Medium] SQLite contention/retry hardening is not verified for LAN scale
- **Severity:** Medium (reliability/performance under concurrency).
- **Affected file/module:** `SqliteTransactionManager`, SQLite connection setup (`Default Timeout=15`), acceptance tests.
- **Observed behavior:** Single-host posting uses short `BEGIN IMMEDIATE` transactions and connection timeout; there is no configurable bounded retry/backoff with jitter, no busy-time metrics, and no multi-process/LAN stress acceptance test. SQLite remains single-host file access only.
- **Expected behavior:** Transient busy/locked conditions are retried with bounded jitter/backoff and verified under representative concurrent terminal load, or the deployment remains single-terminal.
- **Recommended correction:** Add bounded retry/backoff around immediate transactions for transient busy errors, record/log retries, and add stress/acceptance tests; evaluate PostgreSQL only for larger deployments as planned.
- **Corrected/tested status:** **Open/deferred.** Single-process rollback/concurrency tests pass; LAN stress validation pending.

### M-3 [Medium] Database triggers do not mirror every application-level invariant
- **Severity:** Medium (defense-in-depth residual risk).
- **Affected file/module:** Migrations/triggers, `SalesService`, `PurchasingService`, journal/stock posting services.
- **Observed behavior:** SQLite triggers enforce append-only ledger/item immutability, header delete bans and local check constraints, but do not enforce cumulative return limits, journal-line sum equals journal header totals, stock balance recomputation or every header economic combination. Those invariants rely on transactional application services and tests.
- **Expected behavior:** Posting services remain the only write path; stronger database checks would add direct-SQL protection if required for compliance/operations.
- **Recommended correction:** Keep posted documents immutable in services; in a future additive migration add triggers for header economic immutability and journal/stock consistency where SQLite can express them, with regression tests.
- **Corrected/tested status:** **Open/accepted residual risk.** Service-level invariants covered by passing integration tests; documented in `docs/DATABASE_GAP_ANALYSIS.md` DB-02.

### M-4 [Medium] Release verification gaps for UI, printing, backup/restore, installer and network boundary
- **Severity:** Medium (release readiness).
- **Affected file/module:** Desktop UI automation/manual smoke, receipt printing/templates, backup/restore service, Windows installer, non-loopback network tests.
- **Observed behavior:** Automated tests are mainly service/API/SQLite integration tests. Report CSV export and receipt HTML printing are implemented and Release-build verified, but not manually smoke-tested. Physical printer output, backup/restore drills, scheduled backups, installer behavior, non-loopback HTTP rejection and two-terminal acceptance remain unverified.
- **Expected behavior:** Before production release, execute and record target-hardware UI smoke/automation, printer output, backup/restore, installer and network-boundary tests.
- **Recommended correction:** Use the manual acceptance checklist in `docs/TESTING.md`/`docs/DEPLOYMENT.md`; add UI automation where feasible; verify printed output on supported printers and run backup restore drills before release.
- **Corrected/tested status:** **Open release verification item.**

### M-5 [Medium] Deferred workflows and schema areas are not implemented
- **Severity:** Medium (scope gap).
- **Affected file/module:** Batch/expiry allocation, device registration and cloud sync.
- **Observed behavior:** Schema tables exist for `ProductBatches`, `Sync*`, `DeviceRegistrations`, `ReceiptTemplates` and `PrintJobs`; stock transfer, backup/restore, supplier refunds and financial reversal workflows exist. Batch/expiry-tracked product operations remain rejected with `batch_tracking_not_supported`. Device registration and cloud sync remain deferred.
- **Expected behavior:** Each capability must remain explicitly documented as deferred until implemented transactionally, permission-checked, tested and documented.
- **Recommended correction:** Sequence per `docs/UPDATED_ROADMAP.md`; implement one workflow at a time with journals/movements/ledgers, rollback, permissions, tests and additive migrations only if needed.
- **Corrected/tested status:** **Open/deferred by design.** Documented in requirements, implementation status and audit report O-08.

### M-6 [Medium] Negative-stock limits and complete audit payloads are absent
- **Severity:** Medium (policy/audit defense-in-depth).
- **Affected file/module:** Permission/role configuration, posting services, `AuditLogs` writes.
- **Observed behavior:** Owner-configurable per-cashier maximum discount percentages are enforced. Negative-stock authorization limits and comprehensive before/after JSON/correlation audit records for every master-data change are still absent.
- **Expected behavior:** Sensitive thresholds and high-risk actions have documented enforcement and sufficient audit detail.
- **Recommended correction:** Decide whether negative stock should ever be authorized; if so, add a documented policy with service/database enforcement and regression tests. Expand audit payload/correlation coverage.
- **Corrected/tested status:** **Partially implemented.** Cashier discount cap is stored per user and enforced in sales and held-bill posting. Negative-stock authorization is not offered; insufficient stock is rejected.

### M-7 [Medium] Correction workflows exist; edge-case audit coverage remains
- **Severity:** Medium (correction workflow gap).
- **Affected file/module:** Party payment/expense services and APIs, purchase-return reversal, audit reversal links.
- **Observed behavior:** Full sale reversal, customer/supplier payment reversal, expense reversal and purchase-return reversal are implemented as linked correction workflows. Remaining edge cases and broader audit links need continued review.
- **Expected behavior:** Every posted financial document has a documented, permission-controlled correction/reversal path with linked mirror entries and uniqueness constraints.
- **Recommended correction:** Design and implement reversal endpoints/services with `ReversalOfId`/uniqueness, mirror journal/ledger/cash/movement rows and integration tests; update permissions/business rules.
- **Corrected/tested status:** **Open verification gap.** Workflows are present; expand edge-case and replay coverage.

## Low priority / policy notes

### L-1 [Low] Held-bill captured-price policy needs edge validation
- **Severity:** Low (business policy/UI consistency).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/SalesService.cs` held completion, `PosViewModel` resume/checkout.
- **Observed behavior:** Held-sale completion reconstructs line prices and discount from the held snapshot; an integration test changes catalog price after resume and confirms checkout retains the captured sale price.
- **Expected behavior:** Chosen policy must be explicit: either honor stored price snapshot or recalculate and clearly show updated totals.
- **Recommended correction:** Keep snapshot policy explicit and cover changes to tax, unit conversion and discounts in additional edge tests.
- **Corrected/tested status:** **Implemented and price-change tested.** Documented in audit O-10 and ADR-037.

### L-2 [Low] Localized entity names/fonts and device attribution are incomplete
- **Severity:** Low (localization/device feature completeness).
- **Affected file/module:** `ProductTranslations`/`LocalizedResources` usage, bundled Urdu/Sindhi fonts, `DeviceRegistrations`/device fields.
- **Observed behavior:** UI labels/messages are localized across 552 keys, but product/category/payment-method names are stored display names not translated through translation tables; system font fallback is used for Urdu/Sindhi shaping; device registration/attribution is not implemented, so device columns remain default/unset.
- **Expected behavior:** Entity translation, bundled fonts for consistent shaping and device enrollment are completed where required for production localization/audit.
- **Recommended correction:** Add translation management/workflow, bundle/test fonts, and implement device registration/attribution in a later milestone; add localization acceptance tests on target machines.
- **Corrected/tested status:** **Open/deferred.** Documented in decisions/requirements; no schema change made.



