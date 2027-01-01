# Deployment

## Local single-computer deployment

The supported deployment is one Windows computer running the ASP.NET Core API and Avalonia desktop client. The API binds to `127.0.0.1:5187` by default and owns all SQLite access. The desktop communicates with the API over loopback HTTP; it does not open the database file.

1. Install the .NET 10 runtime/SDK appropriate to the published build.
2. Start `src/KiryanaPOS.Api` and wait for migrations and baseline seeding to finish.
3. Start `src/KiryanaPOS.Desktop`.
4. Complete first-run Owner setup and save the credentials securely.
5. Create cashier accounts and grant only the permissions required for their duties.

## Portable Windows publish package

From a development checkout, run `scripts\Publish-Windows.ps1`. It publishes API and desktop folders into `artifacts\windows-x64` by default. The target PC needs the .NET 10 runtime. Copy that folder to the target PC and run `Install-KiryanaPOS.ps1` once. The installer creates a current-user Start menu shortcut and keeps the database in the API `App_Data` directory when a later package is copied over the same installation.

Launch KiryanaPOS from the Start menu or run `Start-KiryanaPOS.ps1` in the package. The launcher checks the local API readiness endpoint, starts the API hidden if needed, waits for migrations and seed data, and then opens the desktop application. The API remains on loopback at port 5187.

The API creates the configured database under its content root. Keep `App_Data` and logs in an access-controlled local directory. Product images are stored as local files under the SQLite database directory in `media/{storeN}/{productN}/{imageIdN}.{ext}`. Application backups capture both the SQLite database and a matching `.media` ZIP sidecar of that directory, so keep the database and its sidecar together and include the whole `App_Data` directory (database, `backups`, `media`) in OS-level backups. Preserve a tested copy of the database and media before applying manual migrations or operating-system maintenance.

Backup policy is configuration-driven under `Backup:*` in `src/KiryanaPOS.Api/appsettings.json`: `Directory` (default `backups`), `ScheduleEnabled`, `ScheduleIntervalMinutes`, `RetentionDays`, `RetentionCount` and optional `EncryptionKey` (AES-256-GCM). Leave `EncryptionKey` empty for unencrypted local backups or set a strong passphrase stored separately from backup files; encrypted backups require that key for restore. Each backup has the database file plus a matching `<backup-file>.media` archive (encrypted with the same key when configured); retention deletes both together, and restore validates/extracts the media archive and replaces the local `media/` tree atomically. Keep both files together when copying backups. Retention protects pre-restore safety backups. Verify scheduled/encrypted backup and restore on a copy before production use; verify product image files are present after any restore or machine move.

## LAN status

LAN client deployment is not supported yet. The API binds to `127.0.0.1:5187`, startup rejects non-loopback configured URLs and runtime requests from non-loopback remote addresses return `403 loopback_only`. Do not change the binding to a LAN interface. TLS, device trust enforcement, network rate limiting, concurrent terminal acceptance and connection recovery remain unfinished.

## Release checks

Build with `dotnet build KiryanaPOS.sln -c Release`; run the full suite with `dotnet test KiryanaPOS.sln -c Release` (currently 43 unit + 89 integration = 132 tests). Record exact results in `docs/TEST_RESULTS.md`. Printer output, target-hardware backup/restore drill (including the media archive), GUI/RTL/bundled-font shaping smoke, genuine two-machine non-loopback rejection and published-package launch checks must be recorded separately before release using `docs/DEMO_CHECKLIST.md`.
