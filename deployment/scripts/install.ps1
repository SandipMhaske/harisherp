<#
.SYNOPSIS
    Installs a published HarishERP release on a Windows host.

.DESCRIPTION
    Copies deployment\out to the install folder, creates the SQL databases if missing, applies the
    idempotent scripts, generates OpenIddict signing/encryption PFX certificates when none are
    supplied, stores configuration as machine environment variables, and registers the two
    Windows services (running dotnet.exe directly with crash-recovery policy), the daily backup
    task and optionally the owner account and HTTPS firewall rule.

    It does not configure IIS or HTTPS bindings; serve `web`, `web-salesman` and `web-delivery`
    with the shipped IIS/nginx proxy samples (deployment/windows/README.md).

    SQL access uses Windows authentication by default (the service account NT AUTHORITY\SYSTEM
    needs access to the instance). Pass -SqlUser/-SqlPassword (or HARISHERP_SQL_USER/PASSWORD) for
    SQL authentication, required for most remote SQL Server hosts.

    | Not a signed installer and not a production gate. Test on a non-production host first.
    Use -WhatIf to print the plan without changing anything.

.PARAMETER Source
    Published folder (or an extracted release zip). Default: deployment\out next to this script.

.PARAMETER InstallPath
    Target folder. Default: C:\HarishERP.

.PARAMETER SqlInstance
    SQL Server instance, e.g. .\SQLEXPRESS, (localdb)\MSSQLLocalDB or dbhost.example.local,1433.
    Default: .\SQLEXPRESS.

.PARAMETER SqlUser
    SQL login for SQL authentication. When omitted, Windows authentication is used.

.PARAMETER SqlPassword
    Password for -SqlUser. Can also come from HARISHERP_SQL_PASSWORD.

.PARAMETER ApiPort
    Tenant API port on 127.0.0.1. Default 5000.

.PARAMETER AuthPort
    AuthServer port. Default 5001.

.PARAMETER SigningCertPath
    Existing PFX for OpenIddict token signing. When omitted a self-signed PFX is generated under
    InstallPath\certs.

.PARAMETER SigningCertPassword
    PFX password for -SigningCertPath. When omitted an existing generated certificate reuses the
    stored machine password, and a new certificate gets a random password.

.PARAMETER EncryptionCertPath
    Existing PFX for OpenIddict token encryption. When omitted a self-signed PFX is generated.

.PARAMETER EncryptionCertPassword
    PFX password for -EncryptionCertPath.

.PARAMETER CertificateYears
    Validity of generated self-signed certificates in years. Default 3.

.PARAMETER OwnerUsername
    When set (with -OwnerPassword), seeds the first AuthServer Owner through POST /api/auth/setup.
    Can also come from HARISHERP_OWNER_USERNAME or SEED_USERNAME.

.PARAMETER OwnerPassword
    Initial password for the seeded Owner. Can also come from HARISHERP_OWNER_PASSWORD.

.PARAMETER OwnerEmail
    Optional email for the seeded Owner.

.PARAMETER OwnerName
    Optional display name for the seeded Owner.

.PARAMETER ConfigureFirewall
    Add an inbound Windows Firewall rule allowing TCP 443 (HarishERP HTTPS).

.PARAMETER RotateKeys
    Replace existing JWT and OpenIddict keys. Invalidates issued tokens; only use deliberately.

.PARAMETER BackupTime
    Daily local time (HH:mm) for the HarishERP-DailyBackup task. Default 02:00.

.PARAMETER SkipBackupSchedule
    Do not register the daily backup task.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string] $Source = '',
    [string] $InstallPath = 'C:\HarishERP',
    [string] $SqlInstance = '.\SQLEXPRESS',
    [string] $SqlUser = '',
    [string] $SqlPassword = '',
    [string] $TenantDatabase = 'HarishERP',
    [string] $AuthDatabase = 'AuthServer',
    [int] $ApiPort = 5000,
    [int] $AuthPort = 5001,
    [string] $AppUrl,
    [string] $SigningCertPath,
    [string] $SigningCertPassword,
    [string] $EncryptionCertPath,
    [string] $EncryptionCertPassword,
    [int] $CertificateYears = 3,
    [string] $OwnerUsername,
    [string] $OwnerPassword,
    [string] $OwnerEmail,
    [string] $OwnerName,
    [switch] $ConfigureFirewall,
    [string] $BackupTime = '02:00',
    [switch] $RotateKeys,
    [switch] $SkipBackupSchedule
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')
Import-HarishEnv

