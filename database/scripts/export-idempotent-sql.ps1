param(
  [string]$Configuration = 'Debug'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$out = Join-Path $root 'database\migrations'
New-Item -ItemType Directory -Force -Path $out | Out-Null

# EF design-time hosts validate configuration even though `migrations script` does not connect to a database.
# These throwaway values keep script generation working without local secrets or appsettings.Development.json.
$designTimeEnv = @{
  ASPNETCORE_ENVIRONMENT = 'Development'
  Jwt__Key = '0123456789abcdef0123456789abcdef0123456789abcdef'
  AuthServer__Issuer = 'http://localhost:5001'
  AngularAppUrl = 'http://localhost:4200'
  ConnectionStrings__Default = 'Server=(localdb)\mssqlLocalDB;Database=HarishERP;Trusted_Connection=True;TrustServerCertificate=True'
  ConnectionStrings__AuthConnection = 'Server=(localdb)\mssqlLocalDB;Database=AuthServer_Dev;Trusted_Connection=True;TrustServerCertificate=True'
}
$savedEnv = @{}
foreach ($key in $designTimeEnv.Keys) {
  $savedEnv[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
}

$targets = @(
  @{ name = 'tenant'; project = 'src\backend\HarishERP.Infrastructure\HarishERP.Infrastructure.csproj'; startup = 'src\backend\HarishERP.Api\HarishERP.Api.csproj'; output = Join-Path $out 'tenant.sql' },
  @{ name = 'authserver'; project = 'src\authserver\HarishERP.AuthServer.Api\HarishERP.AuthServer.Api.csproj'; startup = 'src\authserver\HarishERP.AuthServer.Api\HarishERP.AuthServer.Api.csproj'; output = Join-Path $out 'authserver.sql' }
)

Push-Location $root
try {
  foreach ($key in $designTimeEnv.Keys) {
    Set-Item -Path "Env:$key" -Value $designTimeEnv[$key]
  }
  foreach ($target in $targets) {
    & dotnet ef migrations script --idempotent --configuration $Configuration --project $target.project --startup-project $target.startup --output $target.output
    if ($LASTEXITCODE -ne 0) {
      throw "dotnet ef migrations script failed for $($target.name) (exit $LASTEXITCODE)."
    }
  }
  Write-Host "Wrote idempotent SQL scripts to $out"
} finally {
  Pop-Location
  foreach ($key in $designTimeEnv.Keys) {
    if ($null -eq $savedEnv[$key]) {
      Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue
    } else {
      Set-Item -Path "Env:$key" -Value $savedEnv[$key]
    }
  }
}
