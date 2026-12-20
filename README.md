# HarishERP

HarishERP is a self-hosted, India-focused ERP covering GST invoicing, purchases, inventory, receipts, expenses, double-entry accounting, HR/payroll, delivery and field sales.

> **Status:** active development, not production-signed-off. No RPO/RTO or production-readiness claim is made. Backups are operator-run SQL backups; there is no in-app backup or restore endpoint. OCR is not implemented. E-invoice and e-way bill endpoints are disabled until a signed GSP/NIC adapter is configured; local reference numbers are not filings. UPI support generates a local reference/QR only. E-mail, SMS, WhatsApp and push adapters require gateways and credentials, and live delivery has not been verified.
>
> The hosted SaaS control plane (tenant provisioning, subscriptions, billing and platform administration) is separate proprietary software and is not part of this repository or the open-source core.

## Supported deployment model

The open-source core supports **one tenant per HarishERP instance and tenant database**, with one AuthServer instance for that tenant. To serve multiple customers, run a separate HarishERP instance, AuthServer instance and SQL databases for each customer behind your own per-customer hostname or port.

Shared-database multi-tenancy (`Tenancy:SharedDatabase`), multi-tenant SaaS hosting from one application instance and the platform control plane are not part of the open-source core. Both the tenant API and AuthServer refuse to start when `Tenancy:SharedDatabase=true` is configured.

## Modules

- Clients, products, batches/expiry, godowns and stock moves
- GST billing: tax invoice, proforma, credit note, bill of supply, composition and delivery challan; printing and PDF export
- Purchases, purchase orders, expenses, receipts and client credit allocation
- Double-entry accounting journal posted in the same database transaction as the business action; trial balance, ledger, profit and loss, balance sheet and year-end close
- Orders, returns, delivery management, recurring invoices and reports
- HR and payroll foundations, branches, compliance fields and reference data
- Role- and permission-based access, TOTP two-factor authentication, recovery codes, audit logging and in-app notifications
- Separate mobile-first salesman and delivery apps
- Offline cache/sync queue in the main app and a push-only service worker for Web Push notifications

## Tech stack

| Layer | Technology |
|---|---|
| Tenant API | ASP.NET Core **.NET 10**, EF Core, SQL Server (`src/backend`) |
| AuthServer | ASP.NET Core **.NET 10**, Identity, OpenIddict 5 (`src/authserver`) |
| Frontends | Angular 21: ERP app, salesman app and delivery app (`src/frontend/harisherp`) |
| Realtime | ASP.NET Core SignalR hub at `/hubs/erp` |
| Database | SQL Server (LocalDB, Express or full) with EF Core migrations and idempotent SQL scripts |
| Deployment | Windows/IIS scripts (installer, proxy samples, backups), local Docker Compose development stack (not production-signed-off) |

## Project layout

```text
src/
  backend/        Tenant API (Api, Application, Domain, Infrastructure, Tests)
  authserver/     AuthServer (Api, Tests)
  frontend/
    harisherp/    Angular workspace for the ERP, salesman and delivery apps
database/         Idempotent SQL deploy scripts and export helper
deployment/       Publish/install/backup scripts and deployment notes
```

## Getting started (local)

Prerequisites: **.NET 10 SDK**, **Node.js 20+**, **SQL Server LocalDB or Express** (`(localdb)\mssqlLocalDB`), **sqlcmd**, and the EF CLI (`dotnet tool install -g dotnet-ef`).

1. Copy the local config templates and fill in machine-specific values:

   ```powershell
   Copy-Item deployment\.env.example deployment\.env
   Copy-Item src\frontend\harisherp\.env.example src\frontend\harisherp\.env
   Copy-Item deployment\config\api.appsettings.Development.example.json src\backend\HarishERP.Api\appsettings.Development.json
   Copy-Item deployment\config\authserver.appsettings.Development.example.json src\authserver\HarishERP.AuthServer.Api\appsettings.Development.json
   ```

   The example files contain local-only values (LocalDB connection strings, a shared development JWT key, localhost AuthServer issuer and CORS origins); adjust them for your machine and keep the copied `appsettings.Development.json` and `.env` files out of version control. Committed `appsettings.json` files contain no secrets or URLs. Production startup refuses missing or placeholder keys (or keys shorter than 32 characters).

