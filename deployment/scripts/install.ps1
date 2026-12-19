<#
.SYNOPSIS
    Installs a published HarishERP release on a Windows host.

.DESCRIPTION
    Copies deployment\out to the install folder, creates the SQL databases if missing, applies the
    idempotent scripts, stores configuration as machine environment variables, and registers the
    two Windows services. Run it from an elevated PowerShell.

    It uses Windows authentication and runs the services as NT AUTHORITY\SYSTEM, so SQL Server must
    be reachable from this machine (local SQL Express/Standard). For a remote SQL Server, create the
    login/connection strings yourself and start the services manually.

    It does not configure IIS, HTTPS, firewall rules or backups. Serve `web`, `web-salesman` and
    `web-delivery` with IIS/nginx over HTTPS and schedule SQL backups (deployment/windows/README.md).

    | Not a signed installer and not a production gate. Test on a non-production host first.
    Use -WhatIf to print the plan without changing anything.

.PARAMETER Source
    Published folder (or an extracted release zip). Default: deployment\out next to this script.

.PARAMETER InstallPath
    Target folder. Default: C:\HarishERP.

.PARAMETER SqlInstance
    SQL Server instance, e.g. .\SQLEXPRESS or (localdb)\MSSQLLocalDB. Default: .\SQLEXPRESS.

.PARAMETER ApiPort
    Tenant API port on 127.0.0.1. Default 5000.

.PARAMETER AuthPort
    AuthServer port. Default 5001.

.PARAMETER RotateKeys
    Replace existing JWT and OpenIddict keys. Invalidates issued tokens; only use deliberately.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string] $Source = '',
    [string] $InstallPath = 'C:\HarishERP',
    [string] $SqlInstance = '.\SQLEXPRESS',
    [string] $TenantDatabase = 'HarishERP',
    [string] $AuthDatabase = 'AuthServer',
    [int] $ApiPort = 5000,
    [int] $AuthPort = 5001,
    [string] $AppUrl,
    [string] $SigningCertPath,
    [string] $SigningCertPassword,
    [string] $EncryptionCertPath,
    [string] $EncryptionCertPassword,
    [switch] $RotateKeys
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')
Import-HarishEnv
if (-not $AppUrl) { $AppUrl = Require-Env 'HARISHERP_APP_URL' }
if (-not $SigningCertPath) { $SigningCertPath = [Environment]::GetEnvironmentVariable('OPENIDDICT_SIGNING_CERT_PATH') }
if (-not $SigningCertPassword) { $SigningCertPassword = [Environment]::GetEnvironmentVariable('OPENIDDICT_SIGNING_CERT_PASSWORD') }
if (-not $EncryptionCertPath) { $EncryptionCertPath = [Environment]::GetEnvironmentVariable('OPENIDDICT_ENCRYPTION_CERT_PATH') }
if (-not $EncryptionCertPassword) { $EncryptionCertPassword = [Environment]::GetEnvironmentVariable('OPENIDDICT_ENCRYPTION_CERT_PASSWORD') }
if (-not $SigningCertPath -or -not $EncryptionCertPath) {
    throw 'OpenIddict signing/encryption certificate paths are required in Production. Set OPENIDDICT_SIGNING_CERT_PATH and OPENIDDICT_ENCRYPTION_CERT_PATH (or pass -SigningCertPath/-EncryptionCertPath).'
}

if (-not $Source) { $Source = Join-Path (Split-Path -Parent $PSCommandPath) '..\out' }

if (-not $WhatIfPreference) {
    $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $admin.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Run this from an elevated PowerShell (Run as administrator).'
    }
}

$Source = (Resolve-Path $Source).Path
foreach ($needed in @('api\HarishERP.Api.dll', 'authserver\HarishERP.AuthServer.dll', 'database\migrations\tenant.sql')) {
    if (-not (Test-Path -LiteralPath (Join-Path $Source $needed))) {
        throw "Not a release folder: $Source is missing $needed. Run deployment\scripts\publish.ps1 -Package first."
    }
}
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw 'sqlcmd was not found. Install the SQL Server command-line tools.'
}
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { throw 'dotnet was not found on PATH.' }

function New-Secret {
    $bytes = New-Object byte[] 48
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    return [Convert]::ToBase64String($bytes)
}

function Get-MachineSetting {
    param([string] $Name)
    return [Environment]::GetEnvironmentVariable($Name, 'Machine')
}

function Set-MachineSetting {
    param([string] $Name, [string] $Value)
    [Environment]::SetEnvironmentVariable($Name, $Value, 'Machine')
}

function Invoke-Sql {
    param([string] $Query, [string] $Database)
    $sqlArgs = @('-S', $SqlInstance, '-E', '-C', '-b', '-I')
    if ($Database -and $Database -ne 'master') { $sqlArgs += @('-d', $Database) }
    $sqlArgs += @('-Q', $Query)
    & sqlcmd @sqlArgs | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $Query" }
}

function Invoke-SqlScript {
    param([string] $Script, [string] $Database)
    & sqlcmd -S $SqlInstance -E -C -b -I -d $Database -i $Script | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Applying $Script failed." }
}

# 1. Copy the release.
if ($PSCmdlet.ShouldProcess($InstallPath, 'Copy release files')) {
    New-Item -ItemType Directory -Path $InstallPath -Force | Out-Null
    Copy-Item -Path (Join-Path $Source '*') -Destination $InstallPath -Recurse -Force
    Write-Host "Copied release to $InstallPath"
}

