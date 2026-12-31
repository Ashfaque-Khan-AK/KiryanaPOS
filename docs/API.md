# API Authentication, Authorization and Endpoints

The API runs locally at `http://127.0.0.1:5187` by default. Business endpoints require an opaque bearer token returned by login. Authenticated mutating requests may send `Idempotency-Key` (single header, 1-128 safe characters) to receive replay protection; completions are retained for 24 hours.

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
| GET | `/api/products/{productId}/units` | `catalog.view` | List configured product units, conversion ratios and effective retail prices. |
| POST | `/api/products/{productId}/units` | `catalog.manage` | Create/update a product-specific unit conversion and retail price. |
| GET | `/api/products/barcode/{barcode}` | `catalog.view` | Resolve an active product unit by an active barcode; inactive products/units are rejected. |
| GET | `/api/products/{productId}/units/{productUnitId}/barcodes` | `catalog.view` | List all barcodes registered for one product unit. |
| POST | `/api/products/{productId}/barcodes` | `catalog.manage` | Add/update a barcode, optionally marking it primary. |
| GET | `/api/inventory/movements?productId={id}` | `inventory.view` | Read the 200 newest branch stock movements, optionally filtered by product. |
| POST | `/api/inventory/adjustments` | `inventory.adjust` | Atomically post an increase/decrease/damage/expiry stock adjustment. |
| POST | `/api/inventory/counts/reconcile` | `inventory.adjust` | Post a physical stock count and post the gain/loss adjustment for variances. |
| GET | `/api/inventory/transfer-branches` | `inventory.transfer` | List active branches available for transfers. |
| GET | `/api/inventory/transfers` | `inventory.view` | List stock transfers involving the operator's active branch. |
| POST | `/api/inventory/transfers` | `inventory.transfer` | Create a stock transfer draft to another branch. |
| POST | `/api/inventory/transfers/{id}/dispatch` | `inventory.transfer` | Dispatch a draft from the operator's branch; stock moves to `1210` in transit. |
| POST | `/api/inventory/transfers/{id}/receive` | `inventory.transfer` | Receive an in-transit transfer at the destination branch. |

## Sales, purchasing and parties

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/sales/holds` | `sales.view.own` | List active held bills (own bills only unless `sales.view.all` is granted). |
| POST | `/api/sales/holds` | `sales.hold` | Park a cart as a held bill with no stock or accounting effect. |
| POST | `/api/sales/holds/{id}/resume` | `sales.hold` | Mark a held bill resumed for checkout. |
| DELETE | `/api/sales/holds/{id}` | `sales.hold` | Void a held bill without posting. |
| POST | `/api/sales/{id}/returns` | `sales.return` | Post a partial or full sale return/credit note; external refunds cap at paid/advance capacity and excess becomes customer credit. |
| POST | `/api/sales/{id}/reverse` | `sales.cancel` | Reverse a posted sale through a full sale return. |
| GET | `/api/purchases/{id}` | `purchases.view` + `purchases.cost.view` | Read a purchase with cost details and returned quantities. |
| POST | `/api/purchases` | `purchases.create` | Post a supplier purchase with discount, tax and tender/credit settlement. |
| POST | `/api/purchases/{id}/returns` | `purchases.return` | Post a supplier purchase return at current weighted average and `4300` variance, optionally recording a supplier refund. |
| GET | `/api/purchase-returns` | `purchases.return` | List purchase returns and reversals. |
| POST | `/api/purchase-returns/{id}/reverse` | `purchases.return.reverse` | Reverse a posted purchase return with mirror inventory, ledger and journal entries. |
| GET | `/api/payments` | `parties.view` | List recent payments across customers/suppliers. |
| POST | `/api/payments/{id}/reverse` | `payments.reverse` | Reverse a standalone customer receipt or supplier payment; document-linked payments must be reversed through their document. |

## Cash, expenses, backup and reports

| Method | Path | Permission | Purpose |
|---|---|---|---|
| POST | `/api/expenses` | `expenses.create` | Record an expense; cash-drawer methods require an open session and sufficient expected cash. |
| POST | `/api/expenses/{id}/reverse` | `expenses.reverse` | Reverse a posted expense with mirrored cash/journal entries and history link. |
| GET/POST | `/api/backups` | `backup.manage` | List backup history or create a SHA-256 verified SQLite online backup. |
| POST | `/api/backups/{id}/restore` | `backup.manage` | Restore a verified completed backup after creating a pre-restore safety backup. |
| GET | `/api/reports/dashboard` | report permissions | Dashboard KPIs and recent activity. |
| GET | `/api/reports/overview?from=yyyy-MM-dd&to=yyyy-MM-dd` | report permissions | Date-filtered overview including top products using persisted net revenue after invoice-discount allocation. |

Store setting requests accept `storeName`, address fields, phone, email, `defaultLanguageCode` (`en`, `ur`, `sd`), `receiptHeader` and `receiptFooter`. Category and brand codes are unique within the store. Deactivation is supported through the `isActive` field; master data is not physically removed.

Product unit conversions are exact positive integer ratios: `conversionNumerator / conversionDenominator` base units per selected unit. The selected unit must share the product base unit's measurement dimension; the base unit is fixed at 1:1. Each product unit can have an effective-dated retail price and multiple globally unique barcodes, with at most one primary barcode. Batch/expiry-tracked products are currently rejected in posting workflows.

## Idempotency

Authenticated mutating `/api` requests with an `Idempotency-Key` header are protected: same key + same method/path/query/body hash replays the stored completed status/body; a different hash, in-progress key or failed key returns HTTP 409 with `idempotency_conflict`, `idempotency_in_progress` or `idempotency_failed`; invalid keys return HTTP 400 `idempotency_key_invalid`. Responses up to 16,000 characters are stored for replay for 24 hours.

## Errors

Errors use ProblemDetails with a stable `code`, including `authentication_required`, `session_expired`, `invalid_credentials`, `account_locked`, `permission_denied`, `owner_setup_local_only`, `password_too_short`, `insufficient_stock`, `held_sale_invalid`, `held_sale_expired`, `supplier_invoice_duplicate`, `payment_not_standalone`, `refund_exceeds_paid_amount`, `backup_not_restorable`, `idempotency_conflict` and `concurrency_conflict`.

## Deployment

LAN transport is not available. Keep the API bound to loopback; changing the binding to expose it on a network is unsupported until TLS, device trust and LAN hardening are delivered.