2. Start LocalDB and apply migrations (or apply the scripts in `database/README.md`):

   ```powershell
   sqllocaldb start MSSQLLocalDB

   dotnet ef database update --project src/backend/HarishERP.Infrastructure `
       --startup-project src/backend/HarishERP.Api

   dotnet ef database update --project src/authserver/HarishERP.AuthServer.Api `
       --connection "Server=(localdb)\mssqlLocalDB;Database=AuthServer_Dev;Trusted_Connection=True;TrustServerCertificate=True"
   ```

3. Run the services in separate terminals:

   ```powershell
   # Tenant API -> http://localhost:5100
   dotnet run --project src/backend/HarishERP.Api

   # AuthServer -> http://localhost:5101
   dotnet run --project src/authserver/HarishERP.AuthServer.Api

   # Tenant frontend -> http://localhost:4200
   npm --prefix src/frontend/harisherp ci
   npm --prefix src/frontend/harisherp start
   ```

   Other frontend apps:

   ```powershell
   npm --prefix src/frontend/harisherp run start:salesman   # http://localhost:4201
   npm --prefix src/frontend/harisherp run start:delivery   # http://localhost:4202
   ```

   Ports match `src/frontend/harisherp/proxy.conf.js`: `/api` and `/hubs` proxy to `5100`; `/auth-api`, `/connect`, `/.well-known` and `/Admin` proxy to `5101`. Targets can be overridden with `API_PROXY_TARGET` and `AUTH_PROXY_TARGET` in `src/frontend/harisherp/.env`.

4. Create an Owner account (no default password exists). Password policy is minimum 8 characters with at least one digit and one lowercase letter. The frontend authenticates against **AuthServer**, so on a fresh database call first-run setup there (anonymous, first-run only; returns `409` if any user exists):

   ```powershell
   Invoke-RestMethod http://localhost:5101/api/auth/setup -Method POST -ContentType application/json `
     -Body (@{ username='erpuser1'; password='<your-password>'; email='owner@example.com'; name='Owner' } | ConvertTo-Json)
   ```

   The tenant API's legacy `POST /api/auth/setup` is enabled only in Development and Test for compatibility and returns `404` in Production. To copy users from an existing tenant database into AuthServer, run `deployment\scripts\migrate-tenant-users-to-authserver.sql`. `Jwt:Key` must match between the tenant API and AuthServer.

## Tests

```powershell
dotnet test src/backend/HarishERP.slnx
dotnet test src/authserver/HarishERP.AuthServer.slnx
npm --prefix src/frontend/harisherp test
npm --prefix src/frontend/harisherp run test:e2e
npm --prefix src/frontend/harisherp run build:salesman
npm --prefix src/frontend/harisherp run build:delivery
```

Use `--browsers=ChromeHeadless` with the frontend test command when no browser window is wanted. Backend tests start the API in-process against the configured tenant database and require the local config from step 1 plus the schema from step 2; point `ConnectionStrings__Default` at a scratch database before running them if you want to keep development data untouched. Playwright E2E resets its own isolated `HarishERP_E2E` and `HarishERP_AuthServer_E2E` databases (any existing databases with those names are dropped and recreated), so fill in the `E2E_OWNER_*` placeholders in `src/frontend/harisherp/.env` first. See `deployment/scripts/verify-all.ps1` for the local verification runner.

## Deployment and operations

- Database deployment and SQL script regeneration: `database/README.md`
- Windows/IIS deployment, installer (Windows services with recovery, generated PFX certificates, optional owner seed and daily backup task), IIS site helper (`configure-iis.ps1`), install verifier (`verify-install.ps1`), remote SQL authentication, reverse-proxy samples (`deployment/iis/web.config`, `deployment/nginx/harisherp.conf`), backups and restore drills: `deployment/windows/README.md`
- Release checklist and versioning: `VERSION`, `CHANGELOG.md`, `deployment/RELEASE-CHECKLIST.md`; pre-release gate: `deployment/scripts/verify-all.ps1`
- CI/CD flow (test auto-deploy, manual staging/UAT/production promotion of the same ZIP): `.github/workflows/`
- Local Docker Compose development stack (SQL Server, AuthServer, tenant API and all three SPAs): `deployment/docker/README.md`
- AuthServer deployment: `deployment/authserver/README.md`

## Contributing and security

- Contribution guidelines: `CONTRIBUTING.md`
- Reporting vulnerabilities: `SECURITY.md`

## License

The open-source core is licensed under the **Apache License 2.0**. See `LICENSE`. The proprietary SaaS control plane and any separately offered commercial services are not licensed under Apache 2.0.