# 2. Databases and schema.
$databases = @($TenantDatabase, $AuthDatabase)
foreach ($db in $databases) {
    if ($PSCmdlet.ShouldProcess($SqlInstance, "Create database $db if missing")) {
        Invoke-Sql "IF DB_ID(N'$db') IS NULL CREATE DATABASE [$db];"
        Invoke-Sql "IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'NT AUTHORITY\SYSTEM') CREATE LOGIN [NT AUTHORITY\SYSTEM] FROM WINDOWS;" 'master'
        Invoke-Sql "IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'NT AUTHORITY\SYSTEM') CREATE USER [NT AUTHORITY\SYSTEM] FOR LOGIN [NT AUTHORITY\SYSTEM]; ALTER ROLE db_owner ADD MEMBER [NT AUTHORITY\SYSTEM];" $db
        Write-Host "Database ready: $db"
    }
}
foreach ($pair in @(
    @{ Db = $TenantDatabase; Script = 'database\migrations\tenant.sql' },
    @{ Db = $AuthDatabase; Script = 'database\migrations\authserver.sql' }
)) {
    if ($PSCmdlet.ShouldProcess($pair.Db, "Apply $($pair.Script)")) {
        Invoke-SqlScript (Join-Path $InstallPath $pair.Script) $pair.Db
        Write-Host "Schema applied: $($pair.Db)"
    }
}

# 3. Configuration (machine scope, read by the services).
$server = $SqlInstance
$appOrigin = $AppUrl.TrimEnd('/')
$settings = @{
    ASPNETCORE_ENVIRONMENT        = 'Production'
    ConnectionStrings__Default    = "Server=$server;Database=$TenantDatabase;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
    ConnectionStrings__AuthConnection = "Server=$server;Database=$AuthDatabase;Trusted_Connection=True;TrustServerCertificate=True"
    AuthServer__Issuer            = $appOrigin
    AuthServer__BaseUrl           = "http://127.0.0.1:$AuthPort"
    AngularAppUrl                 = $appOrigin
    'Cors__AllowedOrigins__0'     = $appOrigin
    'OpenIddict__SpaRedirectUris__0' = "$appOrigin/auth/callback"
    'OpenIddict__SpaPostLogoutRedirectUris__0' = "$appOrigin/"
    OpenIddict__SigningCertPath   = $SigningCertPath
    OpenIddict__SigningCertPassword = $SigningCertPassword
    OpenIddict__EncryptionCertPath = $EncryptionCertPath
    OpenIddict__EncryptionCertPassword = $EncryptionCertPassword
}
foreach ($key in @('Jwt__Key', 'OpenIddict__ApiClientSecret', 'Provisioning__SharedSecret')) {
    if ($RotateKeys -or -not (Get-MachineSetting $key)) {
        $settings[$key] = New-Secret
        if ($key -eq 'Jwt__Key') {
            # The tenant API and AuthServer must share this value; one variable serves both.
            Write-Host 'Generated a new tenant/AuthServer JWT key.'
        }
    }
}
foreach ($item in $settings.GetEnumerator()) {
    if ($PSCmdlet.ShouldProcess("machine environment: $($item.Key)", 'Set')) {
        Set-MachineSetting $item.Key $item.Value
    }
}

# 4. Windows services.
$services = @(
    @{ Name = 'HarishERP.Api'; Display = 'HarishERP API'; Dir = 'api'; Dll = 'HarishERP.Api.dll'; Port = $ApiPort },
    @{ Name = 'HarishERP.AuthServer'; Display = 'HarishERP AuthServer'; Dir = 'authserver'; Dll = 'HarishERP.AuthServer.dll'; Port = $AuthPort }
)
foreach ($svc in $services) {
    $dir = Join-Path $InstallPath $svc.Dir
    # cd first: a Windows service starts in System32, where appsettings.json is not found.
    $binPath = 'cmd.exe /c cd /d "{0}" && "{1}" "{2}" --urls http://127.0.0.1:{3}' -f $dir, $dotnet, $svc.Dll, $svc.Port
    if ($PSCmdlet.ShouldProcess($svc.Name, 'Register/update and start service')) {
        $existing = Get-Service -Name $svc.Name -ErrorAction SilentlyContinue
        if ($existing) {
            & sc.exe config $svc.Name binPath= $binPath | Out-Null
            if ($existing.Status -ne 'Running') { Start-Service -Name $svc.Name }
        }
        else {
            New-Service -Name $svc.Name -BinaryPathName $binPath -DisplayName $svc.Display -StartupType Automatic | Out-Null
            Start-Service -Name $svc.Name
        }
        Write-Host "Service running: $($svc.Name) on http://127.0.0.1:$($svc.Port)"
    }
}

# 5. Health check (starts are asynchronous).
if (-not $WhatIfPreference) {
    Start-Sleep -Seconds 8
    foreach ($probe in @(
        @{ Name = 'tenant API'; Url = "http://127.0.0.1:$ApiPort/health" },
        @{ Name = 'AuthServer'; Url = "http://127.0.0.1:$AuthPort/health" }
    )) {
        try {
            $response = Invoke-WebRequest -Uri $probe.Url -UseBasicParsing -TimeoutSec 15
            Write-Host "$($probe.Name): HTTP $($response.StatusCode)"
        }
        catch {
            Write-Warning "$($probe.Name) health check failed: $($_.Exception.Message). See the service log / Event Viewer."
        }
    }
}

Write-Host ''
Write-Host 'Install complete.'
Write-Host "  Services : $((@($services | ForEach-Object { $_['Name'] })) -join ', ')"
Write-Host "  Web apps : serve $InstallPath\web, web-salesman and web-delivery over HTTPS (IIS or nginx)"
Write-Host "  Databases: $($databases -join ', ') on $SqlInstance"
Write-Host '  Next     : set HTTPS + reverse proxy for /api, /hubs, /auth-api; seed the owner user; schedule backups.'
