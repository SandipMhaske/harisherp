param(
  [string]$Database = "HarishERP_Dev",
  [string]$ConfirmReset = "",
  [string]$Server
)
$ErrorActionPreference = "Stop"
if ($ConfirmReset -ne "YES") { throw "Refusing to reset DB. Pass -ConfirmReset YES (DESTROYS DEV DB DATA)." }
. (Join-Path $PSScriptRoot "env.ps1")
Import-HarishEnv
if (-not $Server) { $Server = Require-Env "HARISHERP_SQL_SERVER" }
$server = $Server
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
Write-Host "Resetting $Database on $server..."
sqlcmd -S $server -Q "IF DB_ID('$Database') IS NOT NULL BEGIN ALTER DATABASE [$Database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$Database]; END; CREATE DATABASE [$Database];" -b
dotnet ef database update --project "$root/src/backend/HarishERP.Infrastructure/HarishERP.Infrastructure.csproj" --startup-project "$root/src/backend/HarishERP.Api/HarishERP.Api.csproj" --context AppDbContext --connection "Server=$server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True;"
Write-Host "Done. Re-apply tenant seed/config as needed."
