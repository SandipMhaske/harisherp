<#
.SYNOPSIS
    Verifies a Windows HarishERP installation on the host (read-only).

.DESCRIPTION
    Checks installed release files, machine environment values, OpenIddict certificate files,
    Windows services and recovery policy, local health endpoints, the daily backup task,
    the optional HTTPS firewall rule, the reverse-proxy path through the public origin and
    IIS HTTPS sites. Run on the server after install.ps1 / configure-iis.ps1; exits 1 if any
    check fails.

.PARAMETER InstallPath
    Installed server folder. Default: C:\HarishERP.

.PARAMETER ApiPort
    Local tenant API port. Default 5000.

.PARAMETER AuthPort
    Local AuthServer port. Default 5001.

.PARAMETER AppUrl
    Optional public HTTPS origin (for example https://erp.example.com) to test discovery and
    reverse-proxy routes through the real proxy.

.PARAMETER RequireFirewall
    Fail if the HarishERP HTTPS firewall rule is missing (otherwise it is a warning).

.PARAMETER SkipIis
    Skip the IIS sites/HTTPS binding checks.

.PARAMETER SkipBackup
    Skip the HarishERP-DailyBackup scheduled task check.
#>
param(
    [string] $InstallPath = 'C:\HarishERP',
    [int] $ApiPort = 5000,
    [int] $AuthPort = 5001,
    [string] $AppUrl = '',
    [switch] $RequireFirewall,
    [switch] $SkipIis,
    [switch] $SkipBackup
)

$ErrorActionPreference = 'Stop'
$script:failures = 0
$script:warnings = 0

function Pass([string] $Name, [string] $Detail = '') {
    Write-Host "PASS $Name"
    if ($Detail) { Write-Host "     $Detail" }
}
function Fail([string] $Name, [string] $Detail) {
    $script:failures++
    Write-Host "FAIL $Name"
    Write-Host "     $Detail"
}
function Warn([string] $Name, [string] $Detail) {
    $script:warnings++
    Write-Host "WARN $Name"
    Write-Host "     $Detail"
}
function Check([string] $Name, [scriptblock] $Body) {
    try {
        $detail = & $Body
        Pass $Name ([string]$detail)
    }
    catch {
        Fail $Name $_.Exception.Message
    }
}
function Get-MachineEnv([string] $Name) {
    return [Environment]::GetEnvironmentVariable($Name, 'Machine')
}

Check 'Release files installed' {
    $missing = @('api\HarishERP.Api.dll', 'authserver\HarishERP.AuthServer.dll', 'web\index.html', 'web-salesman\index.html', 'web-delivery\index.html') |
        Where-Object { -not (Test-Path -LiteralPath (Join-Path $InstallPath $_)) }
    if ($missing) { throw "Missing: $($missing -join ', ')" }
    'api, authserver, web, web-salesman and web-delivery present'
}

Check 'Machine environment values' {
    $required = @(
        'ConnectionStrings__Default', 'ConnectionStrings__AuthConnection', 'Jwt__Key',
        'AuthServer__Issuer', 'AuthServer__BaseUrl', 'AuthServer__JwksUrl', 'OpenIddict__Issuer', 'AngularAppUrl',
        'Cors__AllowedOrigins__0', 'OpenIddict__SigningCertPath', 'OpenIddict__SigningCertPassword',
        'OpenIddict__EncryptionCertPath', 'OpenIddict__EncryptionCertPassword'
    )
    $missing = @($required | Where-Object { -not (Get-MachineEnv $_) })
    if ($missing) { throw "Missing machine variables: $($missing -join ', ')" }
    $envName = Get-MachineEnv 'ASPNETCORE_ENVIRONMENT'
    if ($envName -ne 'Production') { throw "ASPNETCORE_ENVIRONMENT is '$envName'; expected Production." }
    $key = Get-MachineEnv 'Jwt__Key'
    if ($key.Length -lt 32 -or $key -match '(?i)change.?me|dev-only') {
        throw 'Jwt__Key is shorter than 32 characters or looks like a placeholder/development key.'
    }
    'Production environment, keys and connection strings present'
}

Check 'OpenIddict certificate files' {
    foreach ($kind in @('Signing', 'Encryption')) {
        $path = Get-MachineEnv "OpenIddict__${kind}CertPath"
        $password = Get-MachineEnv "OpenIddict__${kind}CertPassword"
        if ([string]::IsNullOrWhiteSpace($path)) { throw "$kind certificate path is not set (OpenIddict__${kind}CertPath)." }
        if (-not (Test-Path -LiteralPath $path)) { throw "$kind PFX missing: $path" }
        try {
            $cert = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new(
                $path, $password, [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
            $cert.Dispose()
        }
        catch { throw "$kind PFX could not be opened with the stored password: $($_.Exception.Message)" }
    }
    'signing and encryption PFX open with the stored passwords'
}

Check 'Windows services running' {
    foreach ($name in @('HarishERP.Api', 'HarishERP.AuthServer')) {
        $svc = Get-Service -Name $name -ErrorAction Stop
        if ($svc.Status -ne 'Running') { throw "$name is $($svc.Status)." }
    }
    'HarishERP.Api and HarishERP.AuthServer running'
}

Check 'Service host and recovery policy' {
    $details = @()
    foreach ($item in @(
        @{ Name = 'HarishERP.Api'; Port = $ApiPort },
        @{ Name = 'HarishERP.AuthServer'; Port = $AuthPort }
    )) {
        $wmi = Get-CimInstance Win32_Service -Filter "Name='$($item.Name)'" -ErrorAction Stop
        if (-not $wmi -or -not $wmi.PathName) { throw "Cannot read $($item.Name) command line." }
        if ($wmi.PathName -match 'cmd\.exe') { throw "$($item.Name) still uses a cmd.exe wrapper." }
        if ($wmi.PathName -notmatch 'dotnet' -or $wmi.PathName -notmatch '--contentRoot' -or
            $wmi.PathName -notmatch "--urls http://127\.0\.0\.1:$($item.Port)") {
            throw "Unexpected $($item.Name) command line: $($wmi.PathName)"
        }
        & sc.exe qfailure $item.Name | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "sc.exe qfailure failed for $($item.Name)." }
        $recovery = (& sc.exe qfailure $item.Name 2>&1 | Out-String)
        if ($recovery -notmatch '(?i)RESTART') { throw "$($item.Name) has no restart recovery actions." }
        $details += "$($item.Name) direct dotnet host with restart recovery"
    }
    $details -join '; '
}

Check 'Local health endpoints' {
    foreach ($item in @(
        @{ Name = 'tenant API'; Url = "http://127.0.0.1:$ApiPort/health" },
        @{ Name = 'AuthServer'; Url = "http://127.0.0.1:$AuthPort/health" }
    )) {
        $response = Invoke-WebRequest -Uri $item.Url -UseBasicParsing -TimeoutSec 10
        if ($response.StatusCode -ne 200) { throw "$($item.Name) returned HTTP $($response.StatusCode)." }
    }
    'tenant API and AuthServer /health return 200'
}

$attachmentsRoot = Get-MachineEnv 'Attachments__Root'
$uploadsDir = if ($attachmentsRoot) {
    if ([IO.Path]::IsPathRooted($attachmentsRoot)) { $attachmentsRoot } else { Join-Path (Join-Path $InstallPath 'api') $attachmentsRoot }
} else { Join-Path $InstallPath 'api\uploads' }
if (Test-Path -LiteralPath $uploadsDir -PathType Container) {
    Pass 'Uploads directory' $uploadsDir
}
else {
    Warn 'Uploads directory' "$uploadsDir does not exist yet (created on the first attachment upload)."
}

if (-not $SkipBackup) {
    Check 'Backup task registered' {
        $task = Get-ScheduledTask -TaskName 'HarishERP-DailyBackup' -ErrorAction Stop
        if ($task.State -eq 'Disabled') { throw 'HarishERP-DailyBackup is disabled.' }
        $action = $task.Actions | Select-Object -First 1
        if (-not $action -or $action.Execute -notmatch 'powershell') { throw "Unexpected task action: $($action.Execute)" }
        $backupScript = Join-Path $InstallPath 'deployment\scripts\backup-databases.ps1'
        if (-not (Test-Path -LiteralPath $backupScript)) { throw "Backup script missing: $backupScript" }
        if ($action.Arguments -notmatch [regex]::Escape($backupScript)) { throw "Task does not run $backupScript." }
        "state $($task.State), daily trigger $($task.Triggers[0].StartBoundary)"
    }
}

$firewallRule = Get-NetFirewallRule -DisplayName 'HarishERP HTTPS' -ErrorAction SilentlyContinue
if ($firewallRule) { Pass 'Firewall rule' 'HarishERP HTTPS present' }
elseif ($RequireFirewall) { Fail 'Firewall rule' "HarishERP HTTPS rule not found." }
else { Warn 'Firewall rule' 'HarishERP HTTPS rule not found (expected if -ConfigureFirewall was not used).' }

if ($AppUrl) {
    $origin = $AppUrl.TrimEnd('/')
    Check 'Public proxy discovery' {
        $doc = Invoke-RestMethod -Uri "$origin/.well-known/openid-configuration" -TimeoutSec 15
        if ("$($doc.issuer)".TrimEnd('/') -ne $origin) { throw "Discovery issuer '$($doc.issuer)' does not match $origin." }
        if (-not $doc.jwks_uri -or -not $doc.authorization_endpoint -or -not $doc.token_endpoint) {
            throw 'Discovery document is missing jwks/authorization/token endpoints.'
        }
        $jwks = Invoke-RestMethod -Uri $doc.jwks_uri -TimeoutSec 15
        if (-not $jwks.keys -or @($jwks.keys).Count -eq 0) { throw 'JWKS endpoint returned no signing keys.' }
        "issuer=$($doc.issuer), signing keys=$(@($jwks.keys).Count)"
    }
    Check 'Public AuthServer proxy route' {
        $response = Invoke-WebRequest -Uri "$origin/auth-api/api/auth/status" -UseBasicParsing -TimeoutSec 15
        if ($response.StatusCode -ne 200) { throw "HTTP $($response.StatusCode)." }
        '/auth-api/api/auth/status returned 200'
    }
    Check 'Public tenant API proxy route' {
        $response = Invoke-WebRequest -Uri "$origin/api/auth/status" -UseBasicParsing -TimeoutSec 15
        if ($response.StatusCode -ne 200) { throw "HTTP $($response.StatusCode)." }
        '/api/auth/status returned 200'
    }
}

if (-not $SkipIis) {
    Check 'IIS HTTPS sites' {
        Import-Module WebAdministration -ErrorAction Stop
        $prefix = $InstallPath.TrimEnd('\')
        $sites = @(Get-Website | Where-Object {
            $_.physicalPath -and $_.physicalPath.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
        })
        if ($sites.Count -eq 0) {
            throw "No IIS sites point under $InstallPath. Run configure-iis.ps1 for the apps or pass -SkipIis."
        }
        $details = @()
        foreach ($site in $sites) {
            $bindings = @(Get-WebBinding -Name $site.Name -Protocol https -ErrorAction SilentlyContinue)
            if ($bindings.Count -eq 0) { throw "Site $($site.Name) has no HTTPS binding." }
            $config = Join-Path $site.physicalPath 'web.config'
            if (-not (Test-Path -LiteralPath $config)) { throw "Site $($site.Name) is missing web.config at $config." }
            $details += "$($site.Name) ($($bindings[0].bindingInformation))"
        }
        $details -join '; '
    }
}

Write-Host ''
Write-Host ("Verification finished: {0} failed, {1} warning(s)." -f $script:failures, $script:warnings)
if ($script:failures -gt 0) { exit 1 }
