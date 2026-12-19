# Windows deployment - HarishERP (.NET 10 + SQL Server)

## Prerequisites

- .NET 10 SDK/runtime and Node.js 20+ on the build machine; .NET 10 runtime on the server.
- SQL Server 2019+, SQL Server Express or LocalDB. LocalDB is per-user and cannot accept LAN connections; use SQL Server Express or higher when the salesman or delivery apps must reach the API over the LAN.
- `sqlcmd` on the machine applying the database scripts.

## Build and install

1. Build the release bundle:

   ```powershell
   powershell -ExecutionPolicy Bypass -File deployment\scripts\publish.ps1 -Package
   ```

   The bundle is written to `deployment\out` (and zipped under `artifacts\releases` with `-Package`). It contains the tenant API, AuthServer, the `web`, `web-salesman` and `web-delivery` frontend builds, the idempotent SQL scripts and the release documentation.

2. Preview and run the Windows installer from an elevated PowerShell:

   ```powershell
   powershell -ExecutionPolicy Bypass -File deployment\scripts\install.ps1 -WhatIf
   powershell -ExecutionPolicy Bypass -File deployment\scripts\install.ps1
   ```

   `install.ps1` copies the release to `C:\HarishERP`, creates the tenant and AuthServer databases if missing, applies the SQL scripts, writes the service configuration as machine environment variables and registers the two Windows services. It uses Windows authentication and runs the services as `NT AUTHORITY\SYSTEM`; for a remote SQL Server, create the login/connection strings yourself and start the services manually.

3. Set the production environment values listed in `deployment\.env.example`. Required values include the public app URL, OpenIddict signing and encryption certificate paths/passwords, and a strong `Jwt__Key` of at least 32 characters shared by the tenant API and AuthServer. Never commit real secret values or `.pfx` files.

   Database setup and manual script application are covered in `database/README.md`.

4. Serve the frontend folders over HTTPS through IIS or nginx and reverse-proxy:

   - `/api` and `/hubs` -> tenant API (`http://127.0.0.1:5000` by default)
   - `/auth-api` -> AuthServer (`http://127.0.0.1:5001` by default), with the prefix stripped
   - API and AuthServer bind to localhost only; do not expose them directly.

5. Verify the deployment with `GET /health` on the tenant API and AuthServer, then run a smoke login, one invoice print/PDF export, one report export, one trash/restore round-trip and one recurring invoice generation.

## Backups (operator-run)

Application data lives in SQL Server. There is no in-app backup button or restore endpoint. Backups are a server-operator task so no client can choose a path or trigger a destructive restore.

Schedule a nightly SQL Agent job or Windows Task that writes to a directory whose ACL grants write access only to the SQL service account and read access to the backup operator. For example:

```sql
BACKUP DATABASE [HarishERP]
  TO DISK = 'C:\HarishERP-Backups\HarishERP_FULL.bak'
  WITH INIT, CHECKSUM;
```

LocalDB and Express do not support `COMPRESSION`; enable it on Standard or Enterprise where supported.

To back up all configured databases and the uploads directory together, use the operator script:

```powershell
powershell -File deployment\scripts\backup-databases.ps1 -WhatIf
powershell -File deployment\scripts\backup-databases.ps1
```

It backs up the tenant database (`-TenantDatabases`, default `HarishERP`), every `AuthServer*` database found on the SQL Server instance and archives `src\backend\HarishERP.Api\uploads` if present. Files are written to `deployment\backups` by default, or to `HARISHERP_BACKUP_DIR` when set. `-WhatIf` prints the targets without creating files.

Keep more than one day of backups if needed. Copy `.bak` and upload archives to encrypted offsite storage; retain at least the last 30 days and periodically verify the copy is readable.

Never put `appsettings.json`, JWT keys, password/TOTP hashes, refresh tokens, `.env` files or certificate private keys in a backup bundle or user-facing export.

## Restore drill (run before go-live, then periodically)

1. Stop the API and AuthServer so no writes can land during the drill.
2. Take a backup of the current databases.
3. Restore the chosen backup to a different database name, for example:

   ```sql
   RESTORE DATABASE [HarishERP_RestoreTest]
     FROM DISK = 'C:\HarishERP-Backups\HarishERP_FULL.bak'
     WITH MOVE 'HarishERP' TO 'C:\HarishERP-Backups\HarishERP_RestoreTest.mdf',
          MOVE 'HarishERP_log' TO 'C:\HarishERP-Backups\HarishERP_RestoreTest.ldf',
          REPLACE;
   ```

   The restore and count check can also be run with:

   ```powershell
   powershell -File deployment\scripts\verify-backup.ps1 -BackupFile 'C:\HarishERP-Backups\HarishERP_FULL.bak'
   ```

   `verify-backup.ps1` restores to a scratch database, compares `JournalEntries`, `JournalLines` and `Invoices` with the source database and drops the scratch database in `finally`. `-WhatIf` prints the SQL without restoring.

4. Verify that the counts match the pre-drill counts and spot-check one invoice's totals against its printed/PDF copy. Restore any required upload attachments from the backup archive.
5. Drop the test database, record the date, backup file, counts and operator in your operations log, and restart the API and AuthServer only after the drill is signed off.

Restoring the live production database is an operator action using the same `RESTORE` command; it is deliberately not exposed through the API.

## Operator sign-off (fill before production)

| Decision / control | Agreed value | Owner | Date |
|---|---|---|---|
| RPO / RTO | ________ | ________ | ________ |
| Full / differential / log backup cadence | ________ | ________ | ________ |
| Offsite copy location and readability check | ________ | ________ | ________ |
| Backup and audit retention period | ________ | ________ | ________ |
| Secret rotation cadence (JWT, OpenIddict, DB credentials) | ________ | ________ | ________ |
| Backup/restore failure alerting | ________ | ________ | ________ |
| Restore drill: date, backup file, counts, operator | ________ | ________ | ________ |
| Print/PDF golden baseline | ________ | ________ | ________ |
| Load and security test evidence | ________ | ________ | ________ |
