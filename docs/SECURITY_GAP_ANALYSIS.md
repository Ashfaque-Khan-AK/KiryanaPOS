# KiryanaPOS Security Gap Analysis

**Status date:** 2027-01-01

## 1. Implemented controls (verified)

- **Owner setup:** `/api/auth/setup-status` and `/api/auth/setup-owner`; setup requires at least 12-character password, has no universal default password, is one-time, and is restricted to loopback clients in `SecurityApi`.
- **Password hashing:** ASP.NET Core Identity `PasswordHasher<User>` PBKDF2; plaintext passwords are never stored or logged.
- **Sessions:** random 256-bit opaque bearer token returned once; only SHA-256 hash stored in `UserSessions.RefreshTokenHash`; 12-hour absolute expiry, 30-minute inactivity expiry, 15-minute lockout after five failed logins; logout/password change/reset/deactivation revoke sessions.
- **Authorization:** every business endpoint has authenticated session + explicit permission metadata; Owner bypasses individual checks; Cashier uses role grants plus per-user `UserPermissionOverrides` (override takes precedence). Dynamic sales checks (item/bill discount, price override, credit, hold/resume/void, return/reversal) are rechecked inside transactional services. Reversal/transfer/backup routes enforce dedicated permissions; template/device management requires `settings.manage`, while print jobs and own notification reads use `auth.session`.
- **Data filtering:** cashier sale/hold lists limited to own records unless `sales.view.all`; cashier sale detail/list omits cost data unless `inventory.cost.view`; bootstrap/products omit purchase costs/sensitive data for cashiers. Notification list/mark-read queries are scoped to the caller's username.
- **Audit:** security and business actions append `AuditLogs` entries with actor where available; secrets/tokens/password hashes excluded from payloads. Backup restore writes `backup.restore`; new device, notification, template, print-job and backup retention actions append audit entries.
- **Transport boundary:** API defaults to `http://127.0.0.1:5187`; startup rejects non-loopback configured URLs; middleware returns `403 loopback_only` for non-loopback remote IPs; desktop never opens SQLite directly; initial setup local-only.
- **Idempotency and contention:** authenticated mutating `/api` requests support `Idempotency-Key` replay protection; `SqliteTransactionManager` retries transient busy/locked errors with bounded backoff; desktop `ApiClient` reuses a stable key per logical command across transport retries and uses a new key for explicit retries.
- **Backup/printing/system controls:** optional AES-256-GCM backup encryption with key-required restore, pre-restore protection, retention pruning; durable receipt templates/jobs with validated status transitions; device registration/revocation with active fingerprint conflict rejection; durable in-app notification logs with unsupported external channels rejected.
- **Verified tests:** `SecurityWorkflowTests` (7 tests) exercises Owner setup/login/logout, failed-login lockout, account deactivation, permission enforcement, cashier creation/permission override, cashier discount ceiling, HTTP idempotency replay/mismatch/concurrency/restart/expiry/in-progress/failed collision and authenticated workflow endpoint exposure. `SystemManagementTests` (2), `BackupEncryptionAndPrintTests` (2), `ApiClientTests` (4) and service/workflow tests cover new controls. Total Release suite: **40 unit + 71 integration = 111 tests**.

## 2. Findings

### SEC-01 [Resolved, High] Loopback-only guard was attached to cashier creation instead of Owner setup
- **Severity:** High (initial Owner account takeover if API were reachable non-loopback).
- **Affected file/module:** `src/KiryanaPOS.Api/SecurityApi.cs` (`CreateCashierAsync`, `/api/auth/setup-owner`).
- **Observed behavior:** A loopback restriction existed on creating a cashier, while `/api/auth/setup-owner` lacked the intended local-only check.
- **Expected behavior:** Initial Owner setup must be accepted only from loopback; cashier management is governed by `users.manage` permission regardless of transport.
- **Recommended correction:** Move loopback check to `/api/auth/setup-owner`, keep cashier creation permission-protected, and add null-safe credential handling.
- **Corrected/tested status:** Corrected in `SecurityApi.cs`; `SecurityWorkflowTests` passes setup/login/permission flows. API startup URL guard and remote-IP middleware now also enforce loopback; genuine two-machine network rejection test remains a release verification item (see SEC-04).

### SEC-02 [Resolved, Low] Null credential fields could cause server error instead of validation/auth failure
- **Severity:** Low (availability/error-handling).
- **Affected file/module:** `src/KiryanaPOS.Api/SecurityApi.cs` login/password-change handlers.
- **Observed behavior:** Missing/null JSON fields could trigger null-reference paths instead of a stable 400/401 ProblemDetails response.
- **Expected behavior:** Bad credentials/requests return localized-mappable ProblemDetails codes and never leak stack traces.
- **Recommended correction:** Use nullable request handling and validate missing inputs before hashing/session operations.
- **Corrected/tested status:** Corrected; Release build and HTTP security tests pass.

### SEC-03 [Resolved, Medium] Cashier default permission documentation omitted `sales.hold`
- **Severity:** Medium (documentation/authorization expectation mismatch).
- **Affected file/module:** Seeder `CashierDefaultPermissions`, `docs/PERMISSIONS.md`.
- **Observed behavior:** Cashier role is seeded with `sales.hold`, but permissions documentation listed grants without it.
- **Expected behavior:** Documented defaults match seeded permissions used by API/UI.
- **Recommended correction:** Update permissions documentation and clarify which sensitive workflows remain Owner-only by default.
- **Corrected/tested status:** Corrected in docs; code unchanged; build/tests pass.

