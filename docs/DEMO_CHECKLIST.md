# KiryanaPOS Client Demo and Acceptance Checklist

**Status date:** 2027-01-01  
**Scope:** Single-PC loopback demonstration (`http://127.0.0.1:5187`) under the approved demo policy defaults (`DECISIONS.md` ADR-049).  
**Automated baseline:** Release build 0 warnings / 0 errors; 43 unit + 89 integration = **132 passing tests**, 0 failed, 0 skipped (see `TEST_RESULTS.md`). Hardware, GUI/RTL smoke, physical printing, installer/service startup and separate-machine restore remain manual acceptance items and are not proven by automated tests.

## 1. Approved demonstration policies

Use these defaults during the client demo without implying production accounting/security sign-off:

- Single-PC loopback deployment only; API rejects non-loopback configured URLs and remote-IP requests return `403 loopback_only`.
- Tax-exclusive retail pricing using current configured product tax rates; purchase tax capitalized as non-recoverable inventory cost.
- Seeded classification for `4300` Purchase Price Variance and `5200` Cash Over/Short.
- Store-wide customer credit limit enforcement.
- Negative stock is not allowed.
- Backdated sales/expenses only within an existing open fiscal period (no automatic period creation for normal postings; the explicit `--seed-demo` CLI adds the current-year open period only when the current business date is uncovered; future dates rejected). Sale prices resolve against effective price rows at the requested sale timestamp.
- Minimum-sale price enforcement requires `sales.price.override`; `Wholesale` is reference-only.
- Secure LAN mode, cloud sync/PostgreSQL, physical printer transport and production tax/accounting changes are out of demo scope unless separately approved.

## 2. Pre-demo setup

- [ ] Confirm clean or backed-up demo data; know that restore replaces the SQLite database and local `media/` tree.
- [ ] From `D:\Projects\KiryanaPOS`, run:
  ```powershell
  dotnet restore KiryanaPOS.sln
  dotnet build KiryanaPOS.sln -c Release
  dotnet test KiryanaPOS.sln -c Release
  ```
  Record actual totals; current verified expectation is 132 passed (43 unit + 89 integration), 0 failed, 0 skipped, build 0 warnings/0 errors.
- [ ] Start API: `dotnet run --project src/KiryanaPOS.Api`; confirm it binds to `http://127.0.0.1:5187` and `/api/health/ready` returns 200.
- [ ] Complete first-run Owner setup with a non-default strong password; verify the setup is local-only and cannot be repeated.
- [ ] Optional demo fixture (after Owner setup, with the API stopped or before starting it): run `dotnet run --project src/KiryanaPOS.Api -c Release -- --seed-demo`. Confirm the summary reports 3 cashiers, 15 products, 4 customers, 3 suppliers, 3 purchases, 5 sales, 2 expenses and 1 held bill on the first run, and that a second run reports already seeded with no changes. The explicit switch is demo-only; never run it against live store data. Demo cashier password: `DemoCashier#2027` (`cashier1` active, `cashier2` active with extra `sales.discount.item` and 10% discount ceiling, `cashier3` inactive).
- [ ] Start desktop: `dotnet run --project src/KiryanaPOS.Desktop`.
- [ ] Confirm Settings shows store profile, categories/brands, finance accounts/fiscal periods, backup/devices/templates/notifications and localization options.

## 3. Suggested client demo walkthrough

1. **Authentication, roles and Users & permissions**
   - [ ] Log in as Owner; open **Users & permissions** and confirm the page renders (title/refresh, cashier list, permission panel) instead of a blank content area. Verify Owner is selected when no cashier exists, shows the localized owner-protection guidance and has no Deactivate/Activate action; select `cashier1`/`cashier2`/`cashier3` (if demo data is seeded) and verify only active Cashiers show Deactivate while inactive `cashier3` shows Activate.
   - [ ] Create a Cashier account with default permissions and an optional per-cashier discount ceiling; confirm demo `cashier1` logs in with the documented demo password, `cashier3` is rejected while inactive and `cashier2` can apply an item discount within the configured ceiling.
   - [ ] Log out and log in as Cashier; verify restricted actions (purchase, returns/reversal, backup, settings, finance) are unavailable/denied, then log back in as Owner.
   - [ ] (If demo fixture seeded) Verify Dashboard/Catalog show demo sales, 15 `DEMO-*` products with Urdu/Sindhi translations, low-stock ghee alert, 4 customers/3 suppliers, held bill and cash/card/wallet/credit sales.

