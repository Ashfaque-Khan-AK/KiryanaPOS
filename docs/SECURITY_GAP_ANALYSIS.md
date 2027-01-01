# KiryanaPOS Security Gap Analysis

**Status date:** 2027-01-01

## 1. Implemented controls (verified)

- **Owner setup:** `/api/auth/setup-status` and `/api/auth/setup-owner`; setup requires at least 12-character password, has no universal default password, is one-time, and is restricted to loopback clients in `SecurityApi`.
- **Password hashing:** ASP.NET Core Identity `PasswordHasher<User>` PBKDF2; plaintext passwords are never stored or logged.
- **Sessions:** random 256-bit opaque bearer token returned once; only SHA-256 hash stored in `UserSessions.RefreshTokenHash`; 12-hour absolute expiry, 30-minute inactivity expiry, 15-minute lockout after five failed logins; logout/password change/reset/deactivation revoke sessions.
- **Authorization:** every business endpoint has authenticated session + explicit permission metadata (50 seeded permissions); Owner bypasses individual checks; Cashier uses role grants plus per-user `UserPermissionOverrides` (override takes precedence). Dynamic sales checks (item/bill discount, price override, minimum-sale, credit, hold/resume/void, return/reversal) are rechecked inside transactional services. Reversal/transfer/backup routes enforce dedicated permissions; finance account/fiscal-period routes require `finance.manage`; template/device/localized-resource management requires `settings.manage`, category/payment-method translation reads require `catalog.view` and writes `catalog.manage`, customer/supplier statements require `reports.parties`, detailed end-of-day requires `reports.profit` + `reports.parties` + `inventory.cost.view`, product image reads require `catalog.view` and writes `catalog.manage`, while print jobs, active localization overrides and own notification reads use `auth.session`.
- **Data filtering:** cashier sale/hold lists limited to own records unless `sales.view.all`; cashier sale detail/list omits cost data unless `inventory.cost.view`; bootstrap/products omit purchase costs/sensitive data for cashiers. Notification list/mark-read queries are scoped to the caller's username.
- **Audit:** security and business actions append `AuditLogs` entries with actor where available; secrets/tokens/password hashes excluded from payloads. Shared `PosRequestContextMiddleware` propagates `X-Correlation-ID`, HTTP method/path/IP and validated optional `X-Device-Registration-Id`; invalid/stale device headers are ignored for attribution while explicit request device ids are validated by posting services. Category/brand/store-profile/localization/category-payment-method-translation/finance-account-period changes capture before/after JSON. Backup restore writes `backup.restore`; new device, notification, template, print-job and backup retention actions append audit entries.
- **Transport boundary:** API defaults to `http://127.0.0.1:5187`; startup rejects non-loopback configured URLs; middleware returns `403 loopback_only` for non-loopback remote IPs; desktop never opens SQLite directly; initial setup local-only.
- **Idempotency and contention:** authenticated mutating `/api` requests support `Idempotency-Key` replay protection; `SqliteTransactionManager` retries transient busy/locked errors with bounded backoff; desktop `ApiClient` reuses a stable key per logical command across transport retries and uses a new key for explicit retries.
- **Backup/printing/system controls:** optional AES-256-GCM backup encryption with key-required restore, pre-restore protection, retention pruning and matching validated/encrypted product-image media archive sidecars restored atomically with the database; durable receipt templates/jobs with validated status transitions; device registration/revocation with active fingerprint conflict rejection; durable in-app notification logs with unsupported external channels rejected; validated local product image storage (2 MB, JPEG/PNG/WebP magic bytes, SHA-256, single primary, path containment) and store-scoped localized-resource overrides with audit.
- **Verified tests:** `SecurityWorkflowTests` (8 tests) exercises Owner setup/login/logout, failed-login lockout, account deactivation, permission enforcement, cashier creation/permission override, cashier discount ceiling, HTTP idempotency replay/mismatch/concurrency/restart/expiry/in-progress/failed collision, authenticated workflow/closure/deferred endpoint exposure and correlation/device header attribution including ignored invalid/stale headers. `DeferredWorkflowTests` (8), `SystemManagementTests` (3), `ClosureWorkflowTests` (4), `BackupEncryptionAndPrintTests` (3), `ApiClientTests` (4), `DesktopPresentationTests` (3) and service/workflow tests cover new controls. Total Release suite: **43 unit + 89 integration = 132 tests**.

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
- **Observed behavior:** Owner-configurable per-cashier discount ceilings (0–100%) are stored and enforced in sale and held-bill posting. Approved demo policy rejects negative stock in services and 2 additive DB triggers. Correlation/HTTP/IP/device attribution and before/after JSON cover category, brand, store profile, localization, category/payment-method translation and finance account/period changes plus posting/notification/device/template/print/backup workflows; some older admin audit writes still have summary-only details. Backup encryption is implemented; PIN/MFA remains absent.
- **Expected behavior:** Sensitive thresholds and comprehensive auditable changes are enforced per security requirements.
- **Recommended correction:** Keep negative stock rejected unless the Owner approves a business policy; continue expanding uniform before/after payloads for older admin actions and evaluate PIN/MFA only if required for target deployment.
- **Corrected/tested status:** Partially implemented. Cashier ceiling API/desktop/migration/posting tests, negative-stock service/trigger tests, backup encryption, device attribution and deferred-batch audit tests are complete; older summary-only admin payloads and PIN/MFA remain future work.