### SEC-04 [Open, High] LAN exposure controls are not implemented
- **Severity:** High (if API is exposed beyond loopback).
- **Affected file/module:** `src/KiryanaPOS.Api/Program.cs`, `appsettings.json`, deployment/security docs.
- **Observed behavior:** API is loopback-only; startup rejects non-loopback configured URLs and runtime middleware rejects non-loopback remote IPs with `403 loopback_only`. TLS certificate/trust, network device-enrollment enforcement, rate limiting and hardened host deployment are absent. A genuine two-machine non-loopback acceptance test cannot be run without a second host/environment.
- **Expected behavior:** Before LAN use, traffic must be TLS-protected, devices enrolled/authenticated, setup/initial admin flows local-only and verified, and rate limiting/firewall guidance tested.
- **Recommended correction:** Keep loopback binding; implement LAN transport/device policy in a future milestone with non-loopback network tests and security review.
- **Corrected/tested status:** Open/deferred; loopback default, startup URL guard, remote-IP rejection path and local-only setup documented. No LAN exposure is approved.

### SEC-05 [Resolved, High] Posting requests lacked idempotency-key handling
- **Severity:** High (duplicate financial documents on retry/timeout).
- **Affected file/module:** API middleware/endpoints, `IdempotencyKeys` table, posting services, desktop `ApiClient`.
- **Observed behavior:** Previously `IdempotencyKeys` schema existed without middleware, so a retry after timeout could duplicate a sale/purchase/return/payment.
- **Expected behavior:** Same idempotency key + same request hash returns stored response; different hash/in-progress/failed keys return conflict; transactional state prevents duplicate side effects; desktop reuses a stable key for retry attempts of one logical command.
- **Recommended correction:** Implement middleware with request hashing, response persistence, 24-hour expiry and integration tests; add desktop key lifecycle and transport-error tests.
- **Corrected/tested status:** Resolved. `IdempotencyMiddleware` and HTTP integration tests cover replay, mismatch, invalid key, concurrent retry, expiry, in-progress/failed collision and restart persistence. Desktop `ApiClient` now sends a stable per-command key, reuses it on transport retry, and `ApiClientTests` covers stable-key retry, timeout mapping, unreachable mapping and GET no-key behavior.

### SEC-06 [Resolved, Medium] Credit-sale cash refund could leave receivable outstanding while paying cash
- **Severity:** Medium/High financial-policy risk (not authentication breach).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/SalesService.cs` (`CreateSaleReturnAsync`), `SalesViewModel` refund flow, `docs/BUSINESS_RULES.md` ADR-035.
- **Observed behavior:** Previously `RefundMethodId` refunded the full return total externally for any identified customer sale, leaving unpaid credit outstanding while cash left the drawer.
- **Expected behavior:** External refunds are capped to collected money (`min(GrandTotal, PaidTotal + AdvanceApplied) - priorRefunds`); any excess becomes customer credit, and walk-in over-cap returns are rejected.
- **Recommended correction:** Implement the cap, ledger/accounting logic, UI explanation and tests for partial-paid and sequential returns.
- **Corrected/tested status:** Resolved. `FeatureWorkflowTests.Credit_sale_return_caps_external_refund_and_posts_remainder_to_customer_credit` and `ReversalTransferAndBackupTests.Sequential_partial_returns_on_a_partially_paid_credit_sale_cap_refunds_and_credit_the_remainder` pass.

### SEC-07 [Partially corrected, Medium] Negative-stock limits and audit coverage gaps remain
- **Severity:** Medium (policy/defense-in-depth).
- **Affected file/module:** Permissions/role configuration, posting services, `AuditLogs` writes.
- **Observed behavior:** Owner-configurable per-cashier discount ceilings (0–100%) are stored and enforced in sale and held-bill posting. Negative-stock authorization is unavailable; broad before/after audit JSON and correlation coverage for every master mutation is incomplete. Backup encryption is now implemented; PIN/MFA remains absent.
- **Expected behavior:** Sensitive thresholds and comprehensive auditable changes are enforced per security requirements.
- **Recommended correction:** Keep negative stock rejected unless the Owner approves a business policy; expand audit payload/correlation tests and evaluate PIN/MFA only if required for target deployment.
- **Corrected/tested status:** Partially implemented. Cashier ceiling API, desktop setting, migration and posting tests are complete; backup encryption, device registration and new workflow audits are complete; before/after audit, negative-stock and authentication additions remain deferred.

### SEC-08 [Open, Low] Network/platform hardening test coverage is incomplete
- **Severity:** Low/Medium (verification gap).
- **Affected file/module:** Test project, deployment scripts/docs.
- **Observed behavior:** Automated tests use TestServer/local host; no penetration test, no multi-terminal LAN test, no installer/service hardening verification, and local machine access remains trusted. Desktop changes were build/catalog verified, not GUI-automation tested.
- **Expected behavior:** Release acceptance includes non-loopback network rejection on a second host, UI smoke/automation, installer and target-hardware backup/restore checks.
- **Recommended correction:** Execute manual/automated release checklist in `docs/TESTING.md`/`docs/DEPLOYMENT.md` on target Windows hardware before production.
- **Corrected/tested status:** Open release verification item; documented in `docs/KNOWN_ISSUES.md` and `docs/UPDATED_ROADMAP.md`.
