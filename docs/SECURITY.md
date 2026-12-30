# Security

## Authentication

The API provides one-time first-run Owner setup and username/password login. Passwords use ASP.NET Core Identity's `PasswordHasher<User>` PBKDF2 format; plaintext passwords are never stored. First-run setup requires a password of at least 12 characters and is accepted only from a loopback client. There is no universal default password.

Successful login returns a random 256-bit opaque bearer token. The API stores only its SHA-256 hash in `UserSessions.RefreshTokenHash`. Sessions expire after 12 hours and after 30 minutes of inactivity. Logout, account deactivation, Owner password reset, and password changes revoke sessions. Failed login attempts lock the account for 15 minutes after five consecutive failures.

## Authorization

Every business endpoint requires an authenticated session and explicit permission metadata. The API checks the permission on each request. Owner role membership grants all permissions. Cashier permissions combine role grants with per-user overrides; a user override takes precedence. Cashiers cannot access user-management endpoints. Permission changes and user account actions are appended to `AuditLogs`.

Dynamic sales checks also require the corresponding permission for discounts, selling-price overrides and credit remaining after payment/advance application. Cashier sales lists are restricted to the authenticated cashier; sale details for another cashier return not found. Cashier product/bootstrap responses omit purchase costs, stock values/quantities, supplier rows and customer balances/credit limits.

## Transport and deployment

The API remains bound to `http://127.0.0.1:5187` by default. LAN deployment is not enabled: the current setup does not provide TLS, certificate trust, device enrollment or network deployment controls. Do not change the binding to a LAN interface until those controls are implemented and verified. Clients never access the SQLite file directly.

## Operational limits

- There is no refresh-token rotation endpoint; a user signs in again when the opaque session expires.
- Owner-controlled cashier password reset is supported; the Owner changes their own password while signed in.
- PIN login, external identity providers, rate limiting for network deployments, backup encryption and LAN TLS remain future work.
- Local machine access remains trusted. Protect Windows accounts and device storage.

## Security verification

`SecurityWorkflowTests` exercises one-time setup, login/logout, failed-login lockout, account deactivation, API denial, and Owner-granted cashier permissions. `FeatureWorkflowTests` covers service-level held-bill, purchase-return, stock and inactive-barcode invariants, while `BusinessScenarioTests` covers accounting/rollback/concurrency scenarios. Full non-loopback network rejection, LAN/TLS, penetration and desktop UI testing remain release work.