2. **Catalog, translations and images**
   - [ ] Create/edit a product with base and package units, retail/wholesale/minimum prices, Urdu/Sindhi product names, image upload/preview, barcode and batch/expiry flag.
   - [ ] In Settings, select a category and payment method, choose a language, confirm existing translations preload, save active translations, and switch language to verify category/payment-method display changes while base names remain intact.
   - [ ] In Settings, verify localized-resource override add/edit/deactivate behavior.

3. **Sales, held bills and device linkage**
   - [ ] Open a cash session if needed; register this PC as a device in Settings; confirm `%LOCALAPPDATA%\KiryanaPOS\device-registration.txt` is created and the matching local machine device is selected.
   - [ ] In POS, add items by search/barcode, change package unit if configured, perform a normal cash sale with split tender/change and a durable receipt print job.
   - [ ] Verify a unit-price override below active `MinimumSale` is rejected for Cashier without `sales.price.override`; verify Owner or granted Cashier can override.
   - [ ] Hold a bill, resume and complete it; confirm captured prices are used and no stock/accounting posted while held.
   - [ ] Sell on customer credit up to the store-wide limit; verify exceeding the limit is rejected.
   - [ ] Record an optional backdated sale today/earlier within the current open fiscal period; verify success. Attempt a future date or date outside an open period; verify rejection.
   - [ ] Confirm device/correlation metadata appears in audit attribution where available (for example via API/integration evidence; no raw secrets).

4. **Returns, reversals and purchasing**
   - [ ] Return part of a sale with restock/non-restock choices and refund/credit behavior; verify cumulative quantity guards and batch restoration.
   - [ ] Reverse a posted sale with permission; verify original remains immutable and linked reversal posts.
   - [ ] Create a purchase with batch/expiry details; record a supplier payment/credit purchase; verify supplier balance.
   - [ ] Create a partial purchase return with optional negotiated credit and supplier refund; verify `4300` variance; reverse the purchase return and verify the original purchase reopening path is allowed.

5. **Inventory, batches and transfers**
   - [ ] Post a stock adjustment (increase/decrease/damage/expiry) and a physical count reconciliation.
   - [ ] Create a stock transfer, dispatch it, receive partially, then receive the remainder or cancel a draft/in-transit transfer as appropriate; verify `1210` in-transit accounting, batch propagation and source restoration on cancellation.
   - [ ] Review batch list, expiry/expired report and stock/slow-moving reports; export CSV.

6. **Parties, cash, notifications and end-of-day**
   - [ ] Record a customer receipt/supplier payment and reverse a standalone payment; verify linked ledger/cash/journal rows and document-linked reversal rejection.
   - [ ] Record a cash and a non-cash expense with description/payee/reference; verify optional backdating policy and cash drawer guard for cash expenses. Confirm active Owners receive `EXPENSE_RECORDED` notification.
   - [ ] Trigger a low-stock condition and verify an unread `LOW_STOCK` Owner notification is created once per owner/branch/product until read/changed.
   - [ ] Open Cash & Expenses / Reports: verify current cash session, expected cash and close-session variance.
   - [ ] Load End-of-Day for today and for an earlier business date; verify historical closed session reports `cashSessionOpen = false`, expected cash reflects that session's movement through the end of that date, and no-session dates show zero expected cash. Export printable HTML and verify file under `MyDocuments\KiryanaPOS\EndOfDay`, with `lang` and `dir="rtl"` for Urdu/Sindhi or `dir="ltr"` otherwise.

