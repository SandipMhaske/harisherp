# Contributing to HarishERP

Thanks for helping improve HarishERP. The project is an India-focused, self-hosted ERP and is under active development.

## Before you start

- Open an issue to discuss larger features or breaking changes before writing code.
- Keep pull requests focused on one change and include tests where behavior changes.
- Follow the existing project structure, naming and patterns in the surrounding code.
- Be respectful and constructive in issues and reviews.

## Development setup

Prerequisites and local setup are in `README.md`. In short you need the .NET 10 SDK, Node.js 20+, SQL Server (LocalDB or Express works for development), `sqlcmd` and the EF CLI.

Typical checks:

```powershell
dotnet test src/backend/HarishERP.slnx
dotnet test src/authserver/HarishERP.AuthServer.slnx
npm --prefix src/frontend/harisherp test -- --watch=false --browsers=ChromeHeadless
npm --prefix src/frontend/harisherp run build
npm --prefix src/frontend/harisherp run build:salesman
npm --prefix src/frontend/harisherp run build:delivery
```

`deployment/scripts/verify-all.ps1` runs the main local checks and stores logs under `artifacts/verification`.

## Database changes

Entities and EF Core migrations are the source of truth. If you change the model:

1. Add an EF Core migration for the affected context.
2. Keep raw migration SQL idempotent and safe to apply in a batch (use dynamic SQL for batches that reference objects or columns created earlier in the same batch).
3. Regenerate the SQL deploy scripts:

   ```powershell
   powershell -ExecutionPolicy Bypass -File database/scripts/export-idempotent-sql.ps1
   ```

4. Apply the relevant script twice to a scratch database to confirm it is idempotent.

Do not edit generated `database/migrations/*.sql` files by hand; change the migration and regenerate them.

## Do not commit

- Secrets, API keys, passwords, JWT keys, certificates (`.pfx`, `.pem`, keys) or `.env` files.
- `appsettings.Development.json` files or other machine-specific local settings.
- Real customer or business data, database backups, uploads, logs, exports or production configuration.
- Proprietary SaaS control-plane code or internal business documents.

Use placeholders and synthetic test data instead. If you find a secret or real data in the repository, report it privately as described in `SECURITY.md`.

## Code and documentation style

- Match the conventions of the file you are editing.
- Keep changes small and avoid introducing new dependencies unless they are necessary.
- User-facing docs should be written for operators and contributors: explain prerequisites, commands and constraints plainly.
- Update the relevant README or deployment note when you change setup, configuration or deployment behavior.

## Licensing and sign-off

HarishERP's open-source core is licensed under the Apache License 2.0. By submitting a contribution you confirm that you have the right to submit it and agree that it is licensed under Apache-2.0.

Sign off your commits with the Developer Certificate of Origin (`git commit -s`). No separate Contributor License Agreement is currently required; the project may update contribution terms for future contributions as governance evolves.
