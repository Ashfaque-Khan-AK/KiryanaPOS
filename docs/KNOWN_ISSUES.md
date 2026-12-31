# KiryanaPOS Known Issues

**Status date:** 2026-12-31  
**Baseline:** Release build passes with 0 warnings and 0 errors; **36 unit + 64 integration = 100 tests** pass (see `docs/TEST_RESULTS.md`).
**Boundary:** These are the remaining open findings. Items marked deferred are policy/scope limits, not silently redesigned behavior. Each finding records severity, affected module/file, observed vs expected behavior, correction, and corrected/tested status.

## High priority

### H-1 [High] LAN exposure is not secure or supported
- **Severity:** High if the API is exposed beyond loopback.
- **Affected file/module:** `src/KiryanaPOS.Api/Program.cs`, launch/appsettings binding, deployment/security docs.
- **Observed behavior:** The API is intentionally bound to `http://127.0.0.1:5187`; TLS termination/trust, device enrollment/trust, network rate limiting, firewall guidance, a genuine non-loopback rejection test and multi-terminal acceptance are absent.
- **Expected behavior:** Secure LAN mode requires TLS, device trust/enrollment, authenticated multi-terminal rate limiting, setup-owner rejection on non-loopback networks and acceptance testing on target Windows hardware.
- **Recommended correction:** Keep loopback-only until a dedicated LAN milestone is approved; implement and test transport/device security before changing binding.
- **Corrected/tested status:** **Open/deferred.** Loopback-only boundary preserved and documented; no LAN exposure is approved.

## Medium priority

### M-1 [Medium] Batch/expiry allocation and remaining schema areas are deferred
- **Severity:** Medium (scope gap).
- **Affected file/module:** Inventory/purchasing/sales services, `ProductBatches`, `DeviceRegistrations`, `NotificationLogs`, `ReceiptTemplates`, `PrintJobs`, `Sync*` tables.
- **Observed behavior:** Purchase returns, adjustments/counts, inter-branch transfers, supplier refunds, payment/expense/purchase-return reversals, backups/restores and idempotency are implemented. Batch/expiry tracking is still rejected with `batch_tracking_not_supported` (product save forces untracked), and device enrollment, notification delivery, durable print jobs and cloud sync remain deferred.
- **Expected behavior:** Each deferred capability must stay clearly documented as deferred until implemented transactionally with permissions, tests and additive migrations only if needed.
- **Recommended correction:** Sequence per `docs/UPDATED_ROADMAP.md`; implement one workflow at a time with journals/movements/ledgers, rollback, permissions and tests.
- **Corrected/tested status:** **Open/deferred by design.** Documented in requirements, implementation status and audit report.

### M-2 [Medium] SQLite multi-terminal contention is not verified at LAN scale
- **Severity:** Medium (reliability/performance under concurrency).
- **Affected file/module:** `SqliteTransactionManager`, SQLite connection setup (`Default Timeout=15`), acceptance tests.
- **Observed behavior:** `BeginImmediateAsync` now retries transient SQLite busy/locked errors up to 5 attempts with exponential backoff, and an integration test holds an external write lock to verify retry. Busy metrics/jitter, multi-process contention and multi-terminal LAN stress acceptance are still absent. SQLite remains single-host file access only.
- **Expected behavior:** Transient busy/locked conditions are retried with bounded policy and verified under representative concurrent terminal load, or deployment remains single-terminal.
- **Recommended correction:** Add retry logging/metrics and target-hardware multi-terminal stress tests before LAN deployment; evaluate PostgreSQL only for larger deployments.
- **Corrected/tested status:** **Partially verified.** Bounded retry and busy-lock integration test pass; LAN stress validation pending.

### M-3 [Medium] Database triggers do not mirror every application-level invariant
- **Severity:** Medium (defense-in-depth residual risk).
- **Affected file/module:** Migrations/triggers, `SalesService`, `PurchasingService`, inventory/accounting posting services.
- **Observed behavior:** SQLite triggers enforce append-only ledger/item immutability, header delete bans and local check constraints, but do not enforce cumulative return limits, journal-line sum equals header totals, stock balance recomputation or every header economic combination. Those invariants rely on transactional application services and tests.
- **Expected behavior:** Posting services remain the only write path; stronger database checks would add direct-SQL protection if required for compliance.
- **Recommended correction:** Keep posted documents immutable in services; in a future additive migration add triggers for header economic immutability and journal/stock consistency where SQLite can express them, with regression tests.
- **Corrected/tested status:** **Open/accepted residual risk.** Service-level invariants are covered by passing integration tests.