7. **Statements**
   - [ ] Apply a customer/supplier payment or sale, then create a backdated out-of-order ledger entry within the open period.
   - [ ] Load customer and supplier statements from Reports; verify opening/closing balances and chronological recomputed running balances, date validation and range limit. Export printable HTML under `MyDocuments\KiryanaPOS\Statements` and check `lang`/`dir`.

8. **Finance administration**
   - [ ] In Settings, view account hierarchy; verify system accounts reject code/type/parent/active changes and that custom parent cycle/duplicate code attempts fail. Create/edit a custom account if desired.
   - [ ] View fiscal periods; create/edit an open period with non-overlapping dates; attempt to edit a closed period, close a period while a newer open period exists, and reopen a period that would overlap another (must conflict). Verify close/reopen and audit metadata.

9. **Backup, restore and localization/RTL**
   - [ ] Configure backup directory/policy and run a verified backup; confirm both `<backup>` and `<backup>.media` sidecar exist. If `Backup:EncryptionKey` is configured, verify key-required restore and encrypted media sidecar.
   - [ ] Restore the backup in a controlled demo copy; verify database, product images under `media/` and audit history restore. Do not run restore against live client data without a pre-restore safety backup.
   - [ ] Switch to Urdu and Sindhi: verify RTL layout, localized labels/messages/category/payment-method names, bundled Noto font rendering, and printable HTML direction.

## 4. Manual and hardware acceptance checklist (blocked until executed on target environment)

These items are intentionally not claimed as verified in the current environment:

- [ ] Fresh Windows 10/11 target machine install/launch using the published package/launcher, including service/startup behavior and clean database readiness.
- [ ] Full manual GUI smoke of every page/control listed above at target screen resolution(s), English/Urdu/Sindhi switching with loaded data, RTL layout, and no clipped/overlapping controls.
- [ ] Manual Urdu/Sindhi shaping check using bundled `NotoNastaliqUrdu-Variable.ttf` / `NotoNaskhArabic-Variable.ttf` on target Windows fonts/printing stack.
- [ ] Real receipt printer (58/80 mm) and A4 printer output for receipts, statements and end-of-day HTML, including right-to-left shaping and paper/legibility checks.
- [ ] Separate-machine backup/restore drill including `.media` sidecar and encrypted-backup key handling; confirm product images display after restore.
- [ ] Genuine second-machine non-loopback access rejection (`403 loopback_only`) and startup rejection when configured with a non-loopback URL.
- [ ] Multi-terminal/LAN stress and security review — deferred until LAN/TLS/device-trust/rate-limiting mode is explicitly approved and implemented.
- [ ] Physical hardware integration certification for scanner/weighing scale/barcode label printer — future/out of current scope.

## 5. Known deferred/blocked items to state clearly in the demo

- Secure LAN/TLS/device-trust/rate-limiting and genuine two-machine LAN mode.
- Cloud sync/conflict handling and PostgreSQL migration strategy (`Sync*` tables dormant).
- Physical print transport (Windows spooler/ESC-POS) beyond durable templates/rendered payloads and printable HTML files.
- Automatic period-end closing/retained-earnings entries, opening-balance import, explicit party/category soft-delete UI and shared category/discount report detail.
- Production accounting/tax sign-off beyond approved demo defaults; older admin audit actions with summary-only payloads; cross-row SQLite triggers beyond the 46 currently enforced.

## 6. Demo sign-off record

| Item | Result / evidence | Date | Verified by |
|---|---|---|---|
| Automated restore/build/test (132 tests) |  |  |  |
| Users & permissions page + demo fixture smoke |  |  |  |
| Manual GUI/RTL/font smoke | Pending target hardware |  |  |
| Receipt/A4 print output | Pending hardware |  |  |
| Backup/restore separate-machine drill | Pending target environment |  |  |
| Installer/service startup | Pending target environment |  |  |
| Client demo acceptance |  |  |  |

Any failure found during manual/hardware acceptance should be logged with severity, affected module/file, observed vs expected behavior, correction, and corrected/tested status in `KNOWN_ISSUES.md`/`AUDIT_REPORT.md`.