function Get-EnvValue {
    param([string] $Name)
    $value = [Environment]::GetEnvironmentVariable($Name)
    if (-not $value) { $value = [Environment]::GetEnvironmentVariable($Name, 'Machine') }
    if ($value -and $value -match '^CHANGE_ME') { return '' }
    return $value
}

if (-not $AppUrl) { $AppUrl = Require-Env 'HARISHERP_APP_URL' }
if (-not $SqlUser) { $SqlUser = Get-EnvValue 'HARISHERP_SQL_USER' }
if (-not $SqlPassword) { $SqlPassword = Get-EnvValue 'HARISHERP_SQL_PASSWORD' }
if ($SqlUser -and -not $SqlPassword) { throw 'SqlPassword is required with SqlUser (pass -SqlPassword or set HARISHERP_SQL_PASSWORD).' }
if ($SqlPassword -and -not $SqlUser) { throw 'SqlUser is required with SqlPassword.' }
$sqlAuth = [bool]$SqlUser
if (-not $SigningCertPath) {
    $SigningCertPath = Get-EnvValue 'OPENIDDICT_SIGNING_CERT_PATH'
    if (-not $SigningCertPath) { $SigningCertPath = Get-EnvValue 'OpenIddict__SigningCertPath' }
}
if (-not $SigningCertPassword) {
    $SigningCertPassword = Get-EnvValue 'OPENIDDICT_SIGNING_CERT_PASSWORD'
    if (-not $SigningCertPassword) { $SigningCertPassword = Get-EnvValue 'OpenIddict__SigningCertPassword' }
}
if (-not $EncryptionCertPath) {
    $EncryptionCertPath = Get-EnvValue 'OPENIDDICT_ENCRYPTION_CERT_PATH'
    if (-not $EncryptionCertPath) { $EncryptionCertPath = Get-EnvValue 'OpenIddict__EncryptionCertPath' }
}
if (-not $EncryptionCertPassword) {
    $EncryptionCertPassword = Get-EnvValue 'OPENIDDICT_ENCRYPTION_CERT_PASSWORD'
    if (-not $EncryptionCertPassword) { $EncryptionCertPassword = Get-EnvValue 'OpenIddict__EncryptionCertPassword' }
}
if (-not $OwnerUsername) {
    $OwnerUsername = Get-EnvValue 'HARISHERP_OWNER_USERNAME'
    if (-not $OwnerUsername) { $OwnerUsername = Get-EnvValue 'SEED_USERNAME' }
}
if (-not $OwnerPassword) { $OwnerPassword = Get-EnvValue 'HARISHERP_OWNER_PASSWORD' }
if (-not $OwnerEmail) {
    $OwnerEmail = Get-EnvValue 'HARISHERP_OWNER_EMAIL'
    if (-not $OwnerEmail) { $OwnerEmail = Get-EnvValue 'SEED_EMAIL' }
}
if (-not $OwnerName) {
    $OwnerName = Get-EnvValue 'HARISHERP_OWNER_NAME'
    if (-not $OwnerName) { $OwnerName = Get-EnvValue 'SEED_NAME' }
}
if ($OwnerUsername -and -not $OwnerPassword) { throw 'OwnerPassword (or HARISHERP_OWNER_PASSWORD) is required to seed an owner.' }
if ($OwnerPassword -and -not $OwnerUsername) { throw 'OwnerUsername is required with OwnerPassword.' }
if ($CertificateYears -lt 1) { throw 'CertificateYears must be at least 1.' }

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