### M-4 [Medium] Release verification gaps for GUI, printing, deployment and encryption
- **Severity:** Medium (release readiness).
- **Affected file/module:** Desktop UI automation/manual smoke, receipt printing/templates, Windows installer/service startup, scheduled backup/encryption-at-rest, non-loopback network tests.
- **Observed behavior:** Automated coverage includes service/API/SQLite integration, including backup/restore round-trip and desktop build/localization parity. Fresh manual GUI interaction smoke on target Windows hardware (including the new refund, reversal and transfer controls), physical printer output, scheduled backups, backup encryption, installer behavior and non-loopback network acceptance remain unverified.
- **Expected behavior:** Before production release, execute and record target-hardware UI smoke/automation, printer output, backup/restore drills, installer and network-boundary tests.
- **Recommended correction:** Use the manual acceptance checklist in `docs/TESTING.md`/`docs/DEPLOYMENT.md`; add UI automation where feasible; verify printed output on supported printers and run target-hardware restore drills.
- **Corrected/tested status:** **Partially verified.** Automated backup/restore, localization parity and Release build pass; manual/hardware items remain open.

### M-5 [Medium] Negative-stock policy limits and complete audit payloads are absent
- **Severity:** Medium (policy/audit defense-in-depth).
- **Affected file/module:** Permission/role configuration, posting services, `AuditLogs` writes.
- **Observed behavior:** Owner-configurable per-cashier maximum discount percentages are enforced for sales and held-bill completion. Negative-stock authorization limits and comprehensive before/after JSON/correlation audit records for every master-data change are still absent.
- **Expected behavior:** Sensitive thresholds and high-risk actions have documented enforcement and sufficient audit detail.
- **Recommended correction:** Decide whether negative stock should ever be authorized; if so, add policy/service/database enforcement and tests. Expand audit payload/correlation coverage.
- **Corrected/tested status:** **Partially implemented.** Cashier discount cap is stored per user and enforced with tests; negative-stock authorization is not offered (insufficient stock is rejected).

## Low priority / policy notes

### L-1 [Low] Localized entity names, fonts and device attribution remain incomplete
- **Severity:** Low (localization/device feature completeness).
- **Affected file/module:** `ProductTranslations`/`LocalizedResources` usage, bundled Urdu/Sindhi fonts, `DeviceRegistrations`/device columns.
- **Observed behavior:** UI labels/messages are localized across 593 keys with parity checks, but product/category/payment-method names are stored display names not translated through translation tables; system font fallback is used for Urdu/Sindhi shaping; device registration/attribution is not implemented so device columns remain default/unset.
- **Expected behavior:** Entity translation, bundled fonts for consistent shaping and device enrollment are completed where required for production localization/audit.
- **Recommended correction:** Add translation management/workflow, bundle/test fonts and implement device registration/attribution in a later milestone; add localization acceptance tests on target machines.
- **Corrected/tested status:** **Open/deferred.** Documented in decisions/requirements; no schema change made.

### L-2 [Low] Desktop does not yet retry with a stable idempotency key
- **Severity:** Low (retry hardening).
- **Affected file/module:** `src/KiryanaPOS.Desktop/Services/ApiClient.cs`, API `IdempotencyMiddleware`.
- **Observed behavior:** API idempotency middleware is implemented and HTTP-tested. Desktop disables duplicate submission with busy state and sends mutating requests without an `Idempotency-Key` header, so a future automatic transport retry would need to generate and reuse a stable key per command to benefit from replay protection.
- **Expected behavior:** Client transport retries, if added, reuse one idempotency key for all retry attempts of the same command.
- **Recommended correction:** Add per-command key generation/reuse if automatic retry is introduced in the desktop; keep explicit user retries under a new key.
- **Corrected/tested status:** **Open/deferred.** Server-side replay/mismatch/expiry/in-progress/failed/restart coverage passes.
