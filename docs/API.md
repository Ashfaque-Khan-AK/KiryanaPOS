# API Authentication, Authorization and Endpoints

The API runs locally at `http://127.0.0.1:5187` by default. Business endpoints require an opaque bearer token returned by login. Authenticated mutating requests may send `Idempotency-Key` (single header, 1-128 safe characters) to receive replay protection; completions are retained for 24 hours. Startup rejects any configured non-loopback `Urls`, and requests arriving with a non-loopback `RemoteIpAddress` receive HTTP 403 `loopback_only`.

Request attribution is captured by the shared `PosRequestContextMiddleware`: an optional `X-Correlation-ID` GUID is accepted or generated and returned in the response `X-Correlation-ID` header; HTTP method/path/IP and correlation id are attached to audit rows. Optional `X-Device-Registration-Id` is validated against active devices for the caller's store/branch; an invalid or stale header is ignored for attribution rather than failing the request. Explicit `deviceRegistrationId` fields inside sale/held-sale/expense requests are validated by the posting services and fail with `device_registration_invalid` when not an active compatible device.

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
| GET | `/api/categories/{id}/translations` | `catalog.view` | List category name translations stored in `LocalizedResources` namespace `CategoryName` (active and inactive). |
| POST | `/api/categories/{id}/translations` | `catalog.manage` | Upsert a category translation by lowercase language code; writes before/after audit JSON and supports active flag. |
| GET | `/api/payment-methods/{id}/translations` | `catalog.view` | List payment-method name translations stored in namespace `PaymentMethodName`. |
| POST | `/api/payment-methods/{id}/translations` | `catalog.manage` | Upsert a payment-method translation by lowercase language code with active flag and before/after audit JSON. |
| GET | `/api/brands` | `catalog.view` | List store brands. |
| POST | `/api/brands` | `catalog.manage` | Create/update a brand; send `id: null` to create. |
| GET | `/api/products` | `catalog.view` | List products with branch stock/batch/expiry flags; cost/stock fields require the corresponding sensitive permissions. |
| POST | `/api/products` | `catalog.manage` | Create/update a product, optional opening stock/batch details, reorder level, unit configuration and optional Urdu/Sindhi `translations` (blank translated names delete the translation). |
| GET | `/api/products/{productId}/units` | `catalog.view` | List configured product units, conversion ratios and effective retail prices. |
| POST | `/api/products/{productId}/units` | `catalog.manage` | Create/update a product-specific unit conversion and retail price. |
| GET | `/api/products/{productId}/prices` | `catalog.view` | List effective-dated `ProductPrices` history for a product (`Retail`, `Wholesale`, `MinimumSale`, `PurchaseReference`). |
| POST | `/api/products/{productId}/prices` | `catalog.manage` | Add effective-dated price history for a product unit and supported price type; prior active row is closed with `effectiveToUtc` and history amounts are never edited. |
| GET | `/api/products/{productId}/images` | `catalog.view` | List product image metadata (single primary flag, SHA-256, content type, paths). |
| GET | `/api/products/{productId}/images/{imageId}/content` | `catalog.view` | Download validated local image bytes by product/image id. |
| POST | `/api/products/{productId}/images` | `catalog.manage` | Save a base64 JPEG/PNG/WebP image (max 2 MB, magic-byte validated, stored under `media/{storeN}/{productN}/{imageIdN}.{ext}` beside the SQLite database); optional primary flag. |
| POST | `/api/products/{productId}/images/{imageId}/primary` | `catalog.manage` | Mark one image primary, clearing the prior primary flag. |
| DELETE | `/api/products/{productId}/images/{imageId}` | `catalog.manage` | Delete an image row and its local media file. |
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
| POST | `/api/inventory/transfers/{id}/receive` | `inventory.transfer` | Receive remaining in-transit transfer quantities at the destination branch, preserving batch identity; completes the transfer. |
| POST | `/api/inventory/transfers/{id}/receive-partial` | `inventory.transfer` | Receive selected positive line quantities from an in-transit transfer; allocates remaining cost proportionally, posts destination batches/journals and leaves status `Partial` until fully received. |
| POST | `/api/inventory/transfers/{id}/cancel` | `inventory.transfer` | Cancel a `Draft` or `InTransit` transfer from the source branch; in-transit cancellation restores source weighted-average stock/batch quantity and reverses `1210` journals. |

