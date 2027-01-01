# Testing

## Automated checks

Run the complete suite from the repository root:

```powershell
dotnet restore KiryanaPOS.sln
dotnet build KiryanaPOS.sln -c Release
dotnet test KiryanaPOS.sln -c Release
```

The test projects cover exact money and quantity math, desktop API-client retry/idempotency and timeout/unreachable mapping, localization catalog/key/placeholder parity (593 keys each), real file-backed SQLite migrations and constraints, transaction rollback, sales/purchase/cash/party workflows, held bills, sale returns/reversals, purchase returns with weighted-average variance and negotiated credits, supplier refunds and purchase-return reversal, inventory adjustments/counts, batch/expiry/FEFO allocation and batch reports, inter-branch transfers including batch propagation, reversal/ledger/journal links, verified backup/restore with pre-restore safety copy, scheduled/encrypted/retention backup policy, durable receipt templates and print-job status transitions, device registration/revocation, in-app notification logs, stock and slow-moving reports, SQLite busy-lock retry, barcode/unit lookup, dashboard and statement reporting, concurrency, and API authentication, permissions and idempotency behavior. The integration host applies the production EF migrations to temporary SQLite databases.

## Current verification

The Release build passes with **0 warnings and 0 errors**. The full Release test run passes **40 unit tests + 71 integration tests = 111 tests** (see `docs/TEST_RESULTS.md` for the recorded run). UI interaction automation, physical printers, Windows installer behavior, target-hardware restore drills, genuine non-loopback network failure modes and two-terminal hardware acceptance still require verification before release. Scheduled encrypted backups, durable print-job rendering, batch workflows, reports and device/notification services have automated coverage.

## Manual acceptance still required

- Exercise the Owner setup and cashier permission screens with a clean database; verify the API rejects non-loopback configured URLs at startup and returns `403 loopback_only` from a second machine.
- Run sales, held-bill, sale-return/reversal, batch/expiry FEFO sale/return, purchase, purchase-return/refund/reversal/negotiated-credit, expense reversal, party payment reversal, inter-branch transfer, inventory-count, device/notification, receipt-template/print-job and barcode workflows using representative store data and devices.
- Review Urdu and Sindhi layouts at the actual target screen sizes, including new batch, refund, reversal, transfer, device, notification and template/print controls.
- Validate printer rendering with the target receipt and A4 printers, including Urdu/Sindhi shaping.
- Validate scheduled/encrypted backup and recovery on a separate copy/database before production use.
- Exercise the published Windows package installer/launcher and service startup on a clean target machine.
