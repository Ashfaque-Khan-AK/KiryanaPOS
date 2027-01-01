# API Authentication, Authorization and Endpoints

The API runs locally at `http://127.0.0.1:5187` by default. Business endpoints require an opaque bearer token returned by login. Authenticated mutating requests may send `Idempotency-Key` (single header, 1-128 safe characters) to receive replay protection; completions are retained for 24 hours. Startup rejects any configured non-loopback `Urls`, and requests arriving with a non-loopback `RemoteIpAddress` receive HTTP 403 `loopback_only`.

## Public first-run and sign-in endpoints

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/auth/setup-status` | Reports whether one-time Owner setup is still required. |
| POST | `/api/auth/setup-owner` | Sets the initial Owner username, name and password; local loopback only. |
| POST | `/api/auth/login` | Verifies credentials and returns `accessToken` and expiry. |

For authenticated calls, send `Authorization: Bearer <accessToken>`. `POST /api/auth/logout` revokes the current session. `GET /api/auth/me` returns the caller and effective permissions. `POST /api/auth/change-password` takes `currentPassword` and `newPassword`; it revokes all sessions for that user.

## User management

All user-management calls require `users.manage`, which only Owner has by default. See `PERMISSIONS.md` for create, permission update, activation/deactivation and reset-password routes.

## Store, catalog and inventory

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/settings/store` | `settings.manage` | Read store profile, default language and receipt header/footer. |
| PUT | `/api/settings/store` | `settings.manage` | Update store profile, language and receipt text. |
| GET | `/api/categories` | `catalog.view` | List store categories. |
| POST | `/api/categories` | `catalog.manage` | Create/update a category; send `id: null` to create. |
| GET | `/api/brands` | `catalog.view` | List store brands. |
| POST | `/api/brands` | `catalog.manage` | Create/update a brand; send `id: null` to create. |
| GET | `/api/products` | `catalog.view` | List products with branch stock/batch/expiry flags; cost/stock fields require the corresponding sensitive permissions. |
| POST | `/api/products` | `catalog.manage` | Create/update a product, optional opening stock/batch details, reorder level and unit configuration. |
| GET | `/api/products/{productId}/units` | `catalog.view` | List configured product units, conversion ratios and effective retail prices. |
| POST | `/api/products/{productId}/units` | `catalog.manage` | Create/update a product-specific unit conversion and retail price. |
| GET | `/api/products/barcode/{barcode}` | `catalog.view` | Resolve an active product unit by an active barcode; inactive products/units are rejected. |
| GET | `/api/products/{productId}/units/{productUnitId}/barcodes` | `catalog.view` | List all barcodes registered for one product unit. |
| POST | `/api/products/{productId}/barcodes` | `catalog.manage` | Add/update a barcode, optionally marking it primary. |
| GET | `/api/inventory/movements?productId={id}` | `inventory.view` | Read the 200 newest branch stock movements, optionally filtered by product; includes batch id/number when applicable. |
| GET | `/api/inventory/batches?productId={id}&includeEmpty={bool}` | `inventory.view` | List branch product batches with received/remaining quantities and expiry status. |
| GET | `/api/inventory/batches/report?withinDays={int}` | `inventory.view` | Return expiring, expired and all batch rows. |
| POST | `/api/inventory/adjustments` | `inventory.adjust` | Atomically post an increase/decrease/damage/expiry stock adjustment; optional existing batch or new batch number/dates. |
| POST | `/api/inventory/counts/reconcile` | `inventory.adjust` | Post a physical stock count (product or selected batch) and post the gain/loss adjustment for variances. |
| GET | `/api/inventory/transfer-branches` | `inventory.transfer` | List active branches available for transfers. |
| GET | `/api/inventory/transfers` | `inventory.transfer` | List stock transfers involving the operator's active branch. |
| POST | `/api/inventory/transfers` | `inventory.transfer` | Create a stock transfer draft to another branch; optional explicit source batch per line. |
| POST | `/api/inventory/transfers/{id}/dispatch` | `inventory.transfer` | Dispatch a draft from the operator's branch; stock moves to `1210` in transit. |
| POST | `/api/inventory/transfers/{id}/receive` | `inventory.transfer` | Receive an in-transit transfer at the destination branch, preserving batch identity. |

