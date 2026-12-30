# KiryanaPOS Implementation Status

**Status date:** 2026-12-30  
**Current verification:** Release test gate passed: 36 unit and 54 integration tests (90 total). Solution build succeeded with no warnings or errors. Refreshed Release Windows portable package published to `artifacts/windows-x64`.  
**Deployment boundary:** Local single-PC loopback deployment only (`http://127.0.0.1:5187`). LAN use still needs TLS, device trust and deployment hardening.

## Delivered workflows

- First-run Owner setup, password hashing, sessions, lockout, permission checks, Owner-managed cashier permissions and desktop user administration.
- Store profile, categories and brands administration with English, Urdu and Sindhi localization.
- Product catalog with package units, rational conversions, barcode lookup, per-unit prices and POS unit selection.
- POS spend-to-quantity conversion for mass and volume products, with localized controls and integer rounding.
- Sales with split payments, customer credit, returns, full reversals, held bills, resume and void.
- Purchasing with supplier balances, multi-unit purchase lines, partial/full returns and return detail.
- Stock movements, adjustments, multi-product count reconciliation, stock transfers, dispatch and receipt.
- Customer/supplier payments and their reversals; expenses and their reversals; cash sessions and drawer reconciliation.
- Reports dashboard/overview, journal-backed income statement and balance sheet, trial balance and CSV export; sales receipt HTML output that opens the system print dialog; verified SQLite backup creation, backup history and guarded restore with pre-restore safety copy.
- Avalonia desktop pages for dashboard, POS, products, inventory, purchases, sales, parties, cash, reports, users and settings.
- HTTP idempotency replay, body mismatch, concurrent retry and server restart coverage.
- Period income statement and cumulative balance sheet from posted journals; discounted partial-return product revenue reconciles in an integration test.
- Owner-configurable per-cashier discount ceiling enforced for direct and held-bill posting; new cashiers start at 0% until configured.

## Remaining work before production release

- Held bills preserve captured prices through checkout; credit-sale refunds are capped to collected money with excess posted to customer credit. Both paths have regression coverage.
- Expand product-discount allocation coverage to multi-product discount remainder and full-return cases; the single-product discounted partial-return case passes.
- Complete batch/expiry allocation and printer verification for physical receipt devices.
- Complete GUI acceptance, exercise the Windows installer, and run backup/restore drills.
- Amount-to-quantity conversion is build-verified; a dedicated UI interaction smoke check is still needed.
- Review audit coverage, TLS/device enrollment and multi-terminal support before LAN deployment. Idempotent retry behavior has HTTP regression coverage.

See [docs/KNOWN_ISSUES.md](KNOWN_ISSUES.md), [docs/UPDATED_ROADMAP.md](UPDATED_ROADMAP.md), and [docs/TEST_RESULTS.md](TEST_RESULTS.md) for details.

