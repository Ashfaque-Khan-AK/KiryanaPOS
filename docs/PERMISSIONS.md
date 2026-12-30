# Roles and Permissions

## Default roles

Only two roles are seeded: **Owner** and **Cashier**. Existing installations are upgraded idempotently to the current permission catalog without deleting business data or creating additional roles.

Owner can perform all operations. Cashier starts with these grants:

- `catalog.view`
- `sales.create`
- `sales.view.own`
- `sales.hold`
- `cash.view.own`
- `cash.session.open`
- `cash.session.close`

Cashiers do not start with sale return/reversal, purchase, purchase return, supplier payment, discount, price override, credit sale, inventory adjustment, profit report, backup or user-management grants. Owners may grant individual overrides.

Additional sensitive permissions separate viewing customer/supplier balances (`customers.balance.view`, `suppliers.balance.view`), purchase costs (`purchases.cost.view`), inventory costs and valuation (`inventory.cost.view`), party reports (`reports.parties`) and profit reports (`reports.profit`). The aggregate report endpoints require the sensitive permissions for every data category they return.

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

Current implemented permission-covered workflows include POS/cashier operations, held bills, sale returns/reversals, product/catalog settings, purchases and purchase returns, inventory adjustments/counts, cash sessions/expenses, reports, users and store settings. Permission codes for still-deferred areas (for example `backup.manage` and `sales.receipt.reprint`) exist in the catalog but do not imply those workflows are complete. Negative-stock authorization remains unavailable; stock posting rejects insufficient quantities.
