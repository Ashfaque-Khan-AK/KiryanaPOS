# KiryanaPOS Implementation Status

**Status date:** 2027-01-01  
**Current verification:** Release gate passed: 40 unit and 71 integration tests (111 total), 0 failed, 0 skipped. Solution build completed with 0 warnings and 0 errors.  
**Deployment boundary:** Local single-PC loopback deployment only (`http://127.0.0.1:5187`). API startup rejects non-loopback configured URLs and runtime requests from non-loopback remote addresses return `403 loopback_only`. LAN use still needs TLS, device trust, rate limiting and deployment hardening.

## Delivered workflows

- First-run loopback-only Owner setup, PBKDF2 password login, 12-hour sessions with 30-minute inactivity expiry, lockout, revocation, roles/permissions, Owner-managed cashier accounts and per-cashier discount ceilings.
- Store profile, categories and brands administration, product package units, rational conversions, effective prices, barcode lookup, POS unit selection, batch/expiry flags, batch numbers/dates and FEFO batch allocation (unexpired candidates ordered by expiry, then receipt time, then id).
- Batch and expiry tracking across opening stock, purchases, purchase returns/reversals, sales, sale returns/reversals, adjustments, physical counts and inter-branch transfers, including batch stock movement links, expiry/expired batch reports and desktop batch selectors/display.
- POS spend-to-quantity conversion for mass and volume products, split tenders, customer credit/advance, held bills with captured-price checkout, sale returns, capped credit-sale refunds and full sale reversal.
- Purchasing with supplier balances, multi-unit lines, discounts/tax, partial/full returns, optional negotiated return credit (positive, capped at calculated return value, allocated against subtotal then tax, and used as the refund cap), supplier refund recording, purchase price variance (`4300`) and purchase-return reversal.
- Inventory stock movements, adjustments, multi-product count reconciliation, plus multi-branch stock transfers (draft, dispatch, receive) with `1210 Inventory In Transit` accounting, branch-role validation and batch propagation.
- Expense reversal, standalone customer receipt/supplier payment reversal with linked ledger/cash/journal rows, and document-linked payment reversal rejection where the original document must be reversed instead.
- Cash sessions, opening float, expected-cash guards and close variance; dashboard/overview, stock valuation/reorder report, slow-moving stock report, expiry report, journal-backed income statement and balance sheet, trial balance, party balances and CSV export; persisted line-level invoice-discount allocation for top-product reporting.
- Verified SQLite online backup creation/listing/restore with SHA-256 verification, containment checks, mandatory pre-restore safety backup, migration re-run, audit logging and path resolution relative to the database directory; configuration-driven scheduled backups, retention pruning by age/count with pre-restore protection, optional AES-256-GCM backup encryption, key-required restore and policy reporting.
- Durable receipt templates per document type/language (HTML body or JSON `{"body":"..."}` payload with `{{Placeholder}}` tokens) and print jobs for sale/return/purchase/payment documents, with rendered payload, copies, printer name, optional trusted-device link, attempt/error history and validated status transitions.
- Local device registration/upsert/revocation with normalized device codes, active fingerprint conflict rejection and audit entries; durable in-app notification log creation/list/unread filter/mark-read with per-user visibility and unsupported external-channel rejection.
- Authenticated HTTP idempotency middleware covering replay, body/hash mismatch, invalid key, expiry, in-progress/failed collision, concurrency and restart persistence; desktop transport hardening with a stable per-command idempotency key reused on transport retry, a new key for explicit retry, and localized timeout/network errors.
- SQLite immediate-transaction busy/locked retry (bounded attempts with backoff) and integration coverage with an external write lock.
- Avalonia desktop pages for dashboard, POS, products, inventory (including batches and transfers), purchases (including returns/reversals, negotiated credits and refunds), sales, parties (including payment history/reversal), cash (including expense reversal), reports (including stock, slow-moving and expiry sections with CSV export), users and settings (including backup/restore policy, receipt templates, print jobs, devices, notifications and backup/restore).
- English, Urdu and Sindhi localization catalogs with key/placeholder parity (593 keys each) and RTL switching.

## Remaining work before production release

- Physical/hardware and target-environment acceptance remains unverified: fresh manual GUI/RTL smoke on target Windows hardware, real receipt/A4 printer output, Windows installer/service startup and restore drills on a separate target machine.
- Secure LAN/TLS/device-trust/rate-limiting mode and multi-terminal contention/load tests remain unimplemented/unapproved. Keep the API loopback-only.
- In-transit transfer cancellation/return, cloud sync/conflict policy, entity-name translation management, bundled Urdu/Sindhi fonts, full audit payload/correlation coverage and SQLite triggers for every application invariant remain deferred/residual scope.
- Open product/accounting policies still require owner/accountant sign-off: final tax model and rates, chart-of-accounts/variance classification, credit-limit scope and backdated policy.

See [docs/KNOWN_ISSUES.md](KNOWN_ISSUES.md), [docs/UPDATED_ROADMAP.md](UPDATED_ROADMAP.md), [docs/AUDIT_REPORT.md](AUDIT_REPORT.md) and [docs/TEST_RESULTS.md](TEST_RESULTS.md).
