# Testing

## Automated checks

Run the complete suite from the repository root:

```powershell
dotnet test KiryanaPOS.sln -c Release
```

The test projects cover exact money and quantity math, localization catalog/key/placeholder parity, real file-backed SQLite migrations and constraints, transaction rollback, sales/purchase/cash/party workflows, held bills, sale returns/reversals, purchase returns with weighted-average variance, barcode/unit lookup, inventory adjustments/counts, concurrency, and API authentication and permission enforcement. The integration host applies the production EF migrations to temporary SQLite databases.

## Current verification

The Release build currently passes with **0 warnings and 0 errors**. The full Release test run currently passes **36 unit tests + 53 integration tests = 89 tests** (see `docs/TEST_RESULTS.md` for the recorded run). UI workflows, real printers, Windows installer behavior, scheduled backups, restore, LAN failure modes, and two-terminal acceptance still require dedicated implementation and verification before release.

## Manual acceptance still required

- Exercise the Owner setup and cashier permission screens with a clean database; verify non-loopback setup is rejected by the API.
- Run sales, held-bill, sale-return/reversal, purchase, purchase-return, inventory-count and barcode workflows using representative store data and devices.
- Review Urdu and Sindhi layouts at the actual target screen sizes.
- Validate printer rendering with the target receipt and A4 printers.
- Validate backup and recovery on a separate copy before production use.
