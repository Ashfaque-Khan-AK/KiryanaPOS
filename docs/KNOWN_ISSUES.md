# KiryanaPOS Known Issues

**Status date:** 2027-01-01  
**Baseline:** Release build passes with 0 warnings and 0 errors; **43 unit + 89 integration = 132 tests** pass (see `docs/TEST_RESULTS.md`).
**Boundary:** These are the remaining open findings. Items marked deferred are policy/scope limits, not silently redesigned behavior. Each finding records severity, affected module/file, observed vs expected behavior, correction, and corrected/tested status.

**Resolved in the current pass (not open):** `docs/AUDIT_REPORT.md` R-25 records the blank Users & permissions desktop page and Owner deactivation exposure finding with severity, affected files, observed vs expected behavior, correction and corrected/tested status. The explicit `--seed-demo` fixture and its idempotency/rollover coverage are documented in `README.md`, `IMPLEMENTATION_STATUS.md` and `TEST_RESULTS.md`.

## High priority

### H-1 [High] LAN exposure is not secure or supported
- **Severity:** High if the API is exposed beyond loopback.
- **Affected file/module:** `src/KiryanaPOS.Api/Program.cs`, `appsettings.json`, launch/deployment/security docs.
- **Observed behavior:** The API is intentionally bound to `http://127.0.0.1:5187`; startup rejects non-loopback configured `Urls`, and runtime requests from non-loopback remote addresses receive `403 loopback_only`. TLS termination/trust, trusted device enforcement at the transport layer, network rate limiting, firewall guidance and genuine two-machine multi-terminal acceptance are absent.
- **Expected behavior:** Secure LAN mode requires TLS, device trust/enrollment, authenticated multi-terminal rate limiting, setup-owner rejection on non-loopback networks and acceptance testing on target Windows hardware.
- **Recommended correction:** Keep loopback-only until a dedicated LAN milestone is approved; implement and test transport/device security before changing binding.
- **Corrected/tested status:** **Open/deferred by policy.** Loopback-only guards and local-only setup are implemented; no LAN exposure is approved and no real non-loopback network acceptance has been run.

## Medium priority

### M-1 [Medium] Cloud sync and PostgreSQL remain deferred
- **Severity:** Medium (scope gap for multi-store/cloud).
- **Affected file/module:** `SyncQueue`, `SyncHistories`, `SyncConflicts`; future PostgreSQL/sync services.
- **Observed behavior:** The deferred single-PC software batch is implemented and tested: category/payment-method translations via `LocalizedResources`, automated low-stock/expense Owner notifications, per-sale/held-bill device linkage and validated request device attribution, optional backdated sales/expenses restricted to an existing open fiscal period, printable customer/supplier statements and detailed end-of-day reports, finance account/fiscal-period administration, and 15 additive consistency triggers. Cloud sync (`Sync*` tables dormant) and PostgreSQL/conflict handling remain deferred by explicit policy/scope.
- **Expected behavior:** Deferred cloud/sync capabilities stay clearly marked until separately approved and implemented with conflict policy, transactional guarantees and tests; current single-PC workflows use the documented approved demo defaults.
- **Recommended correction:** Continue per `docs/UPDATED_ROADMAP.md` only after explicit cloud/LAN approval; keep single-PC loopback for the demonstration.
- **Corrected/tested status:** **Deferred by explicit decision; local deferred workflows resolved and tested.** Implemented closure workflows are documented in requirements, implementation status, decisions and audit report.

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
- **Observed behavior:** 46 SQLite triggers enforce append-only ledger/item immutability, header delete bans, posted financial-field immutability on Sales/Purchases/SaleReturns/PurchaseReturns/Payments/Expenses/JournalEntries, reversed-state finality (except intentional purchase reopening via purchase-return reversal) and non-negative StockBalances/ProductBatches. Cross-row invariants still not expressible as local triggers—cumulative return limits, journal-line sum equals header totals, stock balance recomputation and batch conservation—remain enforced by transactional application services and integration tests.
- **Expected behavior:** Posting services remain the only write path; stronger database checks would add direct-SQL protection if required for compliance.
- **Recommended correction:** Keep posted documents immutable in services and triggers; consider future additive triggers only for invariants SQLite can express efficiently without breaking reversal flows, with regression tests.
- **Corrected/tested status:** **Partially resolved; accepted residual risk.** Financial immutability/finality/negative-quantity triggers are added and directly tested; service-level cross-row invariants remain covered by passing integration tests.

