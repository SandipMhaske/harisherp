# Docker Compose development stack

`docker-compose.yml` runs the full local stack:

- `sqlserver`: SQL Server 2022 Express, internal network only (no host port 1433).
- `authserver`: AuthServer with Development keys, seeded OpenIddict clients and the Admin UI.
- `harisherp-api`: tenant API with uploads on the `harishuploads` volume (`/data/uploads`).
- `web`: nginx serving the ERP, salesman and delivery SPAs and reverse-proxying `/api`, `/hubs`, `/auth-api`, `/connect`, `/.well-known` and `/Admin`.

> **Development/demo only.** It serves HTTP, runs both apps in `Development`, uses development OpenIddict signing keys that rotate on every AuthServer restart, and uses the SQL `SA` account on the internal network. It is not a production deployment; use `deployment/windows/README.md` for production and see `SECURITY.md`.

## Run

1. Copy the example environment file to the repository root and replace the passwords/keys for anything shared:

   ```powershell
   Copy-Item deployment\docker\.env.example .env
   ```

   `HARISHERP_SA_PASSWORD` must meet SQL Server's complexity rules. `HARISHERP_APP_ORIGIN`, `HARISHERP_SALESMAN_ORIGIN` and `HARISHERP_DELIVERY_ORIGIN` must match the URLs opened in the browser so OpenIddict redirect URIs, CORS and SSO discovery agree.

2. Build and start:

   ```powershell
   docker compose up --build -d
   docker compose ps
   ```

   The first build also compiles the three Angular apps.

3. Open the apps:

   - ERP: `http://localhost:8080`
   - Salesman: `http://localhost:8081`
   - Delivery: `http://localhost:8082`

4. Create the first Owner in AuthServer (first run only; password policy: at least 8 characters with a digit and a lowercase letter):

   ```powershell
   Invoke-RestMethod http://localhost:8080/auth-api/api/auth/setup -Method POST -ContentType application/json `
     -Body (@{ username='owner'; password='<your-password>'; email='owner@example.com'; name='Owner' } | ConvertTo-Json)
   ```

   The tenant legacy `/api/auth/setup` route is mocked to `404` by nginx in this stack.

## Data and cleanup

- SQL data lives in the `harishsql_data` volume; attachments live in `harishuploads`. Neither is scheduled for backup here; for a disposable local environment, reset both with `docker compose down -v`.
- `docker compose down` stops the stack and keeps the volumes.
- Rebuild after dependency or source changes with `docker compose up --build -d`.
- If you change the published origins, update `.env` and restart `authserver` (it re-syncs the SPA redirect URIs from configuration on startup).