## Sales, purchasing and parties

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/sales` | `sales.view.own` | List branch sales (cashier scope filtering applies). |
| GET | `/api/sales/{id}` | `sales.view.own` | Read sale detail with cost fields only when `inventory.cost.view` is granted. |
| POST | `/api/sales` | `sales.create` | Post a sale with package units, discounts/tax, split tenders, credit/advance, FEFO batch allocation for tracked products, optional `saleDateUtc` (not future, existing open fiscal period must cover its business date), optional `deviceRegistrationId` and minimum-sale enforcement. |
| GET | `/api/sales/holds` | `sales.view.own` | List active held bills (own bills only unless `sales.view.all` is granted), including optional `deviceRegistrationId`. |
| POST | `/api/sales/holds` | `sales.hold` | Park a cart as a held bill with no stock or accounting effect; optional `deviceRegistrationId` is validated and stored. |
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
| POST | `/api/expenses` | `expenses.create` | Record an expense; cash-drawer methods require an open session and sufficient expected cash. Optional `expenseDateUtc` (not future, covered by an existing open fiscal period) and `deviceRegistrationId`; creates in-app `EXPENSE_RECORDED` alerts for active Owners. |
| POST | `/api/expenses/{id}/reverse` | `expenses.reverse` | Reverse a posted expense with mirrored cash/journal entries and history link. |
| GET/POST | `/api/backups` | `backup.manage` | List backup history or create a SHA-256 verified SQLite online backup plus matching `.media` product-image archive sidecar (both encrypted when `Backup:EncryptionKey` is configured). |
| GET | `/api/backups/policy` | `backup.manage` | Report schedule enabled/interval, retention days/count and encryption-enabled policy. |
| POST | `/api/backups/scheduled/run` | `backup.manage` | Run the due-check scheduled backup path immediately; returns created backup or no-op result. |
| POST | `/api/backups/{id}/restore` | `backup.manage` | Restore a verified completed backup after creating a pre-restore safety backup, validating/extracting its `.media` archive and replacing the local `media/` tree; encrypted backup/media requires the configured key. |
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
| GET | `/api/localization/overrides` | `auth.session` | Load active store-defined `LocalizedResources` overrides for the desktop after sign-in. |
| GET | `/api/localization/resources` | `settings.manage` | List all localized-resource rows (active and inactive) for settings administration. |
| POST | `/api/localization/resources` | `settings.manage` | Upsert a store-scoped localized resource by language/namespace/key with active flag and `localization.saved` audit. |
| GET | `/api/reports/dashboard` | `reports.dashboard` | Dashboard KPIs and recent activity. |
| GET | `/api/reports/overview?from=yyyy-MM-dd&to=yyyy-MM-dd` | `reports.profit` | Date-filtered overview including top products using persisted net revenue after invoice-discount allocation. |
| GET | `/api/reports/stock` | `reports.profit` | Stock valuation/reorder report with per-product quantity, value and reorder flags. |
| GET | `/api/reports/slow-moving?days={int}` | `reports.profit` | Stock on hand with no sales in the requested day window. |
| GET | `/api/reports/expiry?withinDays={int}` | `reports.profit` | Expiring, expired and all batch report. |
| GET | `/api/reports/customers/{customerId}/statement?from=yyyy-MM-dd&to=yyyy-MM-dd` | `reports.parties` | Customer statement with opening/closing balance and chronological lines whose running balances are recomputed in date order. |
| GET | `/api/reports/suppliers/{supplierId}/statement?from=yyyy-MM-dd&to=yyyy-MM-dd` | `reports.parties` | Supplier statement with opening/closing balance and chronological lines. |
| GET | `/api/reports/end-of-day?date=yyyy-MM-dd` | `reports.profit` + `reports.parties` + `inventory.cost.view` | Detailed end-of-day report: sales/returns/profit, latest cash session overlapping the date (historical closed session shows `cashSessionOpen: false`; expected cash is that session's opening float plus movements through the end of that business date), payment methods, expenses, receivables, payables, inventory value and low-stock items. |
| GET | `/api/finance/accounts` | `finance.manage` | List accounts (system and custom) with hierarchy/classification fields. |
| POST | `/api/finance/accounts` | `finance.manage` | Create/update an account; protects system account code/type/balance/hierarchy/active state, rejects duplicate codes and hierarchy cycles, and blocks deactivating control/system or journal-used accounts. |
| GET | `/api/finance/fiscal-periods` | `finance.manage` | List fiscal periods with status and close metadata. |
| POST | `/api/finance/fiscal-periods` | `finance.manage` | Create/update an open fiscal period; dates are `yyyy-MM-dd`, start <= end, non-overlapping and closed periods cannot be edited. |
| POST | `/api/finance/fiscal-periods/{id}/close` | `finance.manage` | Close an open period after newer open periods are closed. |
| POST | `/api/finance/fiscal-periods/{id}/reopen` | `finance.manage` | Reopen a closed period when it would not overlap another period. |

Store setting requests accept `storeName`, address fields, phone, email, `defaultLanguageCode` (`en`, `ur`, `sd`), `receiptHeader` and `receiptFooter`. Category and brand codes are unique within the store. Deactivation is supported through the `isActive` field; master data is not physically removed.

Product unit conversions are exact positive integer ratios: `conversionNumerator / conversionDenominator` base units per selected unit. The selected unit must share the product base unit's measurement dimension; the base unit is fixed at 1:1. Each product unit can have an effective-dated retail price and multiple globally unique barcodes, with at most one primary barcode. The prices endpoints additionally store `Wholesale`, `MinimumSale` and `PurchaseReference` history; inserting a new row closes the prior active same-type row with `effectiveToUtc` and `isActive=false` without editing historical amounts. Sales default to the active `Retail` price resolved at the sale timestamp; a unit price below the active `MinimumSale` requires `sales.price.override` and otherwise fails with `minimum_price_override_required`. `Wholesale` is reference-only for the approved demo policy. A permission-gated unit-price override is accepted on sale lines when `sales.price.override` is granted. Category/payment-method translations accept configured lowercase language codes and active values; their GET/POST endpoints read and upsert `LocalizedResources` namespaces `CategoryName` and `PaymentMethodName`, and `GET /api/bootstrap` returns active translations for the desktop to apply by current language. Product translations accept configured language codes (for example `ur`/`sd`); blank translated names remove that translation on update. Product images accept base64 JSON, validate declared type plus magic bytes for JPEG/PNG/WebP, enforce the 2 MB limit and SHA-256 integrity, keep at most one primary image, and store bytes in the local SQLite data directory's `media/` subtree; persistence requires `catalog.manage` and never exposes the raw filesystem path.

Batch/expiry-tracked products require batch numbers on receipts and expiry dates when expiry-tracked. Outbound allocations default to FEFO (earliest expiry first, non-expiring last, then oldest receipt) and explicit batch selection validates branch/product ownership and remaining stock. Stock balances and weighted-average valuation remain at product level.

## Idempotency

Authenticated mutating `/api` requests with an `Idempotency-Key` header are protected: same key + same method/path/query/body hash replays the stored completed status/body; a different hash, in-progress key or failed key returns HTTP 409 with `idempotency_conflict`, `idempotency_in_progress` or `idempotency_failed`; invalid keys return HTTP 400 `idempotency_key_invalid`. Responses up to 16,000 characters are stored for replay for 24 hours. Desktop `ApiClient` generates one key per logical mutating command, reuses it on transport retries, and uses a new key for an explicit user retry.

## Errors

Errors use ProblemDetails with a stable `code`, including `authentication_required`, `session_expired`, `invalid_credentials`, `account_locked`, `permission_denied`, `loopback_only`, `owner_setup_local_only`, `password_too_short`, `insufficient_stock`, `insufficient_batch_stock`, `batch_number_required`, `expiry_date_required`, `batch_details_conflict`, `held_sale_invalid`, `held_sale_expired`, `supplier_invoice_duplicate`, `negotiated_credit_invalid`, `payment_not_standalone`, `refund_exceeds_paid_amount`, `price_invalid`, `price_type_invalid`, `product_translation_invalid`, `product_translation_language_invalid`, `product_image_invalid`, `product_image_storage_failed`, `product_image_integrity_failed`, `product_image_path_invalid`, `transfer_branch_mismatch`, `transfer_not_cancellable`, `transfer_not_dispatchable`, `transfer_not_receivable`, `transfer_receive_invalid`, `transfer_receive_exceeds_remaining`, `localization_language_invalid`, `localization_resource_invalid`, `backup_not_restorable`, `backup_encryption_key_missing`, `template_code_exists`, `template_invalid`, `print_template_invalid`, `print_job_status_invalid`, `print_copies_invalid`, `device_fingerprint_conflict`, `device_type_invalid`, `device_registration_invalid`, `notification_channel_unsupported`, `minimum_price_override_required`, `credit_limit_exceeded`, `period_not_open`, `period_closed`, `posting_date_invalid`, `translation_language_invalid`, `translation_name_invalid`, `date_invalid`, `date_range_invalid`, `date_range_too_large`, `account_invalid`, `account_type_invalid`, `account_normal_balance_invalid`, `account_parent_invalid`, `account_code_duplicate`, `system_account_protected`, `account_in_use`, `fiscal_period_invalid`, `fiscal_period_dates_invalid`, `fiscal_period_overlap`, `fiscal_period_close_order`, `idempotency_conflict` and `concurrency_conflict`.

## Deployment

LAN transport is not available. Keep the API bound to loopback; changing the binding to expose it on a network is unsupported until TLS, device trust and LAN hardening are delivered.
