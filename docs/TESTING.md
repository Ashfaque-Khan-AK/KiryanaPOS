# Testing

## Automated checks

Run the complete suite from the repository root:

```powershell
dotnet restore KiryanaPOS.sln
dotnet build KiryanaPOS.sln -c Release
dotnet test KiryanaPOS.sln -c Release
```

The test projects cover exact money and quantity math, localization catalog/key/placeholder parity (593 keys each), real file-backed SQLite migrations and constraints, transaction rollback, sales/purchase/cash/party workflows, held bills, sale returns/reversals, purchase returns with weighted-average variance, supplier refunds and purchase-return reversal, inventory adjustments/counts, inter-branch transfers, reversal/ledger/journal links, verified backup/restore with pre-restore safety copy, SQLite busy-lock retry, barcode/unit lookup, dashboard and statement reporting, concurrency, and API authentication, permissions and idempotency behavior. The integration host applies the production EF migrations to temporary SQLite databases.

## Current verification

The Release build passes with **0 warnings and 0 errors**. The full Release test run passes **36 unit tests + 64 integration tests = 100 tests** (see `docs/TEST_RESULTS.md` for the recorded run). UI interaction automation, real printers, Windows installer behavior, scheduled/encrypted backups, target-hardware restore drills, non-loopback network failure modes and two-terminal acceptance still require verification before release.

## Manual acceptance still required

- Exercise the Owner setup and cashier permission screens with a clean database; verify non-loopback setup is rejected by the API.
- Run sales, held-bill, sale-return/reversal, purchase, purchase-return/refund/reversal, expense reversal, party payment reversal, inter-branch transfer, inventory-count and barcode workflows using representative store data and devices.
- Review Urdu and Sindhi layouts at the actual target screen sizes, including the new refund, reversal and transfer controls.
- Validate printer rendering with the target receipt and A4 printers.
- Validate verified backup and recovery on a separate copy/database before production use.
