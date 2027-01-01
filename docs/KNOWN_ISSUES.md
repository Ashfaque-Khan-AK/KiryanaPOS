# KiryanaPOS Known Issues

**Status date:** 2027-01-01  
**Baseline:** Release build passes with 0 warnings and 0 errors; **40 unit + 71 integration = 111 tests** pass (see `docs/TEST_RESULTS.md`).
**Boundary:** These are the remaining open findings. Items marked deferred are policy/scope limits, not silently redesigned behavior. Each finding records severity, affected module/file, observed vs expected behavior, correction, and corrected/tested status.

## High priority

### H-1 [High] LAN exposure is not secure or supported
- **Severity:** High if the API is exposed beyond loopback.
- **Affected file/module:** `src/KiryanaPOS.Api/Program.cs`, `appsettings.json`, launch/deployment/security docs.
- **Observed behavior:** The API is intentionally bound to `http://127.0.0.1:5187`; startup rejects non-loopback configured `Urls`, and runtime requests from non-loopback remote addresses receive `403 loopback_only`. TLS termination/trust, trusted device enforcement at the transport layer, network rate limiting, firewall guidance and genuine two-machine multi-terminal acceptance are absent.
- **Expected behavior:** Secure LAN mode requires TLS, device trust/enrollment, authenticated multi-terminal rate limiting, setup-owner rejection on non-loopback networks and acceptance testing on target Windows hardware.
- **Recommended correction:** Keep loopback-only until a dedicated LAN milestone is approved; implement and test transport/device security before changing binding.
- **Corrected/tested status:** **Open/deferred by policy.** Loopback-only guards and local-only setup are implemented; no LAN exposure is approved and no real non-loopback network acceptance has been run.

## Medium priority

### M-1 [Medium] Remaining schema/workflow areas are deferred
- **Severity:** Medium (scope gap).
- **Affected file/module:** `ProductImages`, `ProductTranslations`, `LocalizedResources`, `SyncQueue`, `SyncHistories`, `SyncConflicts`; transfer cancellation/return; UI workflow integrations.
- **Observed behavior:** Batch/expiry/FEFO tracking, negotiated purchase-return credits, durable receipt templates/print jobs, device registration, in-app notification logs, scheduled/encrypted backup and stock/slow-moving/expiry reports are implemented and tested. Product image management, product/resource translation administration, in-transit transfer cancellation/return, cloud sync and bundled fonts remain deferred.
- **Expected behavior:** Each deferred capability must stay clearly documented as deferred until implemented transactionally with permissions, tests and additive migrations only if needed.
- **Recommended correction:** Sequence per `docs/UPDATED_ROADMAP.md`; implement one workflow at a time with journals/movements/ledgers, rollback, permissions and tests.
- **Corrected/tested status:** **Partially resolved; remaining scope deferred by explicit decision.** Documented in requirements, implementation status and audit report.

### M-2 [Medium] SQLite multi-terminal contention is not verified at LAN scale
- **Severity:** Medium (reliability/performance under concurrency).
- **Affected file/module:** `SqliteTransactionManager`, SQLite connection setup (`Default Timeout=15`), acceptance tests.
- **Observed behavior:** `BeginImmediateAsync` retries transient SQLite busy/locked errors up to 5 attempts with exponential backoff, and an integration test holds an external write lock to verify retry. Busy metrics/jitter, multi-process contention and multi-terminal LAN stress acceptance are still absent. SQLite remains single-host file access only.
- **Expected behavior:** Transient busy/locked conditions are retried with bounded policy and verified under representative concurrent terminal load, or deployment remains single-terminal.
- **Recommended correction:** Add retry logging/metrics and target-hardware multi-terminal stress tests before LAN deployment; evaluate PostgreSQL only for larger deployments.
- **Corrected/tested status:** **Partially verified.** Bounded retry and busy-lock integration test pass; LAN stress validation pending.

### M-3 [Medium] Database triggers do not mirror every application-level invariant
- **Severity:** Medium (defense-in-depth residual risk).
- **Affected file/module:** Migrations/triggers, `SalesService`, `PurchasingService`, inventory/accounting posting services.
- **Observed behavior:** SQLite triggers enforce append-only ledger/item immutability, header delete bans and local check constraints, but do not enforce cumulative return limits, journal-line sum equals header totals, stock balance recomputation or every header economic combination. Those invariants rely on transactional application services and integration tests.
- **Expected behavior:** Posting services remain the only write path; stronger database checks would add direct-SQL protection if required for compliance.
- **Recommended correction:** Keep posted documents immutable in services; in a future additive migration add triggers for header economic immutability and journal/stock consistency where SQLite can express them, with regression tests.
- **Corrected/tested status:** **Open/accepted residual risk.** Service-level invariants are covered by passing integration tests.

