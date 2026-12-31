# KiryanaPOS Implementation Status

**Status date:** 2026-12-31  
**Current verification:** Release gate passed: 36 unit and 64 integration tests (100 total), 0 failed, 0 skipped. Solution build completed with 0 warnings and 0 errors.  
**Deployment boundary:** Local single-PC loopback deployment only (`http://127.0.0.1:5187`). LAN use still needs TLS, device trust, rate limiting and deployment hardening.

## Delivered workflows

- First-run loopback-only Owner setup, PBKDF2 password login, 12-hour sessions with 30-minute inactivity expiry, lockout, revocation, roles/permissions, Owner-managed cashier accounts and per-cashier discount ceilings.
- Store profile, categories and brands administration, product package units, rational conversions, effective prices, barcode lookup and POS unit selection.
- POS spend-to-quantity conversion for mass and volume products, split tenders, customer credit/advance, held bills with captured-price checkout, sale returns, capped credit-sale refunds and full sale reversal.
- Purchasing with supplier balances, multi-unit lines, discounts/tax, partial/full returns, supplier refund recording, purchase price variance (`4300`) and purchase-return reversal.
- Inventory stock movements, adjustments, multi-product count reconciliation, plus multi-branch stock transfers (draft, dispatch, receive) with `1210 Inventory In Transit` accounting and branch-role validation.
- Expense reversal, standalone customer receipt/supplier payment reversal with linked ledger/cash/journal rows, and document-linked payment reversal rejection where the original document must be reversed instead.
- Cash sessions, opening float, expected-cash guards and close variance; dashboard/overview, journal-backed income statement and balance sheet, trial balance, party balances and CSV export; persisted line-level invoice-discount allocation for top-product reporting.
- Verified SQLite online backup creation/listing/restore with SHA-256 verification, containment checks, mandatory pre-restore safety backup, migration re-run, audit logging and path resolution relative to the database directory.
- Authenticated HTTP idempotency middleware covering replay, body/hash mismatch, invalid key, expiry, in-progress/failed collision, concurrency and restart persistence.
- SQLite immediate-transaction busy/locked retry (bounded attempts with backoff) and integration coverage with an external write lock.
- Avalonia desktop pages for dashboard, POS, products, inventory (including transfers), purchases (including returns/reversals and refunds), sales, parties (including payment history/reversal), cash (including expense reversal), reports, users and settings (including backup/restore).
- English, Urdu and Sindhi localization catalogs with key/placeholder parity (593 keys each) and RTL switching.

## Remaining work before production release

- Batch/expiry allocation and FEFO remainder are deferred; batch/expiry-tracked products/lines are still rejected with `batch_tracking_not_supported`.
- Manual GUI acceptance on target Windows hardware, RTL layout review, printer/receipt verification and Windows installer/service startup remain unverified.
- Automated backup/restore integration coverage passes; scheduled backups, retention policy, encryption-at-rest and target-hardware restore drills remain open.
- Secure LAN/TLS/device enrollment, non-loopback network rejection tests, multi-terminal contention/load tests and hardware rollout remain unimplemented/unapproved. Keep the API loopback-only.
- Negative-stock authorization is intentionally unavailable; before/after audit payload and correlation coverage is not universal. Entity-name localization and bundled Urdu/Sindhi fonts remain deferred.

See [docs/KNOWN_ISSUES.md](KNOWN_ISSUES.md), [docs/UPDATED_ROADMAP.md](UPDATED_ROADMAP.md), [docs/AUDIT_REPORT.md](AUDIT_REPORT.md) and [docs/TEST_RESULTS.md](TEST_RESULTS.md).