## Sales, purchasing and parties

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/sales` | `sales.view.own` | List branch sales (cashier scope filtering applies). |
| GET | `/api/sales/{id}` | `sales.view.own` | Read sale detail with cost fields only when `inventory.cost.view` is granted. |
| POST | `/api/sales` | `sales.create` | Post a sale with package units, discounts/tax, split tenders, credit/advance and FEFO batch allocation for tracked products. |
| GET | `/api/sales/holds` | `sales.view.own` | List active held bills (own bills only unless `sales.view.all` is granted). |
| POST | `/api/sales/holds` | `sales.hold` | Park a cart as a held bill with no stock or accounting effect. |
| POST | `/api/sales/holds/{id}/resume` | `sales.hold` | Mark a held bill resumed for checkout. |
| DELETE | `/api/sales/holds/{id}` | `sales.hold` | Void a held bill without posting. |
| POST | `/api/sales/{id}/returns` | `sales.return` | Post a partial/full sale return/credit note; restores or issues batch stock and caps external refunds at paid/advance capacity with excess customer credit. |
| POST | `/api/sales/{id}/reverse` | `sales.cancel` | Reverse a posted sale through a full sale return. |
| GET | `/api/purchases` | `purchases.view` | List branch purchases. |
| GET | `/api/purchases/{id}` | `purchases.view` + `purchases.cost.view` | Read a purchase with cost details and returned quantities. |
| POST | `/api/purchases` | `purchases.create` | Post a supplier purchase with batch/expiry details per tracked line, discount, tax and tender/credit settlement. |
| POST | `/api/purchases/{id}/returns` | `purchases.return` | Post a supplier purchase return at current weighted average and `4300` variance; optional `negotiatedCreditPaisa` (positive, not above calculated return value), supplier refund and selected batch. |
| GET | `/api/purchase-returns` | `purchases.return` | List purchase returns and reversals. |
| POST | `/api/purchase-returns/{id}/reverse` | `purchases.return.reverse` | Reverse a posted purchase return with mirror inventory, batch, ledger and journal entries. |
| GET | `/api/payments` | `parties.view` | List recent payments across customers/suppliers. |
| POST | `/api/payments/{id}/reverse` | `payments.reverse` | Reverse a standalone customer receipt or supplier payment; document-linked payments must be reversed through their document. |

## Cash, expenses, printing, system and reports

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/cash/status` | `cash.view.own` | Read current/open cash session and drawer status. |
| POST | `/api/cash/open` | `cash.session.open` | Open a cash session with opening float. |
| POST | `/api/cash/close` | `cash.session.close` | Close the session with counted cash and variance posting. |
| POST | `/api/expenses` | `expenses.create` | Record an expense; cash-drawer methods require an open session and sufficient expected cash. |
| POST | `/api/expenses/{id}/reverse` | `expenses.reverse` | Reverse a posted expense with mirrored cash/journal entries and history link. |
| GET/POST | `/api/backups` | `backup.manage` | List backup history or create a SHA-256 verified SQLite online backup (encrypted when `Backup:EncryptionKey` is configured). |
| GET | `/api/backups/policy` | `backup.manage` | Report schedule enabled/interval, retention days/count and encryption-enabled policy. |
| POST | `/api/backups/scheduled/run` | `backup.manage` | Run the due-check scheduled backup path immediately; returns created backup or no-op result. |
| POST | `/api/backups/{id}/restore` | `backup.manage` | Restore a verified completed backup after creating a pre-restore safety backup; encrypted backup requires the configured key. |
| GET | `/api/print/templates` | `settings.manage` | List receipt templates. |
| POST | `/api/print/templates` | `settings.manage` | Create/update a template (document type `SaleReceipt`/`SaleReturnReceipt`/`PurchaseReceipt`/`PaymentReceipt`, active language, 58/80 mm width, HTML or JSON `{"body":"..."}` with `{{Placeholder}}` tokens). |
| DELETE | `/api/print/templates/{id}` | `settings.manage` | Soft-delete a receipt template. |
| POST | `/api/print/jobs` | `auth.session` | Create a durable print job and render/persist its payload for the selected document/template/language/copies/printer. |
| GET | `/api/print/jobs?documentId={id}&status={status}&limit={int}` | `auth.session` | List recent print jobs, optionally filtered by document or status. |
| POST | `/api/print/jobs/{id}/status` | `auth.session` | Update print-job status with validated transitions and optional error text. |
| GET | `/api/devices` | `settings.manage` | List registered local devices. |
| POST | `/api/devices` | `settings.manage` | Register/upsert a device by normalized code; active fingerprint conflicts are rejected. |
| POST | `/api/devices/{id}/revoke` | `settings.manage` | Revoke an active device registration. |
| GET | `/api/notifications?limit={int}&unreadOnly={bool}` | `auth.session` | List the caller's in-app notification log records. |
| POST | `/api/notifications` | `settings.manage` | Create a durable in-app notification record for a store user (`InApp` channel only). |
| POST | `/api/notifications/{id}/read` | `auth.session` | Mark the caller's notification as read. |
| GET | `/api/reports/dashboard` | `reports.dashboard` | Dashboard KPIs and recent activity. |
| GET | `/api/reports/overview?from=yyyy-MM-dd&to=yyyy-MM-dd` | `reports.profit` | Date-filtered overview including top products using persisted net revenue after invoice-discount allocation. |
| GET | `/api/reports/stock` | `reports.profit` | Stock valuation/reorder report with per-product quantity, value and reorder flags. |
| GET | `/api/reports/slow-moving?days={int}` | `reports.profit` | Stock on hand with no sales in the requested day window. |
| GET | `/api/reports/expiry?withinDays={int}` | `reports.profit` | Expiring, expired and all batch report. |

