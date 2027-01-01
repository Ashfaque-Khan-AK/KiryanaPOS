# KiryanaPOS Updated Roadmap

**Status date:** 2027-01-01  
**Current scope:** Core single-PC store workflows include held sales with captured-price checkout, capped credit-sale refunds, owner-configurable cashier discount ceilings, POS unit-price override, sale/purchase returns, negotiated purchase-return credits, stock count and inter-branch transfer workflows (including draft/in-transit cancellation and partial receipt), batch/expiry/FEFO tracking, supplier refunds, payment/expense/purchase-return reversals, scheduled/encrypted/verified backup with retention and matching product-image media archive, durable receipt templates/print jobs, device registration, in-app notification logs, stock/slow-moving/expiry reports, report CSV export, journal-backed financial statements, idempotent retries including desktop transport key reuse, busy-lock retry, print-ready receipt generation, measured-item spend-to-quantity conversion, effective-dated price-type administration, product Urdu/Sindhi translations, product image management, store-defined localization overrides and bundled Urdu/Sindhi fonts. Release test gate passed with 121 tests.  
**Deployment boundary:** Keep the API bound to loopback; startup rejects non-loopback URLs and runtime non-loopback requests return `403 loopback_only` until the LAN security phase is complete.

## Phase 1 — Close financial and retry policy gaps (complete)

1. Capped credit-sale refunds are verified across full, partial paid and sequential partial-return cases; excess becomes customer credit.
2. Idempotency replay, key/hash mismatch, invalid key, concurrent request, expiry, in-progress/failed collision and restart persistence are covered by HTTP integration tests; desktop sends a stable key per command and retries reuse it.
3. Journal-backed income statement and balance sheet reconcile in integration coverage; multi-product invoice-discount and full-return top-product revenue reconciliation is covered; CSV export includes statement rows.
4. Per-cashier discount ceilings are implemented and enforced. Negative-stock posting remains blocked by insufficient-stock validation; authorization to allow it is not enabled.
5. Payment, expense and purchase-return reversals, supplier refund recording, inter-branch transfers and verified backup/restore are implemented with transaction/ledger/stock integration coverage.
6. Desktop refund/reversal/transfer controls and supporting API endpoints are wired and localized; manual GUI/RTL acceptance remains in Phase 3.

## Phase 2 — Inventory and purchasing completeness (implemented; hardware acceptance pending)

1. Product-level batch and expiry controls, FEFO allocation and batch-level stock consistency are implemented across posting, reversal, transfer, adjustment, count and report workflows.
2. Negotiated purchase-return credits and supplier refund recording are implemented with variance/ledger/journal/refund-cap handling and reversal coverage.
3. Stock valuation/reorder, slow-moving and expiry/batch reports are implemented in API, desktop and CSV export.
4. Transfer cancellation, proportional partial receipt, product image storage/preview, product translations and effective-dated price-type history are implemented with automated integration coverage; batch/expiry regression coverage and remaining inventory/accounting acceptance on target hardware remain part of the release checklist.

## Phase 3 — Desktop and release hardening

1. Complete GUI automation and manual acceptance for all pages and RTL languages, including transfer, refund, reversal, batch, device, notification, template and print-job controls.
2. Durable receipt template and print-job workflows are implemented and tested; physical printer/spooler output and Urdu/Sindhi printer shaping remain environment-dependent acceptance items.
3. Backup scheduling, retention, optional AES-256-GCM encryption and matching `.media` product-image archive backup/restore are implemented and automated. Target-hardware restore drills (including media archive sidecars on a separate machine) and published Windows installer/service startup acceptance remain open. Portable package can be refreshed after final verification.
4. Bundled OFL Noto Nastaliq Urdu and Noto Naskh Arabic fonts are embedded for Urdu/Sindhi, and store-defined localization overrides plus product translations are implemented; manual shaping acceptance on target machines remains part of the hardware checklist.

## Phase 4 — LAN deployment (security review required)

1. Add TLS, device enrollment/trust enforcement, rate limiting and host/firewall hardening; add genuine non-loopback network acceptance tests. Current configured-URL and remote-IP loopback guards are implemented, but LAN use is not approved.
2. Stress-test concurrent terminals on target hardware; bounded SQLite busy retry is implemented and integration-tested, but LAN load validation remains pending. Evaluate PostgreSQL if workload requires it.
3. Add sync/cloud only if separately approved; `Sync*` tables remain dormant.

## Deferred by explicit policy/scope decision

- Cloud sync/conflict policy and PostgreSQL migration strategy.
- Full audit before/after JSON/correlation coverage and additional SQLite triggers for service-level invariants.
- Category/payment-method entity-name translations beyond product translations.
- Low-stock/expense notification automation, printable statements/end-of-day reports, category/discount report detail and per-sale/held-bill device link wiring.
- Open policy sign-off for minimum-sale/wholesale price thresholds, per-branch credit limits, negative-stock authorization, backdated ledger policy and final tax/chart-of-accounts classification.
- Pinning/localizing every remaining hardware integration (certified scanner/weighing scale/barcode label printer), physical print transport and target-hardware installer/font-shaping/restore acceptance.

## Verification gate

Every release candidate must pass `dotnet restore KiryanaPOS.sln`, `dotnet build KiryanaPOS.sln -c Release` and `dotnet test KiryanaPOS.sln -c Release`, then complete the hardware checklist in [TESTING.md](TESTING.md). Do not claim LAN support until Phase 4 passes review and verification.
