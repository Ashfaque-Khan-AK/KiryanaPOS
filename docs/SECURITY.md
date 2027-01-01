# Security

## Authentication

The API provides one-time first-run Owner setup and username/password login. Passwords use ASP.NET Core Identity's `PasswordHasher<User>` PBKDF2 format; plaintext passwords are never stored. First-run setup requires a password of at least 12 characters and is accepted only from a loopback client. There is no universal default password.

Successful login returns a random 256-bit opaque bearer token. The API stores only its SHA-256 hash in `UserSessions.RefreshTokenHash`. Sessions expire after 12 hours and after 30 minutes of inactivity. Logout, account deactivation, Owner password reset, and password changes revoke sessions. Failed login attempts lock the account for 15 minutes after five consecutive failures.

## Authorization

Every business endpoint requires an authenticated session and explicit permission metadata. The API checks the permission on each request. Owner role membership grants all permissions. Cashier permissions combine role grants with per-user overrides; a user override takes precedence. Cashiers cannot access user-management endpoints. Permission changes and user account actions are appended to `AuditLogs`.

Dynamic sales checks also require the corresponding permission for discounts, selling-price overrides and credit remaining after payment/advance application. Cashier sales lists are restricted to the authenticated cashier; sale details for another cashier return not found. Cashier product/bootstrap responses omit purchase costs, stock values/quantities, supplier rows and customer balances/credit limits. Print-job creation defaults to `auth.session`; template management, device management, notification creation and localized-resource administration require `settings.manage`, while active localization overrides load under `auth.session`. Product image metadata/content reads require `catalog.view` and writes require `catalog.manage`. Notifications are visible only to their recipient.

## Transport and deployment

The API is bound to `http://127.0.0.1:5187` by default. Startup validates configured `Urls` and throws if any configured address is not loopback. Runtime middleware also rejects requests whose remote IP is not loopback with HTTP 403 `loopback_only`. LAN deployment is not enabled: the current setup does not provide TLS, certificate trust, network device trust enforcement or network rate limiting. Do not change the binding to a LAN interface until those controls are implemented and verified. Clients never access the SQLite file directly.

## Data protection and operational limits

- Backup files are SHA-256 verified before restore; restore always writes a pre-restore safety backup. Each database backup has a matching `.media` product-image archive sidecar validated/extracted with path containment and swapped into the local media tree on restore. Optional AES-256-GCM backup encryption is enabled by configuring `Backup:EncryptionKey` and covers both database and media archive when configured; encrypted backups cannot be restored without the matching key. Keep the key separate from backup files.
- Local device registrations store normalized device codes and machine fingerprint hashes for attribution/audit; an active device code upserts and active fingerprint conflicts are rejected. Revocation is explicit rather than deletion. Device registration is not a substitute for network trust enforcement.
- Notification logs are durable in-app records (`InApp` only); `Email`/`Sms` channels are rejected with `notification_channel_unsupported`.
- Product images are accepted only as base64 JPEG/PNG/WebP up to 2 MB, validated against declared content type and magic bytes, stored under the database `media/` directory (never a client-supplied path), verified by SHA-256 on content reads, limited to one primary image and deleted with their local file. Audit entries record image save/primary/delete; product-image media is captured by the backup `.media` archive and restored with the database.
- Localized-resource overrides are store-scoped upserts by configured language/namespace/key with bounded nonempty fields and `localization.saved` audit; inactive rows are retained but ignored by active override loading.
- There is no refresh-token rotation endpoint; a user signs in again when the opaque session expires.
- Owner-controlled cashier password reset is supported; the Owner changes their own password while signed in.
- PIN login, external identity providers, network rate limiting, TLS and multi-machine trust remain future work.
- Local machine access remains trusted. Protect Windows accounts, device storage and backup encryption keys.

## Security verification

`SecurityWorkflowTests` exercises one-time setup, login/logout, failed-login lockout, account deactivation, API denial, Owner-granted cashier permissions, cashier discount ceilings, HTTP idempotency replay/mismatch/concurrency/restart/expiry/in-progress/failed collision and authenticated workflow/closure endpoint exposure (price history, translations, transfer cancellation, localization overrides/product images). `SystemManagementTests` covers device registration/fingerprint conflicts/revocation, notification recipient filtering and localized-resource validation/upsert/audit, `ClosureWorkflowTests` covers transfer cancellation/partial receipt and product-image validation/storage/integrity/deletion, `BackupEncryptionAndPrintTests` covers encrypted scheduled backup/restore with product-image media archive and print-job validation, and `ApiClientTests` covers desktop idempotency-key reuse and transport-error mapping. Full non-loopback network acceptance, LAN/TLS, penetration and target-hardware desktop UI testing remain release work.
