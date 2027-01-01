# Testing

## Automated checks

Run the complete suite from the repository root:

```powershell
dotnet restore KiryanaPOS.sln
dotnet build KiryanaPOS.sln -c Release
dotnet test KiryanaPOS.sln -c Release
```

The test projects cover exact money and quantity math, desktop presentation logic (localized product names/search, per-language resource override precedence with inactive suppression, POS unit-price override parsing/reset/validation), desktop API-client retry/idempotency and timeout/unreachable mapping, localization catalog/key/placeholder parity (723 keys each), real file-backed SQLite migrations and constraints, transaction rollback, sales/purchase/cash/party workflows, held bills, sale returns/reversals, purchase returns with weighted-average variance and negotiated credits, supplier refunds and purchase-return reversal, inventory adjustments/counts, batch/expiry/FEFO allocation and batch reports, inter-branch transfers including batch propagation/cancellation/partial receipt/proportional cost, reversal/ledger/journal links, verified backup/restore with pre-restore safety copy, scheduled/encrypted/retention backup policy and product-image media archive sidecar restore, effective-dated price types, product translations/images (base64/signature/2 MB/SHA-256/primary/delete), localized-resource overrides validation/upsert/audit, durable receipt templates and print-job status transitions, device registration/revocation, in-app notification logs, stock and slow-moving reports, SQLite busy-lock retry, barcode/unit lookup, dashboard and statement reporting, concurrency, and API authentication, permissions, closure endpoints and idempotency behavior. The integration host applies the production EF migrations to temporary SQLite databases.

## Current verification

The Release build passes with **0 warnings and 0 errors**. The full Release test run passes **43 unit tests + 78 integration tests = 121 tests** (see `docs/TEST_RESULTS.md` for the recorded run). UI interaction automation, physical printers, manual bundled-font shaping on target hardware, Windows installer behavior, target-hardware restore drills (including the media archive on a separate machine), genuine non-loopback network failure modes and two-terminal hardware acceptance still require verification before release. Scheduled encrypted backups with media archive restore, durable print-job rendering, batch/closure workflows, product images/prices/translations, localization overrides, reports and device/notification services have automated coverage.

## Manual acceptance still required

- Exercise the Owner setup and cashier permission screens with a clean database; verify the API rejects non-loopback configured URLs at startup and returns `403 loopback_only` from a second machine.
- Run sales (including POS unit-price override), held-bill, sale-return/reversal, batch/expiry FEFO sale/return, purchase, purchase-return/refund/reversal/negotiated-credit, expense reversal, party payment reversal, inter-branch transfer cancellation/partial/final receipt, inventory-count, product price history/translation/image, localization override, device/notification, receipt-template/print-job and barcode workflows using representative store data and devices.
- Review Urdu and Sindhi layouts at the actual target screen sizes, including new batch, refund, reversal, transfer, device, notification, price/translation/image, override, POS override and template/print controls, and verify bundled Noto font shaping.
- Validate printer rendering with the target receipt and A4 printers, including Urdu/Sindhi shaping.
- Validate scheduled/encrypted backup and recovery (database plus `.media` archive sidecar) on a separate copy/machine before production use, verifying product image files restore with the database. Also include the whole `App_Data` directory (database, backups, media) in OS-level backups.
- Exercise the published Windows package installer/launcher and service startup on a clean target machine.
