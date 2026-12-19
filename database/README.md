# Database deployment

HarishERP keeps EF Core entities and migrations as the model source and ships idempotent SQL scripts as the database-first deploy path.

## Layout
- `database/migrations/` - generated, idempotent deploy scripts (`tenant.sql`, `authserver.sql`). Regenerate after schema changes.
- `database/scripts/` - SQL script export helper.

## Prerequisites
- SQL Server 2019 or later, or SQL Server Express LocalDB. The scripts use `CREATE OR ALTER`, `SESSION_CONTEXT`, and filtered indexes.
- `sqlcmd` on the machine applying the scripts.
- A login that can create tables, indexes, triggers, and stored procedures in each target database.
- Regenerating scripts needs the .NET 10 SDK and `dotnet ef` tools. Applying them does not.

## Regenerate SQL (after model/migration changes)
```powershell
powershell -ExecutionPolicy Bypass -File database/scripts/export-idempotent-sql.ps1
```
The script supplies throwaway design-time configuration values and does not connect to a database or read local secrets.

## Apply SQL (database-first deploy)
Each script owns its own database: `tenant.sql` for the tenant ERP database and `authserver.sql` for the AuthServer database. They can live on the same SQL Server instance or on separate instances, and the scripts can be applied in any order after the empty databases exist.

Before starting the APIs, turn off EF auto-migration (`Database__AutoMigrate=false`, or `"Database": { "AutoMigrate": false }` in appsettings). Then create the empty databases and apply the scripts:

```powershell
# Adjust -S and authentication (-E for Windows auth, or -U/-P for SQL auth) for your server.
sqlcmd -S "(localdb)\mssqlLocalDB" -E -b -I -Q "IF DB_ID(N'HarishERP') IS NULL CREATE DATABASE [HarishERP]; IF DB_ID(N'AuthServer_Dev') IS NULL CREATE DATABASE [AuthServer_Dev];"

# Tenant ERP schema (118 tables, 51 migrations)
sqlcmd -S "(localdb)\mssqlLocalDB" -E -b -I -d HarishERP -i database/migrations/tenant.sql

# AuthServer schema (15 tables, 4 migrations)
sqlcmd -S "(localdb)\mssqlLocalDB" -E -b -I -d AuthServer_Dev -i database/migrations/authserver.sql
```

Keep `-b` so `sqlcmd` exits non-zero on the first SQL error, and `-I` so `QUOTED_IDENTIFIER` is on for filtered indexes.

The scripts are idempotent: every migration is wrapped in an `IF NOT EXISTS` check against `__EFMigrationsHistory`, so rerunning a script skips already-applied migrations. Scripts work on both fresh databases and databases already managed by EF Core migrations.

The APIs still seed required reference data and roles on startup; `Database:AutoMigrate=false` only skips schema migration. Keep the default `AutoMigrate=true` for developer machines that do not apply SQL manually.

## Smoke check
After applying, these counts confirm the schema and migration history are complete:

```sql
-- Expected: tenant 118 tables / 51 migrations, AuthServer 15 tables / 4 migrations
SELECT COUNT(*) AS tables FROM sys.tables;
SELECT COUNT(*) AS migrations FROM [__EFMigrationsHistory];
```

## Reverse-engineer (inspect existing DB)
```powershell
dotnet ef dbcontext scaffold "Server=(localdb)\mssqlLocalDB;Database=HarishERP;Trusted_Connection=True;TrustServerCertificate=True" Microsoft.EntityFrameworkCore.SqlServer --project src/backend/HarishERP.Infrastructure --startup-project src/backend/HarishERP.Api --context-dir Persistence/Scaffolded --output-dir Persistence/Scaffolded/Entities --force
```
Scaffold output is reference only; do not wire it into the runtime unless intentionally replacing the model.

## Rules
- Tenant business schema source: `src/backend/HarishERP.Domain/Entities` + `AppDbContext`.
- AuthServer schema source: `src/authserver/HarishERP.AuthServer.Api/Data` + `AuthDbContext`.
- Add EF migrations for model changes, then regenerate the SQL scripts.
