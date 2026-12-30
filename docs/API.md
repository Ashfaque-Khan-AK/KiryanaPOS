# API Authentication and Authorization

The API runs locally at `http://127.0.0.1:5187` by default. Business endpoints require an opaque bearer token returned by login.

## Public first-run and sign-in endpoints

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/auth/setup-status` | Reports whether one-time Owner setup is still required. |
| POST | `/api/auth/setup-owner` | Sets the initial Owner username, name and password; local loopback only. |
| POST | `/api/auth/login` | Verifies credentials and returns `accessToken` and expiry. |

For authenticated calls, send `Authorization: Bearer <accessToken>`. `POST /api/auth/logout` revokes the current session. `GET /api/auth/me` returns the caller and effective permissions. `POST /api/auth/change-password` takes `currentPassword` and `newPassword`; it revokes all sessions for that user.

## User management

All user-management calls require `users.manage`, which only Owner has by default. See `PERMISSIONS.md` for create, permission update, activation/deactivation and reset-password routes.

## Store and catalog administration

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
| GET | `/api/sales/holds` | `sales.view.own` | List active held bills (own bills only unless `sales.view.all` is granted). |
| POST | `/api/sales/holds` | `sales.hold` | Park a cart as a held bill with no stock or accounting effect. |
| POST | `/api/sales/holds/{id}/resume` | `sales.hold` | Mark a held bill resumed for checkout. |
| DELETE | `/api/sales/holds/{id}` | `sales.hold` | Void a held bill without posting. |
| POST | `/api/sales/{id}/returns` | `sales.return` | Post a partial or full sale return/credit note. |
| POST | `/api/sales/{id}/reverse` | `sales.cancel` | Reverse a posted sale through a full sale return. |
| POST | `/api/purchases/{id}/returns` | `purchases.return` | Post a supplier purchase return at current weighted average and post `4300` variance. |
| POST | `/api/purchases` | `purchases.create` | Post a supplier purchase with discount, tax and tender/credit settlement. |
| GET | `/api/purchases/{id}` | `purchases.view` + `purchases.cost.view` | Read a purchase with cost details and returned quantities. |

Store setting requests accept `storeName`, address fields, phone, email, `defaultLanguageCode` (`en`, `ur`, `sd`), `receiptHeader` and `receiptFooter`. Category and brand codes are unique within the store. Deactivation is supported through the `isActive` field; master data is not physically removed.

Product unit conversions are exact positive integer ratios: `conversionNumerator / conversionDenominator` base units per selected unit. The selected unit must share the product base unit's measurement dimension; the base unit is fixed at 1:1. Each product unit can have an effective-dated retail price and multiple globally unique barcodes, with at most one primary barcode.

## Errors

Errors use ProblemDetails with a stable `code`, including `authentication_required`, `session_expired`, `invalid_credentials`, `account_locked`, `permission_denied`, `owner_setup_local_only`, `password_too_short`, `insufficient_stock`, `held_sale_invalid`, `held_sale_expired`, `supplier_invoice_duplicate` and `concurrency_conflict`.

## Deployment

LAN transport is not available. Keep the API bound to loopback; changing the binding to expose it on a network is unsupported until TLS, device trust and LAN hardening are delivered.
