# KiryanaPOS Updated Roadmap

**Status date:** 2026-12-31  
**Current scope:** Core single-PC store workflows include held sales with captured-price checkout, capped credit-sale refunds, owner-configurable cashier discount ceilings, sale/purchase returns, stock count and inter-branch transfer workflows, supplier refunds, payment/expense/purchase-return reversals, manual backup/restore, report CSV export, journal-backed financial statements, idempotent retries, busy-lock retry, print-ready receipt generation and measured-item spend-to-quantity conversion. Release test gate passed with 100 tests.  
**Deployment boundary:** Keep the API bound to loopback until the LAN security phase is complete.

## Phase 1 — Close financial and retry policy gaps (complete)

1. Capped credit-sale refunds are verified across full, partial paid and sequential partial-return cases; excess becomes customer credit.
2. Idempotency replay, key/hash mismatch, invalid key, concurrent request, expiry, in-progress/failed collision and restart persistence are covered by HTTP integration tests.
3. Journal-backed income statement and balance sheet reconcile in integration coverage; multi-product invoice-discount and full-return top-product revenue reconciliation is covered; CSV export includes statement rows.
4. Per-cashier discount ceilings are implemented and enforced. Negative-stock posting remains blocked by insufficient-stock validation; authorization to allow it is not enabled.
5. Payment, expense and purchase-return reversals, supplier refund recording, inter-branch transfers and verified backup/restore are implemented with transaction/ledger/stock integration coverage.
6. Desktop refund/reversal/transfer controls and supporting API endpoints are wired and localized; manual GUI/RTL acceptance remains in Phase 3.

## Phase 2 — Inventory and purchasing completeness

1. Add product-level batch and expiry controls, approved FEFO allocation policy and batch-level stock consistency. Unit dimensions and measured-item conversion are available; batch/expiry allocation remains unsupported.
2. Add negotiated purchase-return credits; supplier refund recording is implemented.
3. Add stock, slow-moving and expiry reports; verify transfer and physical count flows on target hardware (automated transfer coverage passes).

## Phase 3 — Desktop and release hardening

1. Complete GUI automation and manual acceptance for all pages and RTL languages, including the new transfer/refund/reversal controls.
2. Add receipt template controls, durable print jobs and Urdu/Sindhi printer verification; the current receipt flow creates print-ready HTML and opens the system print dialog.
3. Automate backup scheduling/retention, decide encryption-at-rest, run target-hardware restore drills, and exercise the published Windows installer/service startup. Automated backup/restore round-trip passes. Portable package can be refreshed after final verification.

## Phase 4 — LAN deployment (security review required)

1. Add TLS, device enrollment/trust, rate limiting and host/firewall hardening; add genuine non-loopback rejection tests.
2. Stress-test concurrent terminals on target hardware; bounded SQLite busy retry is implemented and integration-tested, but LAN load validation remains pending. Evaluate PostgreSQL if workload requires it.
3. Add sync/cloud only if separately approved.

## Verification gate

Every release candidate must pass `dotnet build KiryanaPOS.sln -c Release` and `dotnet test KiryanaPOS.sln -c Release`, then complete the hardware checklist in [TESTING.md](TESTING.md). Do not claim LAN support until Phase 4 passes review and verification.
