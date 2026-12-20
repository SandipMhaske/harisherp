<#
.SYNOPSIS
    Seed a demo Owner in tenant + AuthServer.

.DESCRIPTION
    Prefer creating a separate production admin. This account is NOT seeded by HarishERP itself.
    Pass -Password explicitly; the script never logs secrets.
    AuthServer `/api/auth/setup` is first-run-only and is the production identity store.
    Tenant `/api/auth/setup` exists only in Development/Test; pass -SeedTenantUser to call it there.
    Then optional `migrate-tenant-users-to-authserver.sql` syncs existing tenant users.

    Frontend auth uses **AuthServer**; tenant `/api/auth` compatibility remains.
#>
param(
    [string]$TenantApiUrl,
    [string]$AuthServerUrl,
    [string]$Username,
    [Parameter(Mandatory = $true, HelpMessage = 'Initial password for the seeded Owner.')]
    [string]$Password,
    [string]$Email,
    [string]$Name,
    [string]$SqlServer,
    [string]$TenantDatabase,
    [string]$AuthDatabase,
    [switch]$SkipAuthSync,
    [switch]$SeedTenantUser
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')
Import-HarishEnv
if (-not $TenantApiUrl) { $TenantApiUrl = Require-Env 'HARISHERP_API_URL' }
if (-not $AuthServerUrl) { $AuthServerUrl = Require-Env 'HARISHERP_AUTH_URL' }
if (-not $Username) { $Username = Require-Env 'SEED_USERNAME' }
if (-not $Email) { $Email = Require-Env 'SEED_EMAIL' }
if (-not $Name) { $Name = Require-Env 'SEED_NAME' }
if (-not $SqlServer) { $SqlServer = Require-Env 'HARISHERP_SQL_SERVER' }
if (-not $TenantDatabase) { $TenantDatabase = Require-Env 'SEED_TENANT_DATABASE' }
if (-not $AuthDatabase) { $AuthDatabase = Require-Env 'SEED_AUTH_DATABASE' }

function Invoke-Setup([string]$Url, [string]$ApiPrefix) {
    $body = @{ username = $Username; password = $Password; email = $Email; name = $Name } | ConvertTo-Json
    try {
        Invoke-RestMethod -Method Post -Uri "$Url$ApiPrefix/setup" -ContentType 'application/json' -Body $body | Out-Null
        Write-Host "Created Owner at $Url$ApiPrefix/setup"
    }
    catch {
        $msg = $_.ErrorDetails.Message
        if ($msg -match 'Already configured|already|needsSetup|exists') { Write-Host "Setup already done at $Url$ApiPrefix/setup; not recreating." }
        else { throw }
    }
}

# Tenant compatibility store (Development/Test only)
if ($SeedTenantUser) { Invoke-Setup $TenantApiUrl '/api/auth' }
# AuthServer (frontend login) store
Invoke-Setup $AuthServerUrl '/api/auth'

if (-not $SkipAuthSync) {
    if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { throw 'sqlcmd not found; rerun with -SkipAuthSync after creating AuthServer Owner.' }
    $script = Join-Path $PSScriptRoot '..\..\deployment\scripts\migrate-tenant-users-to-authserver.sql'
    if (-not (Test-Path $script)) { $script = Join-Path $PSScriptRoot 'migrate-tenant-users-to-authserver.sql' }
    if (-not (Test-Path $script)) { throw "migrate-tenant-users-to-authserver.sql not found" }
    sqlcmd -S $SqlServer -E -d $AuthDatabase -b -v TenantDb="$TenantDatabase" -i $script
    if ($LASTEXITCODE -ne 0) { throw 'migrate-tenant-users-to-authserver.sql failed' }
}

Write-Host 'Done. Change the initial password after first sign-in. Nothing secret logged.'