### SEC-08 [Open, Low] Network/platform hardening test coverage is incomplete
- **Severity:** Low/Medium (verification gap).
- **Affected file/module:** Test project, deployment scripts/docs.
- **Observed behavior:** Automated tests use TestServer/local host; no penetration test, no multi-terminal LAN test, no installer/service hardening verification, and local machine access remains trusted. Desktop changes were build/catalog verified, not GUI-automation tested.
- **Expected behavior:** Release acceptance includes non-loopback network rejection on a second host, UI smoke/automation, installer and target-hardware backup/restore checks.
- **Recommended correction:** Execute manual/automated release checklist in `docs/DEMO_CHECKLIST.md`, `docs/TESTING.md` and `docs/DEPLOYMENT.md` on target Windows hardware before production.
- **Corrected/tested status:** Open release verification item; documented in `docs/KNOWN_ISSUES.md` and `docs/UPDATED_ROADMAP.md`.

### SEC-09 [Resolved, Low] Product image media was outside database-only backups
- **Severity:** Low/Medium (recovery/availability gap; no direct credential exposure).
- **Affected file/module:** `src/KiryanaPOS.Infrastructure/Services/BackupService.cs`, product image `media/` files under the database directory, deployment operations.
- **Observed behavior:** Previously backup creation/encryption/restore covered the SQLite database file only and did not capture the local `media/{storeN}/{productN}/{imageIdN}.{ext}` image files. A restore to a fresh machine without those files left `ProductImages` metadata with missing content.
- **Expected behavior:** Restore/backup operations preserve or explicitly verify both database metadata and local image media, and operators have documented recovery steps.
- **Recommended correction:** Include a validated/encrypted media archive alongside database backups, restore it atomically after path-safety validation, delete it with retention, and keep image bytes unexposed through APIs except validated content endpoints.
- **Corrected/tested status:** Resolved. `BackupService` writes a matching `.media` ZIP sidecar (AES-256-GCM encrypted when a key is configured), retention deletes sidecars with backups, and restore validates/extracts and swaps the local media tree with rollback on failure. `BackupEncryptionAndPrintTests.Encrypted_backup_and_restore_preserves_product_image_media_files` passes; `DEPLOYMENT.md` retains operator file-level backup guidance for machine moves/restore drills.

### SEC-10 [Resolved, Medium] Posted financial/finality/negative-stock invariants lacked direct-SQL trigger protection and device attribution was unvalidated
- **Severity:** Medium (defense-in-depth and audit attribution).
- **Affected file/module:** `20270101090000_AddConsistencyTriggers`, `PosRequestContextMiddleware`, posting services, audit logging.
- **Observed behavior:** Previously only 31 triggers existed (append-only/delete guards); posted financial fields, reversed-state finality and negative `StockBalances`/`ProductBatches` were protected only by ORM/services. Device headers were not parsed/validated for request attribution and explicit request device ids were not consistently wired.
- **Expected behavior:** Database triggers reject direct-SQL mutation of posted financial/finality fields and negative quantities, while request context validates/injects correlation and optional device attribution without turning stale headers into request failures; explicit request device ids must be active and compatible or fail validation.
- **Recommended correction:** Add additive 15-trigger migration (omitting the Purchases reverse trigger so purchase-return reversal can reopen the original purchase), extract shared request-context middleware used by production and tests, validate explicit device ids in services, and cover direct SQL and header behavior in tests.
- **Corrected/tested status:** Resolved. Migration adds 15 triggers (46 total); `DeferredWorkflowTests` verifies subject tables reject direct mutation/finality/negative changes, and `SecurityWorkflowTests` verifies correlation/device attribution plus ignored invalid/stale headers while explicit invalid ids are rejected.
