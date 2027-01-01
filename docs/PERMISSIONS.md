# Roles and Permissions

## Default roles

Only two roles are seeded: **Owner** and **Cashier**. Existing installations are upgraded idempotently to the current permission catalog (50 permissions, 24 system accounts) without deleting business data or creating additional roles.

Owner can perform all operations. Cashier starts with these grants:

- `catalog.view`
- `sales.create`
- `sales.view.own`
- `sales.hold`
- `cash.view.own`
- `cash.session.open`
- `cash.session.close`

Cashiers do not start with sale return/reversal, purchase, purchase return, supplier payment, discount, price override, credit sale, inventory adjustment/transfer, profit report, backup, reversal-management or user-management grants. Owners may grant individual overrides.

Additional sensitive permissions separate viewing customer/supplier balances (`customers.balance.view`, `suppliers.balance.view`), purchase costs (`purchases.cost.view`), inventory costs and valuation (`inventory.cost.view`), party reports (`reports.parties`) and profit reports (`reports.profit`). The aggregate report endpoints require the sensitive permissions for every data category they return.

Correction, multi-branch and finance-administration workflows have dedicated permissions: `payments.reverse`, `expenses.reverse`, `purchases.return.reverse`, `inventory.transfer` and `finance.manage`. Backup creation/listing/restore requires `backup.manage`. Category/payment-method translation reads require `catalog.view` and writes require `catalog.manage`. Customer/supplier statements require `reports.parties`; detailed end-of-day requires `reports.profit` plus `reports.parties` and `inventory.cost.view`.

## Permission evaluation

The API requires a bearer session for all business endpoints. Each mapped endpoint has a permission code. Owner role membership bypasses individual checks. For Cashiers, a per-user `UserPermissionOverrides` row takes precedence over the Cashier role grant. The override is either a grant or a denial. Saving an individual's selected permissions records only values that differ from the role defaults.

Sales checks that depend on request content are evaluated in the transactional sales service: item discounts, bill discounts, price overrides, customer credit and sale-return/reversal actions each require their own grant. Cashier sales and held-bill history is filtered to the authenticated cashier unless `sales.view.all` is granted. An Owner can set a 0–100% maximum discount for each cashier on the Users & permissions page; 0 (the default) disables discounts, while Owner accounts bypass the cashier ceiling. The API enforces this limit inside sale and held-bill posting transactions.

## API and Owner UI

- `GET /api/auth/permissions` lists permission codes (Owner only).
- `GET /api/auth/users` lists accounts in the Owner's store.
- `POST /api/auth/users/cashiers` creates a Cashier account.
- `PUT /api/auth/users/{id}/permissions` replaces that Cashier's effective permission selection.
- `POST /api/auth/users/{id}/activate` and `/deactivate` manage the account; deactivation revokes sessions.
- `POST /api/auth/users/{id}/reset-password` sets a new Cashier password and revokes sessions.

The desktop's **Users & permissions** page is visible to Owner accounts only. The API repeats all checks; hiding navigation is not treated as security.

## Current operational boundaries

Implemented permission-covered workflows include POS/cashier operations, held bills, sale returns/reversals, product/catalog settings, product price history and product image management (`catalog.view` for reads/content, `catalog.manage` for writes), product Urdu/Sindhi translations via product save and category/payment-method translations (`catalog.view`/`catalog.manage`), purchases, purchase returns with negotiated credits and reversals, supplier refunds, inventory adjustments/counts/transfers including cancellation and partial receipt (`inventory.transfer`), batch/expiry workflows, cash sessions/expenses and expense reversal, standalone payment reversal, stock/slow-moving/expiry reports, customer/supplier statements (`reports.parties`), detailed end-of-day (`reports.profit` + `reports.parties` + `inventory.cost.view`), finance account/fiscal-period administration (`finance.manage`), backup/restore/policy/scheduled run (`backup.manage`), users, receipt-template management, device registration/revocation, notification creation (`settings.manage`), localized-resource administration and active override loading (list/save `settings.manage`, active overrides `auth.session`), and store settings. Automated low-stock/expense notifications are written for active Owners by posting services without requiring the posting operator to hold `settings.manage`. Print-job create/list/status and own notification read/mark-read require an authenticated session (`auth.session`), with notification operations scoped to the caller as documented in `API.md`/`SECURITY.md`. `sales.receipt.reprint` remains in the catalog for a future dedicated reprint screen while durable print-job creation/rendering/status and template management are implemented under their current permissions. POS unit-price override and below-`MinimumSale` sales require `sales.price.override`; ordinary sales use the active retail price without that grant. Negative-stock authorization remains unavailable; stock posting and database triggers reject negative quantities.