### M-4 [Medium] Release verification gaps for GUI, printing, deployment and hardware
- **Severity:** Medium (release readiness).
- **Affected file/module:** Desktop UI automation/manual smoke, physical printer/spooler output, bundled Urdu/Sindhi font shaping on target hardware, Windows installer/service startup, target-hardware restore drills, non-loopback network acceptance.
- **Observed behavior:** Automated coverage includes service/API/SQLite integration, including scheduled encrypted backup/restore with product-image media archive, durable print jobs, batch workflows, reports, product/category/payment-method translations, localization overrides, transfer cancellation/partial receipt, automated notifications, backdated postings, finance admin, device attribution, demo-seeder idempotency/accounting/stock checks, and static desktop template/localization regression checks plus desktop build parity. Fresh manual GUI interaction smoke on target Windows hardware (including interactive Owner login to Users & permissions), physical receipt/A4 printer output, manual Urdu/Sindhi font shaping, installer/service behavior, target-hardware restore drills and genuine non-loopback network acceptance have not been recorded in this environment.
- **Expected behavior:** Before production release, execute and record target-hardware UI smoke/automation, printer output, bundled-font shaping, backup/restore drills, installer and network-boundary tests.
- **Recommended correction:** Use the manual acceptance checklist in `docs/DEMO_CHECKLIST.md` (and `docs/TESTING.md`/`docs/DEPLOYMENT.md`); add UI automation where feasible; verify printed output on supported printers and run target-hardware restore drills.
- **Corrected/tested status:** **Partially verified.** Automated service/API, backup encryption/scheduling/media archive restore, durable print rendering, closure workflows and localization parity pass; physical/manual environment items remain open.

### M-5 [Medium] Negative-stock policy limits and complete audit payloads are absent
- **Severity:** Medium (policy/audit defense-in-depth).
- **Affected file/module:** Permission/role configuration, posting services, `AuditLogs` writes.
- **Observed behavior:** Owner-configurable per-cashier maximum discount percentages are enforced for sales and held-bill completion. The approved demo policy does not permit negative stock (application checks and 2 new DB triggers reject it). Correlation/HTTP/IP/device attribution and before/after JSON now cover category, brand, store profile, localization, category/payment-method translation and finance account/period changes, plus posting/notification/device/template/print/backup workflows; some older master-data audit writes still carry only summary details rather than uniform before/after JSON.
- **Expected behavior:** Sensitive thresholds and high-risk actions have documented enforcement and sufficient audit detail.
- **Recommended correction:** Keep negative stock unauthorized unless policy changes; continue expanding uniform before/after payloads for remaining older audit actions in future additive changes.
- **Corrected/tested status:** **Partially implemented.** Cashier discount cap and no-negative-stock are enforced with tests; audit attribution/before-after coverage is expanded and tested for the deferred batch, with residual uniform-payload work remaining for older admin actions.

## Low priority / policy notes

### L-1 [Low] Manual bundled-font shaping acceptance remains open
- **Severity:** Low (target-environment UI/printing acceptance).
- **Affected file/module:** Bundled Urdu/Sindhi fonts (`src/KiryanaPOS.Desktop/Assets/Fonts`), manual Windows GUI/printing checks.
- **Observed behavior:** UI labels/messages are localized across 776 keys with parity checks, product Urdu/Sindhi names are translatable and displayed/searched by active language, category/payment-method names are translated through existing `LocalizedResources` namespaces `CategoryName`/`PaymentMethodName`, store-defined `LocalizedResources` overrides are administrable with override precedence, statements/EOD HTML emit `lang`/`dir`, and OFL Noto Nastaliq Urdu / Noto Naskh Arabic fonts are bundled for Urdu/Sindhi. Automated tests verify API/desktop localization mapping and parity, but manual shaping acceptance of the bundled fonts on target Windows machines/printers is not yet recorded.
- **Expected behavior:** Bundled fonts render correctly for Urdu/Sindhi on target hardware and printed output.
- **Recommended correction:** Complete the manual font/GUI/RTL checklist in `docs/DEMO_CHECKLIST.md` on target Windows hardware/printers; no schema change was needed for entity translations or overrides.
- **Corrected/tested status:** **Software implemented/tested; manual shaping acceptance open.** Entity translation APIs/UI/bootstrap mapping and font resources are implemented with automated tests; physical rendering acceptance remains target-hardware work.

### L-2 [Low] Remaining cloud and production-policy extensions
- **Severity:** Low (scope extensions / production policy decisions).
- **Affected file/module:** `Sync*` tables, cloud/PostgreSQL architecture, production tax/accounting policy.
- **Observed behavior:** The deferred single-PC software batch is now implemented and tested (translations, notifications, device links, backdating policy, statements/EOD, finance admin, consistency triggers) under approved demo defaults. Cloud sync/PostgreSQL is not implemented and `Sync*` tables are dormant; final production tax model, chart-of-accounts/variance sign-off, per-branch credit-limit policy and secure LAN mode remain open/deferred decisions beyond the approved demo defaults.
- **Expected behavior:** Extensions are added only under approved business policy with additive schema changes (if any), transaction/accounting rules, permissions and tests.
- **Recommended correction:** Approve production/cloud/LAN policy decisions first, then implement per `docs/UPDATED_ROADMAP.md`; keep the current loopback-only single-PC boundary meanwhile.
- **Corrected/tested status:** **Single-PC software deferred batch resolved; cloud/LAN/production sign-off deferred by policy/scope.** All implemented workflows are verified by automated Release tests; remaining environment/manual items are tracked in M-4/L-1.