### M-4 [Medium] Release verification gaps for GUI, printing, deployment and hardware
- **Severity:** Medium (release readiness).
- **Affected file/module:** Desktop UI automation/manual smoke, physical printer/spooler output, Windows installer/service startup, target-hardware restore drills, non-loopback network acceptance.
- **Observed behavior:** Automated coverage includes service/API/SQLite integration, including scheduled encrypted backup/restore, durable print jobs, batch workflows, reports and device/notification services plus desktop build/localization parity. Fresh manual GUI interaction smoke on target Windows hardware, physical receipt/A4 printer output, installer/service behavior, target-hardware restore drills and genuine non-loopback network acceptance have not been recorded in this environment.
- **Expected behavior:** Before production release, execute and record target-hardware UI smoke/automation, printer output, backup/restore drills, installer and network-boundary tests.
- **Recommended correction:** Use the manual acceptance checklist in `docs/TESTING.md`/`docs/DEPLOYMENT.md`; add UI automation where feasible; verify printed output on supported printers and run target-hardware restore drills.
- **Corrected/tested status:** **Partially verified.** Automated service/API, backup encryption/scheduling, durable print rendering and localization parity pass; physical/manual environment items remain open.

### M-5 [Medium] Negative-stock policy limits and complete audit payloads are absent
- **Severity:** Medium (policy/audit defense-in-depth).
- **Affected file/module:** Permission/role configuration, posting services, `AuditLogs` writes.
- **Observed behavior:** Owner-configurable per-cashier maximum discount percentages are enforced for sales and held-bill completion. Negative-stock authorization limits and comprehensive before/after JSON/correlation audit records for every master-data change are still absent. Device/template/print/notification/backup/batch workflows now append audit entries.
- **Expected behavior:** Sensitive thresholds and high-risk actions have documented enforcement and sufficient audit detail.
- **Recommended correction:** Decide whether negative stock should ever be authorized; if so, add policy/service/database enforcement and tests. Expand audit payload/correlation coverage.
- **Corrected/tested status:** **Partially implemented.** Cashier discount cap is stored per user and enforced with tests; negative-stock authorization is not offered (insufficient stock is rejected); audit coverage expanded for new workflows but not uniform before/after payloads.

## Low priority / policy notes

### L-1 [Low] Localized entity names, override resources and bundled fonts remain incomplete
- **Severity:** Low (localization feature completeness).
- **Affected file/module:** `ProductTranslations`/`LocalizedResources` usage, bundled Urdu/Sindhi fonts.
- **Observed behavior:** UI labels/messages are localized across 593 keys with parity checks, and device registration/attribution is implemented for print jobs/settings. Product/category/payment-method names are stored display names not translated through translation tables, store-defined `LocalizedResources` overrides have no administration workflow, and system font fallback is used for Urdu/Sindhi shaping.
- **Expected behavior:** Entity translation/override administration and bundled fonts for consistent shaping are completed where required for production localization.
- **Recommended correction:** Add translation/override management, bundle/test fonts and add localization acceptance tests on target machines in a later milestone; no schema change required for current UI.
- **Corrected/tested status:** **Open/deferred.** Documented in decisions/requirements; device attribution portion resolved.

### L-2 [Low] Remaining transfer/sync and policy workflow extensions
- **Severity:** Low (scope extensions / policy decisions).
- **Affected file/module:** `InventoryService` transfer workflows, `Sync*` tables, product image files, tax/accounting policy configuration.
- **Observed behavior:** Inter-branch transfers support create/dispatch/receive but not in-transit cancellation, partial receipt or return-to-source. Cloud sync is not implemented and `Sync*` tables are dormant. Product images, wholesale/minimum/purchase-reference price management, final tax model, chart-of-accounts/variance sign-off and per-branch credit-limit policy remain deferred/open decisions.
- **Expected behavior:** Extensions are added only under approved business policy with additive schema changes (if any), transaction/accounting rules, permissions and tests.
- **Recommended correction:** Approve policy decisions first, then implement per `docs/UPDATED_ROADMAP.md`; keep current loopback-only single-PC boundary meanwhile.
- **Corrected/tested status:** **Open/deferred by policy/scope.** Desktop retry/idempotency and new inventory/reporting workflows are complete.