function New-SelfSignedPfx {
    param([string] $Path, [string] $Password, [int] $Years)
    $secure = ConvertTo-SecureString -String $Password -AsPlainText -Force
    $cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=HarishERP OpenIddict' -KeyAlgorithm RSA `
        -KeyLength 2048 -HashAlgorithm SHA256 -CertStoreLocation 'Cert:\CurrentUser\My' `
        -KeyExportPolicy Exportable -KeyUsage DigitalSignature,KeyEncipherment -NotAfter (Get-Date).AddYears($Years)
    try {
        Export-PfxCertificate -Cert $cert -FilePath $Path -Password $secure -Force | Out-Null
    }
    finally {
        Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -Force -ErrorAction SilentlyContinue
    }
}

function Format-ConnValue {
    param([string] $Value)
    if ($Value -match '[;"'']' -or $Value -ne $Value.Trim()) { return '"' + $Value.Replace('"', '""') + '"' }
    return $Value
}

function Resolve-Pfx {
    param([string] $Kind, [string] $Path, [string] $Password)
    $generate = $false
    if ($Path) {
        if (-not (Test-Path -LiteralPath $Path)) {
            throw "$Kind certificate PFX not found: $Path. Point OPENIDDICT_$($Kind.ToUpperInvariant())_CERT_PATH at an existing PFX or clear it so the installer generates a self-signed one under $InstallPath\certs."
        }
        $Path = (Resolve-Path -LiteralPath $Path).Path
    }
    else {
        $Path = Join-Path (Join-Path $InstallPath 'certs') ($Kind.ToLowerInvariant() + '.pfx')
        if (-not (Test-Path -LiteralPath $Path)) { $generate = $true }
    }
    if (-not $Password) {
        if (-not $generate) { $Password = Get-MachineSetting "OpenIddict__${Kind}CertPassword" }
        if (-not $Password -and -not $generate) {
            throw "$Kind certificate password is missing for $Path. Set OPENIDDICT_$($Kind.ToUpperInvariant())_CERT_PASSWORD or pass -${Kind}CertPassword."
        }
    }
    if (-not $generate -and -not $WhatIfPreference) {
        try {
            $probe = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new(
                $Path, $Password, [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
            $probe.Dispose()
        }
        catch { throw "$Kind certificate PFX could not be opened with the supplied password: $Path. $($_.Exception.Message)" }
    }
    return @{ Path = $Path; Password = $Password; Generate = $generate }
}

function Get-MachineSetting {
    param([string] $Name)
    return [Environment]::GetEnvironmentVariable($Name, 'Machine')
}

function Set-MachineSetting {
    param([string] $Name, [string] $Value)
    [Environment]::SetEnvironmentVariable($Name, $Value, 'Machine')
}

$sqlAuthArgs = if ($sqlAuth) { @('-U', $SqlUser) } else { @('-E') }
if ($sqlAuth) { $env:SQLCMDPASSWORD = $SqlPassword }

function Invoke-Sql {
    param([string] $Query, [string] $Database)
    $sqlArgs = @('-S', $SqlInstance) + $sqlAuthArgs + @('-C', '-b', '-I')
    if ($Database -and $Database -ne 'master') { $sqlArgs += @('-d', $Database) }
    $sqlArgs += @('-Q', $Query)
    & sqlcmd @sqlArgs | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $Query" }
}

function Invoke-SqlScript {
    param([string] $Script, [string] $Database)
    $sqlArgs = @('-S', $SqlInstance) + $sqlAuthArgs + @('-C', '-b', '-I', '-d', $Database, '-i', $Script)
    & sqlcmd @sqlArgs | Out-Null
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
        if ($sqlAuth) {
            $loginName = $SqlUser.Replace("'", "''")
            $loginBracket = $SqlUser.Replace(']', ']]')
            Invoke-Sql "IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$loginName') CREATE USER [$loginBracket] FOR LOGIN [$loginBracket]; ALTER ROLE db_owner ADD MEMBER [$loginBracket];" $db
        }
        else {
            Invoke-Sql "IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'NT AUTHORITY\SYSTEM') CREATE LOGIN [NT AUTHORITY\SYSTEM] FROM WINDOWS;" 'master'
            Invoke-Sql "IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'NT AUTHORITY\SYSTEM') CREATE USER [NT AUTHORITY\SYSTEM] FOR LOGIN [NT AUTHORITY\SYSTEM]; ALTER ROLE db_owner ADD MEMBER [NT AUTHORITY\SYSTEM];" $db
        }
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

# 3. Certificates and configuration (machine scope, read by the services).
$server = $SqlInstance
$appOrigin = $AppUrl.TrimEnd('/')
$signing = Resolve-Pfx -Kind 'Signing' -Path $SigningCertPath -Password $SigningCertPassword
$encryption = Resolve-Pfx -Kind 'Encryption' -Path $EncryptionCertPath -Password $EncryptionCertPassword
$certsToCreate = @(@($signing, $encryption) | Where-Object { $_.Generate })
foreach ($cert in $certsToCreate) {
    if (-not $cert.Password) { $cert.Password = New-Secret }
}
$certDir = Join-Path $InstallPath 'certs'
if ($certsToCreate.Count -gt 0 -and $PSCmdlet.ShouldProcess($certDir, 'Create self-signed OpenIddict certificates')) {
    if (-not (Get-Command New-SelfSignedCertificate -ErrorAction SilentlyContinue)) {
        throw 'New-SelfSignedCertificate is unavailable. Run install.ps1 from Windows PowerShell 5.1 (powershell.exe) or supply existing PFX paths and passwords.'
    }
    New-Item -ItemType Directory -Path $certDir -Force | Out-Null
    & icacls.exe $certDir /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed to restrict access on $certDir." }
    foreach ($cert in $certsToCreate) {
        New-SelfSignedPfx -Path $cert.Path -Password $cert.Password -Years $CertificateYears
        Write-Host "Generated self-signed certificate: $($cert.Path)"
    }
}

$credentialPart = if ($sqlAuth) {
    "User Id=$(Format-ConnValue $SqlUser);Password=$(Format-ConnValue $SqlPassword)"
} else { 'Trusted_Connection=True' }
$tenantConnection = "Server=$server;Database=$TenantDatabase;$credentialPart;TrustServerCertificate=True;MultipleActiveResultSets=True"
$authConnection = "Server=$server;Database=$AuthDatabase;$credentialPart;TrustServerCertificate=True"
$backupDir = Join-Path $InstallPath 'backups'

$settings = @{
    ASPNETCORE_ENVIRONMENT        = 'Production'
    ConnectionStrings__Default    = $tenantConnection
    ConnectionStrings__AuthConnection = $authConnection
    HARISHERP_SQL_SERVER          = $server
    HARISHERP_BACKUP_DIR          = $backupDir
    AuthServer__Issuer            = $appOrigin
    AuthServer__BaseUrl           = "http://127.0.0.1:$AuthPort"
    AuthServer__JwksUrl           = "http://127.0.0.1:$AuthPort/.well-known/jwks"
    OpenIddict__Issuer            = $appOrigin
    AngularAppUrl                 = $appOrigin
    'Cors__AllowedOrigins__0'     = $appOrigin
    'OpenIddict__SpaRedirectUris__0' = "$appOrigin/auth/callback"
    'OpenIddict__SpaPostLogoutRedirectUris__0' = "$appOrigin/"
    OpenIddict__SigningCertPath   = $signing.Path
    OpenIddict__SigningCertPassword = $signing.Password
    OpenIddict__EncryptionCertPath = $encryption.Path
    OpenIddict__EncryptionCertPassword = $encryption.Password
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

# 4. Windows services (dotnet.exe directly; both apps call AddWindowsService()).
$services = @(
    @{ Name = 'HarishERP.Api'; Display = 'HarishERP API'; Dir = 'api'; Dll = 'HarishERP.Api.dll'; Port = $ApiPort },
    @{ Name = 'HarishERP.AuthServer'; Display = 'HarishERP AuthServer'; Dir = 'authserver'; Dll = 'HarishERP.AuthServer.dll'; Port = $AuthPort }
)
foreach ($svc in $services) {
    $dir = Join-Path $InstallPath $svc.Dir
    $binPath = '"{0}" "{1}" --contentRoot "{2}" --urls http://127.0.0.1:{3}' -f $dotnet, (Join-Path $dir $svc.Dll), $dir, $svc.Port
    if ($PSCmdlet.ShouldProcess($svc.Name, 'Register/update and start service')) {
        $existing = Get-Service -Name $svc.Name -ErrorAction SilentlyContinue
        if ($existing) {
            if ($existing.Status -ne 'Stopped') {
                try {
                    Stop-Service -Name $svc.Name -Force
                    $existing.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
                }
                catch {
                    throw "Could not stop existing service $($svc.Name): $($_.Exception.Message). Stop it manually (sc.exe stop $($svc.Name)) and rerun."
                }
            }
            # Recreate instead of sc config: the binary path contains quotes and spaces.
            & sc.exe delete $svc.Name | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "sc.exe delete failed for $($svc.Name). Close services.msc and rerun." }
            $deadline = (Get-Date).AddSeconds(15)
            while ((Get-Service -Name $svc.Name -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) {
                Start-Sleep -Milliseconds 500
            }
            if (Get-Service -Name $svc.Name -ErrorAction SilentlyContinue) {
                throw "Service $($svc.Name) is still marked for deletion. Close services.msc / Event Viewer and rerun."
            }
        }
        New-Service -Name $svc.Name -BinaryPathName $binPath -DisplayName $svc.Display -StartupType Automatic | Out-Null
        & sc.exe description $svc.Name 'HarishERP application service' | Out-Null
        & sc.exe failure $svc.Name reset= 86400 actions= restart/5000/restart/15000/restart/60000 | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "sc.exe failure policy failed for $($svc.Name)." }
        Start-Service -Name $svc.Name
        Write-Host "Service running: $($svc.Name) on http://127.0.0.1:$($svc.Port)"
    }
}

# 5. Health check (services start asynchronously; poll until ready).
if (-not $WhatIfPreference) {
    $deadline = (Get-Date).AddSeconds(60)
    foreach ($probe in @(
        @{ Name = 'tenant API'; Url = "http://127.0.0.1:$ApiPort/health" },
        @{ Name = 'AuthServer'; Url = "http://127.0.0.1:$AuthPort/health" }
    )) {
        $ready = $false
        while (-not $ready -and (Get-Date) -lt $deadline) {
            try {
                $response = Invoke-WebRequest -Uri $probe.Url -UseBasicParsing -TimeoutSec 5
                Write-Host "$($probe.Name): HTTP $($response.StatusCode)"
                $ready = $true
            }
            catch { Start-Sleep -Seconds 2 }
        }
        if (-not $ready) { Write-Warning "$($probe.Name) health check failed: $($probe.Url) did not respond within 60s. See the service log / Event Viewer." }
    }
}

# 6. Seed the first AuthServer Owner (optional; first run only).
if ($OwnerUsername -and $PSCmdlet.ShouldProcess("http://127.0.0.1:$AuthPort/api/auth/setup", "Seed Owner account $OwnerUsername")) {
    $body = @{ username = $OwnerUsername; password = $OwnerPassword }
    if ($OwnerEmail) { $body.email = $OwnerEmail }
    if ($OwnerName) { $body.name = $OwnerName }
    try {
        Invoke-RestMethod -Method Post -Uri "http://127.0.0.1:$AuthPort/api/auth/setup" -ContentType 'application/json' -Body ($body | ConvertTo-Json) -TimeoutSec 30 | Out-Null
        Write-Host "Seeded AuthServer Owner account: $OwnerUsername"
    }
    catch {
        $detail = $_.ErrorDetails.Message
        if ($detail -match 'already exists') { Write-Host 'AuthServer owner already exists; not recreating.' }
        else { throw "Owner seed failed. Seed manually with deployment\scripts\seed-erpuser1.ps1. $($_.Exception.Message) $detail" }
    }
}

# 7. Daily backup task (databases + attachment uploads).
if (-not $SkipBackupSchedule) {
    $backupScript = Join-Path $InstallPath 'deployment\scripts\backup-databases.ps1'
    $backupTask = 'HarishERP-DailyBackup'
    $backupAt = [DateTime]::ParseExact($BackupTime, 'HH:mm', [Globalization.CultureInfo]::InvariantCulture)
    if ($PSCmdlet.ShouldProcess($backupTask, "Schedule daily backup at $($backupAt.ToString('HH:mm'))")) {
        if (-not (Test-Path -LiteralPath $backupScript)) {
            throw "Bundled backup script is missing: $backupScript. Re-run publish.ps1 and reinstall."
        }
        $action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}" -Server "{1}" -OutputDir "{2}"' -f $backupScript, $SqlInstance, $backupDir)
        $trigger = New-ScheduledTaskTrigger -Daily -At $backupAt
        Register-ScheduledTask -TaskName $backupTask -Action $action -Trigger $trigger -User 'NT AUTHORITY\SYSTEM' -RunLevel Highest -Force | Out-Null
        Write-Host "Scheduled daily backup: $backupTask at $($backupAt.ToString('HH:mm')) -> $backupDir"
    }
}

# 8. Optional inbound HTTPS firewall rule.
if ($ConfigureFirewall) {
    if ($PSCmdlet.ShouldProcess('HarishERP HTTPS', 'Allow inbound TCP 443')) {
        & netsh.exe advfirewall firewall add rule name="HarishERP HTTPS" dir=in action=allow protocol=TCP localport=443 | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Failed to add inbound firewall rule for TCP 443.' }
        Write-Host 'Firewall: allowed inbound TCP 443 (HarishERP HTTPS)'
    }
}

Write-Host ''
Write-Host 'Install complete.'
Write-Host "  Services : $((@($services | ForEach-Object { $_['Name'] })) -join ', ')"
Write-Host "  Web apps : serve $InstallPath\web, web-salesman and web-delivery over HTTPS (IIS or nginx)"
Write-Host "  Databases: $($databases -join ', ') on $SqlInstance"
if (-not $SkipBackupSchedule) { Write-Host "  Backups  : daily task $backupTask at $($backupAt.ToString('HH:mm')) -> $backupDir" }
if (-not $OwnerUsername) { Write-Host '  Owner    : not seeded. Use -OwnerUsername/-OwnerPassword or deployment\scripts\seed-erpuser1.ps1.' }
Write-Host '  Next     : configure IIS/HTTPS and the reverse proxy (deployment\iis or deployment\nginx; see deployment\windows\README.md).'
