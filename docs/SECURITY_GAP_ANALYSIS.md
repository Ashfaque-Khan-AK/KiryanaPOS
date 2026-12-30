# KiryanaPOS Security Gap Analysis

**Status date:** 2026-12-30

## 1. Implemented controls (verified)

- **Owner setup:** `/api/auth/setup-status` and `/api/auth/setup-owner`; setup requires at least 12-character password, has no universal default password, is one-time, and is restricted to loopback clients in `SecurityApi`. The loopback restriction was moved from cashier creation to `/api/auth/setup-owner` in this pass.
- **Password hashing:** ASP.NET Core Identity `PasswordHasher<User>` PBKDF2; plaintext passwords are never stored or logged.
- **Sessions:** random 256-bit opaque bearer token returned once; only SHA-256 hash stored in `UserSessions.RefreshTokenHash`; 12-hour absolute expiry, 30-minute inactivity expiry, 15-minute lockout after five failed logins; logout/password change/reset/deactivation revoke sessions.
- **Authorization:** every business endpoint has authenticated session + explicit permission metadata; Owner bypasses individual checks; Cashier uses role grants plus per-user `UserPermissionOverrides` (override takes precedence). Dynamic sales checks (item/bill discount, price override, credit, hold/resume/void, return/reversal) are rechecked inside transactional services.
- **Data filtering:** cashier sale/hold lists limited to own records unless `sales.view.all`; cashier sale detail/list omits cost data unless `inventory.cost.view`; bootstrap/products omit purchase costs/sensitive data for cashiers.
- **Audit:** security and business actions append `AuditLogs` entries with actor where available; secrets/tokens/password hashes excluded from payloads.
- **Transport boundary:** API defaults to `http://127.0.0.1:5187`; desktop never opens SQLite directly; initial setup local-only.
- **Verified tests:** `SecurityWorkflowTests` exercises Owner setup/login/logout, failed-login lockout, account deactivation, permission enforcement, cashier creation/permission override and HTTP workflows; `BusinessScenarioTests`/`FeatureWorkflowTests` verify service-layer permission checks and stock/accounting invariants. Total Release suite: 32 unit + 50 integration passing.

## 2. Findings

### SEC-01 [Resolved, High] Loopback-only guard was attached to cashier creation instead of Owner setup
- **Severity:** High (initial Owner account takeover if API were reachable non-loopback).
- **Affected file/module:** `src/KiryanaPOS.Api/SecurityApi.cs` (`CreateCashierAsync`, `/api/auth/setup-owner`).
- **Observed behavior:** A loopback restriction existed on creating a cashier, while `/api/auth/setup-owner` lacked the intended local-only check.
- **Expected behavior:** Initial Owner setup must be accepted only from loopback; cashier management is governed by `users.manage` permission regardless of transport.
- **Recommended correction:** Move loopback check to `/api/auth/setup-owner`, keep cashier creation permission-protected, and add null-safe credential handling.
- **Corrected/tested status:** Corrected in `SecurityApi.cs`; `SecurityWorkflowTests` passes setup/login/permission flows. Direct non-loopback HTTP rejection test remains a release verification item (see SEC-04).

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
- **Observed behavior:** API is loopback-only; TLS certificate/trust, device enrollment, network rate limiting and hardened host deployment are absent. Non-loopback `setup-owner` rejection is enforced in code but not covered by a genuine non-loopback network integration test.
- **Expected behavior:** Before LAN use, traffic must be TLS-protected, devices enrolled/authenticated, setup/initial admin flows local-only and verified, and rate limiting/firewall guidance tested.
- **Recommended correction:** Keep loopback binding; implement LAN transport/device policy in a future milestone with non-loopback network tests and security review.
- **Corrected/tested status:** Open/deferred; loopback default and local-only setup documented. No LAN exposure is approved.

### SEC-05 [Open, High] Posting requests lack idempotency-key handling
- **Severity:** High (duplicate financial documents on retry/timeout).
- **Affected file/module:** API endpoints/middleware, `IdempotencyKeys` table, posting services.
- **Observed behavior:** `IdempotencyKeys` schema exists but middleware is not implemented; a client retry after timeout can create a second sale/purchase/return/payment.
- **Expected behavior:** Same idempotency key + same request hash returns stored response; different hash rejected; transactional state prevents duplicate side effects.
- **Recommended correction:** Implement idempotency middleware/service per `BUSINESS_RULES.md` section 16 with expiry/cleanup, request hashing, response persistence and integration tests before LAN/unreliable networks.
- **Corrected/tested status:** Open/deferred; documented in `docs/KNOWN_ISSUES.md`.

### SEC-06 [Open, Medium] Credit-sale cash refund can leave receivable outstanding while paying cash
- **Severity:** Medium/High financial-policy risk (not authentication breach).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/SalesService.cs` (`CreateSaleReturnAsync`), `SalesViewModel` refund flow, `docs/BUSINESS_RULES.md` ADR-035.
- **Observed behavior:** `RefundMethodId` refunds the full return total externally for any identified customer sale; on an unpaid credit sale the return credits AR/customer ledger and the refund payment debits AR/customer ledger again, leaving the original balance outstanding while cash leaves the drawer. Without `RefundMethodId`, the return credits the customer as intended.
- **Expected behavior:** Policy must define cash refund eligibility for unpaid credit sales (e.g., block or cap by paid/advance amount, or force customer-credit). Ledger and UI must present the chosen rule and prevent unintended receivable re-creation.
- **Recommended correction:** Product-owner/accountant decision; implement validation and tests for credit-sale return with/without refund method and partial payments, update docs and desktop UX.
- **Corrected/tested status:** Open; documented in `docs/KNOWN_ISSUES.md` H-1 and ADR-035; not changed in this pass.

### SEC-07 [Partially corrected, Medium] Negative-stock limits and audit coverage gaps remain
- **Severity:** Medium (policy/defense-in-depth).
- **Affected file/module:** Permissions/role configuration, posting services, `AuditLogs` writes.
- **Observed behavior:** Owner-configurable per-cashier discount ceilings (0–100%) are stored and enforced in sale and held-bill posting. Negative-stock authorization is unavailable; broad before/after audit JSON and correlation coverage for every master mutation is incomplete; PIN/MFA and backup encryption are absent.
- **Expected behavior:** Sensitive thresholds and comprehensive auditable changes are enforced per security requirements.
- **Recommended correction:** Keep negative stock rejected unless the Owner approves a business policy; expand audit payload/correlation tests and evaluate PIN/MFA only if required for target deployment.
- **Corrected/tested status:** Partially implemented. Cashier ceiling API, desktop setting, migration and posting tests are complete; audit, negative-stock and authentication additions remain deferred.

### SEC-08 [Open, Low] Network/platform hardening test coverage is incomplete
- **Severity:** Low/Medium (verification gap).
- **Affected file/module:** Test project, deployment scripts/docs.
- **Observed behavior:** Automated tests use TestServer/local host; no penetration test, no multi-terminal LAN test, no installer/service hardening verification, and local machine access remains trusted. Desktop changes were build/catalog verified, not GUI-automation tested.
- **Expected behavior:** Release acceptance includes network rejection, UI smoke/automation, installer and backup/restore checks.
- **Recommended correction:** Execute manual/automated release checklist in `docs/TESTING.md`/`docs/DEPLOYMENT.md` on target Windows hardware before production.
- **Corrected/tested status:** Open release verification item; documented in `docs/KNOWN_ISSUES.md` and `docs/UPDATED_ROADMAP.md`.
