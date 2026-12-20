# Windows deployment - HarishERP (.NET 10 + SQL Server)

## Prerequisites

- .NET 10 SDK/runtime and Node.js 20+ on the build machine; .NET 10 runtime on the server.
- SQL Server 2019+, SQL Server Express or LocalDB. LocalDB is per-user and cannot accept LAN connections; use SQL Server Express or higher when the salesman or delivery apps must reach the API over the LAN.
- `sqlcmd` on the machine applying the database scripts.
- For IIS hosting: IIS, URL Rewrite 2.1, Application Request Routing (ARR) 3.0 and the WebSocket Protocol feature, plus a TLS certificate (or generate a self-signed one for a test host with `configure-iis.ps1 -GenerateSelfSignedCertificate`). `install.ps1` does not install IIS or those modules or download them.

## Deployment scope

One HarishERP deployment serves one tenant: one tenant database and one AuthServer database per installed instance. Multi-tenant hosting from one instance is not supported, and shared-database isolation (`Tenancy:SharedDatabase=true`) is rejected at startup by both services. To serve multiple customers from one machine, give each its own server or fully isolated install with separate databases and service environment.

## Build and install

1. Build the release bundle:

   ```powershell
   powershell -ExecutionPolicy Bypass -File deployment\scripts\publish.ps1 -Package
   ```

   The bundle is written to `deployment\out` (and zipped under `artifacts\releases` with `-Package`). It contains the tenant API, AuthServer, the `web`, `web-salesman` and `web-delivery` frontend builds, the idempotent SQL scripts, the backup script and proxy samples, and the release documentation.

2. Preview and run the Windows installer from an elevated PowerShell:

   ```powershell
   powershell -ExecutionPolicy Bypass -File deployment\scripts\install.ps1 -WhatIf
   powershell -ExecutionPolicy Bypass -File deployment\scripts\install.ps1
   ```

   What it does:
   - Copies the release to `C:\HarishERP`, creates the tenant and AuthServer databases if missing, applies the SQL scripts and writes the service configuration as machine environment variables.
   - Registers and starts `HarishERP.Api` and `HarishERP.AuthServer` directly with `dotnet.exe` (no `cmd.exe` wrapper); both apps call `AddWindowsService()`. Services have a crash-recovery policy (restart after 5s, then 15s, reset after 24h) and run as `NT AUTHORITY\SYSTEM` by default.
   - SQL access uses Windows authentication by default, which requires the SQL instance to accept the local `SYSTEM`/machine account (typical for local SQL Express/Standard). For a remote SQL Server or SQL logins, pass `-SqlUser` and `-SqlPassword` (or `HARISHERP_SQL_USER` / `HARISHERP_SQL_PASSWORD`); the login must already exist and be able to create/grant access to both databases.
   - Generates self-signed OpenIddict signing and encryption PFX certificates under `C:\HarishERP\certs` (folder ACL restricted to SYSTEM/Administrators, random passwords stored in machine environment variables, `-CertificateYears` default 3) when `-SigningCertPath` / `-EncryptionCertPath` are omitted. Supply existing PFX paths and passwords (or `OPENIDDICT_*_CERT_PATH` / `OPENIDDICT_*_CERT_PASSWORD`) to use your own certificates; existing generated certificates are reused on reinstall, and `-RotateKeys` only rotates the JWT/OpenIddict secrets, not the certificates.
   - Polls `GET /health` on both services for up to 60 seconds.
   - Seeds the first AuthServer Owner through `POST /api/auth/setup` when `-OwnerUsername` and `-OwnerPassword` (or `HARISHERP_OWNER_USERNAME` / `HARISHERP_OWNER_PASSWORD`, with optional email/name) are supplied; it skips if an owner already exists. Otherwise seed it with `deployment\scripts\seed-erpuser1.ps1`.
   - Registers the daily `HarishERP-DailyBackup` task (`-BackupTime`, default `02:00`; `-SkipBackupSchedule` to skip) and, with `-ConfigureFirewall`, adds the inbound TCP 443 firewall rule for `HarishERP HTTPS`.
   - It does not install or download IIS, URL Rewrite/ARR or configure HTTPS bindings; after installing those prerequisites, run `configure-iis.ps1` (or configure IIS/nginx manually) in step 3 using the shipped proxy configs and your TLS certificate.