Store setting requests accept `storeName`, address fields, phone, email, `defaultLanguageCode` (`en`, `ur`, `sd`), `receiptHeader` and `receiptFooter`. Category and brand codes are unique within the store. Deactivation is supported through the `isActive` field; master data is not physically removed.

Product unit conversions are exact positive integer ratios: `conversionNumerator / conversionDenominator` base units per selected unit. The selected unit must share the product base unit's measurement dimension; the base unit is fixed at 1:1. Each product unit can have an effective-dated retail price and multiple globally unique barcodes, with at most one primary barcode.

Batch/expiry-tracked products require batch numbers on receipts and expiry dates when expiry-tracked. Outbound allocations default to FEFO (earliest expiry first, non-expiring last, then oldest receipt) and explicit batch selection validates branch/product ownership and remaining stock. Stock balances and weighted-average valuation remain at product level.

## Idempotency

Authenticated mutating `/api` requests with an `Idempotency-Key` header are protected: same key + same method/path/query/body hash replays the stored completed status/body; a different hash, in-progress key or failed key returns HTTP 409 with `idempotency_conflict`, `idempotency_in_progress` or `idempotency_failed`; invalid keys return HTTP 400 `idempotency_key_invalid`. Responses up to 16,000 characters are stored for replay for 24 hours. Desktop `ApiClient` generates one key per logical mutating command, reuses it on transport retries, and uses a new key for an explicit user retry.

## Errors

Errors use ProblemDetails with a stable `code`, including `authentication_required`, `session_expired`, `invalid_credentials`, `account_locked`, `permission_denied`, `loopback_only`, `owner_setup_local_only`, `password_too_short`, `insufficient_stock`, `insufficient_batch_stock`, `batch_number_required`, `expiry_date_required`, `batch_details_conflict`, `held_sale_invalid`, `held_sale_expired`, `supplier_invoice_duplicate`, `negotiated_credit_invalid`, `payment_not_standalone`, `refund_exceeds_paid_amount`, `backup_not_restorable`, `backup_encryption_key_missing`, `template_code_exists`, `template_invalid`, `print_template_invalid`, `print_job_status_invalid`, `print_copies_invalid`, `device_fingerprint_conflict`, `device_type_invalid`, `notification_channel_unsupported`, `idempotency_conflict` and `concurrency_conflict`.

## Deployment

LAN transport is not available. Keep the API bound to loopback; changing the binding to expose it on a network is unsupported until TLS, device trust and LAN hardening are delivered.
