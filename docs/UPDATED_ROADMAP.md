# KiryanaPOS Updated Roadmap

**Status date:** 2026-12-30  
**Current scope:** Core single-PC store workflows include held sales with captured-price checkout, capped customer refunds, owner-configurable cashier discount ceilings, sale/purchase returns, stock count and transfer workflows, payment/expense reversals, manual backup/restore, report CSV export, journal-backed financial statements, print-ready receipt generation and measured-item spend-to-quantity conversion. Release test gate passed with 90 tests; the refreshed Release portable package is published.  
**Deployment boundary:** Keep the API bound to loopback until the LAN security phase is complete.

## Phase 1 — Close financial and retry policy gaps

1. Expand capped-refund tests for partial payments, advances and prior returns; the main cap and customer-credit path is tested.
2. Idempotency replay, key/hash mismatch, concurrent request and restart persistence tests are implemented.
3. Journal-backed income statement and balance sheet are implemented and reconcile in integration coverage. Discounted sale plus partial-return top-product revenue reconciliation is covered; CSV export includes statement rows.
4. Per-cashier discount ceilings are implemented. Negative-stock posting remains blocked by insufficient-stock validation; authorization to allow it is not enabled.

## Phase 2 — Inventory and purchasing completeness

1. Add product-level batch and expiry controls, approved allocation policy and batch-level stock consistency. Unit dimensions and measured-item conversion are available; batch allocation remains unsupported.
2. Add negotiated purchase-return credits; supplier refund recording is implemented.
3. Add stock, slow-moving and expiry reports; verify transfer and physical count flows on target hardware.

## Phase 3 — Desktop and release hardening

1. Complete GUI automation and manual acceptance for all pages and RTL languages.
2. Add receipt template controls, durable print jobs and Urdu/Sindhi printer verification; the current receipt flow creates print-ready HTML and opens the system print dialog.
3. Run backup/restore drills, define retention/scheduling, and verify the published Windows installer and service startup. Portable package published; installer not yet exercised.

## Phase 4 — LAN deployment (security review required)

1. Add TLS, device enrollment/trust, rate limiting and host/firewall hardening.
2. Stress-test concurrent terminals and SQLite busy retry behavior; evaluate PostgreSQL if the workload requires it.
3. Add sync/cloud only if separately approved.

## Verification gate

Every release candidate must pass `dotnet build KiryanaPOS.sln -c Release` and `dotnet test KiryanaPOS.sln -c Release`, then complete the hardware checklist in [TESTING.md](TESTING.md). Do not claim LAN support until Phase 4 passes review and verification.