3. Serve the frontend folders over HTTPS through IIS or nginx and reverse-proxy:
   - `/api` and `/hubs` -> tenant API (`http://127.0.0.1:5000` by default)
   - `/auth-api` -> AuthServer (`http://127.0.0.1:5001` by default), with the prefix stripped
   - `/connect`, `/.well-known` and `/Admin` -> AuthServer (`http://127.0.0.1:5001` by default), path unchanged
   - API and AuthServer bind to localhost only; do not expose them directly.
   - Set `OpenIddict__Issuer` to the public HTTPS app origin (for example `https://erp.example.com`) and keep `OpenIddict__SpaRedirectUris__0` at `<app origin>/auth/callback`, so SSO discovery, redirects and tokens all use the proxied origin; `install.ps1` sets these from `-AppUrl` (or `HARISHERP_APP_URL`) and points `AuthServer__JwksUrl` at the AuthServer loopback `/.well-known/jwks` endpoint so token validation does not depend on public DNS/TLS hairpinning. Database setup and manual script application are covered in `database/README.md`; never commit real secret values or `.pfx` files.
   - Ready-made proxy configs are in `deployment\iis\web.config` (copy into each SPA site root; requires URL Rewrite, ARR and the WebSocket Protocol feature; allow the `HTTP_X_FORWARDED_PROTO` server variable as described in the file) and `deployment\nginx\harisherp.conf` (adjust root and TLS paths).
   - On IIS, an elevated `configure-iis.ps1` can copy `web.config`, allow the forwarded-proto variable, enable ARR proxying, create the app pool and site, add the HTTPS binding and attach the certificate. Run it once per SPA with a distinct host name or port, for example `powershell -ExecutionPolicy Bypass -File deployment\scripts\configure-iis.ps1 -App web -HostName erp.example.com -CertificateThumbprint <thumbprint>`, then repeat with `-App web-salesman` and `-App web-delivery` using their own host names or ports. Pass `-GenerateSelfSignedCertificate` only for a test host; clients must trust it. When serving additional origins, add each origin and `<origin>/auth/callback` to `Cors__AllowedOrigins__n` and `OpenIddict__SpaRedirectUris__n` / `OpenIddict__SpaPostLogoutRedirectUris__n` as well. Nginx sites remain a manual edit of the sample config.
   - Loopback proxies are trusted by both APIs automatically. If the proxy is on another host or container, set its address on both services, for example `ForwardedHeaders__KnownProxies__0=10.0.0.5` or `ForwardedHeaders__KnownNetworks__0=10.0.0.0/8`, so `X-Forwarded-Proto` is honored and cookies stay `Secure`.

4. Verify the deployment with the verifier script and smoke-test the apps:

   ```powershell
   powershell -ExecutionPolicy Bypass -File deployment\scripts\verify-install.ps1 -AppUrl https://erp.example.com
   ```

   The verifier is read-only and exits `1` if a check fails. It checks installed files, machine environment values, OpenIddict PFX files/passwords, both Windows services and their `dotnet.exe` host and restart-recovery policy, local `/health` endpoints, uploads directory, the daily backup task, the optional firewall rule (warning unless `-RequireFirewall`), public discovery/JWKS and proxy routes (when `-AppUrl` is passed) and IIS HTTPS sites (use `-SkipIis` or `-SkipBackup` to skip those checks). Then run a smoke login, one invoice print/PDF export, one report export, one trash/restore round-trip and one recurring invoice generation.

## Backups (scheduled by install.ps1)

Application data lives in SQL Server and uploaded invoice/expense attachments live in `C:\HarishERP\api\uploads` (or `Attachments__Root`). There is no in-app backup button or restore endpoint. Backups are a server-operator task so no client can choose a path or trigger a destructive restore.

`install.ps1` registers a daily Windows Task named `HarishERP-DailyBackup` at `-BackupTime` (default `02:00`, pass `-SkipBackupSchedule` to skip) that runs the bundled operator script:

```powershell
powershell -File deployment\scripts\backup-databases.ps1 -WhatIf
powershell -File deployment\scripts\backup-databases.ps1
```

It backs up the tenant database (`-TenantDatabases`, default `HarishERP`), every `AuthServer*` database found on the SQL Server instance and archives the uploads directory. The uploads directory is `-UploadsDir` if passed, else the `Attachments__Root` machine variable, else `api\uploads` next to the script's install folder (`C:\HarishERP\api\uploads`), else the repo dev folder; if it does not exist the script warns and still backs up the databases. Files are written to `deployment\backups` by default, or to `HARISHERP_BACKUP_DIR` when set (the installed task passes `-OutputDir C:\HarishERP\backups`). `-WhatIf` prints the targets without creating files.

Write the backup directory to a location whose ACL grants write access only to the SQL service account and the backup task account and read access to the backup operator. A nightly SQL Agent job or Windows Task can also run a plain backup such as:

```sql
BACKUP DATABASE [HarishERP]
  TO DISK = 'C:\HarishERP-Backups\HarishERP_FULL.bak'
  WITH INIT, CHECKSUM;
```

LocalDB and Express do not support `COMPRESSION`; enable it on Standard or Enterprise where supported. That SQL-only command does not include the uploads archive, so prefer `backup-databases.ps1` when attachments are in use.

Keep more than one day of backups if needed. Copy `.bak` files and `attachments_*.zip` archives to encrypted offsite storage; retain at least the last 30 days and periodically verify the copy is readable. Test the restore task log and restore drill after installing.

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
