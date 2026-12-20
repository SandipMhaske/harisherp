<#
.SYNOPSIS
    Creates or updates the IIS HTTPS site for one HarishERP SPA and enables the reverse proxy config.

.DESCRIPTION
    Requires an elevated PowerShell, IIS, the URL Rewrite module (RewriteModule) and
    Application Request Routing (ARR). Copies deployment\iis\web.config into the site root,
    allows the HTTP_X_FORWARDED_PROTO server variable, creates the app pool/site if missing,
    adds the HTTPS binding and attaches the TLS certificate.

    Run once per SPA, for example:
      -App web           (default site name HarishERP)
      -App web-salesman  (default site name HarishERP-salesman)
      -App web-delivery  (default site name HarishERP-delivery)

    Pass -HostName to bind distinct host names on port 443, or distinct -Port values for
    separate sites. Use -WhatIf to preview. The APIs must already be running on
    http://127.0.0.1:5000 (tenant) and http://127.0.0.1:5001 (AuthServer).

.PARAMETER InstallPath
    Installed server folder. Default: C:\HarishERP.

.PARAMETER App
    Which SPA folder to publish: web, web-salesman or web-delivery. Default: web.

.PARAMETER SiteName
    IIS site/application pool name. Default: HarishERP, HarishERP-salesman or HarishERP-delivery.

.PARAMETER HostName
    Optional host header for the HTTPS binding (for example erp.example.com).

.PARAMETER Port
    HTTPS port. Default 443.

.PARAMETER CertificateThumbprint
    Thumbprint of an existing certificate in Cert:\LocalMachine\My with a private key.
    Ignored when -GenerateSelfSignedCertificate creates one.

.PARAMETER GenerateSelfSignedCertificate
    Create a self-signed TLS certificate in Cert:\LocalMachine\My when no thumbprint is given.
    Clients must trust it explicitly; use a CA-issued certificate for production.

.PARAMETER CertificateDnsName
    Primary DNS name for a generated self-signed certificate. Default: -HostName, else localhost.

.PARAMETER CertificateYears
    Validity of a generated self-signed TLS certificate in years. Default 3.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string] $InstallPath = 'C:\HarishERP',
    [ValidateSet('web', 'web-salesman', 'web-delivery')]
    [string] $App = 'web',
    [string] $SiteName = '',
    [string] $HostName = '',
    [int] $Port = 443,
    [string] $CertificateThumbprint = '',
    [switch] $GenerateSelfSignedCertificate,
    [string] $CertificateDnsName = '',
    [int] $CertificateYears = 3
)

$ErrorActionPreference = 'Stop'
if (-not $SiteName) {
    $SiteName = if ($App -eq 'web') { 'HarishERP' } else { 'HarishERP-' + ($App -replace '^web-', '') }
}
if ($CertificateYears -lt 1) { throw 'CertificateYears must be at least 1.' }
$physical = Join-Path $InstallPath $App
if (-not (Test-Path -LiteralPath $physical -PathType Container)) {
    throw "SPA folder not found: $physical. Run install.ps1 or publish.ps1 first."
}
$proxyConfig = Join-Path $InstallPath 'deployment\iis\web.config'
if (-not (Test-Path -LiteralPath $proxyConfig)) { $proxyConfig = Join-Path $PSScriptRoot '..\iis\web.config' }
if (-not (Test-Path -LiteralPath $proxyConfig)) {
    throw "Missing deployment\iis\web.config under $InstallPath or $PSScriptRoot."
}
$displayHost = if ($HostName) { $HostName } else { 'localhost' }
$displayUrl = if ($Port -eq 443) { "https://$displayHost" } else { "https://${displayHost}:$Port" }

if (-not $WhatIfPreference) {
    $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $admin.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Run this from an elevated PowerShell (Run as administrator).'
    }
}

if (-not $PSCmdlet.ShouldProcess($SiteName, "Configure IIS HTTPS site for $App -> $displayUrl ($physical)")) {
    $hostPart = if ($HostName) { ":$HostName" } else { ':' }
    Write-Host "Plan: site $SiteName, pool $SiteName, path $physical, binding https://*:$Port$hostPart, web.config copied from $proxyConfig"
    return
}

Import-Module WebAdministration -ErrorAction Stop

if (-not (Get-WebGlobalModule -Name 'RewriteModule' -ErrorAction SilentlyContinue)) {
    throw 'IIS URL Rewrite module is not installed. Install IIS URL Rewrite 2.1, then rerun this script.'
}
try {
    Get-WebConfiguration -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter 'system.webServer/proxy' -ErrorAction Stop | Out-Null
}
catch {
    throw 'IIS Application Request Routing (ARR) is not installed. Install ARR 3.0, then rerun this script.'
}
$proxyEnabled = (Get-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter 'system.webServer/proxy' -Name 'enabled' -ErrorAction SilentlyContinue).Value
if ($proxyEnabled -ne $true) {
    Set-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter 'system.webServer/proxy' -Name 'enabled' -Value $true
    Write-Host 'Enabled ARR server proxy.'
}
try {
    $ws = Get-WindowsOptionalFeature -Online -FeatureName IIS-WebSockets -ErrorAction Stop
    if ($ws.State -ne 'Enabled') {
        Write-Warning 'IIS WebSockets feature is not enabled; SignalR will fall back to long polling. Enable it with Enable-WindowsOptionalFeature -Online -FeatureName IIS-WebSockets.'
    }
}
catch { Write-Warning 'Could not check IIS-WebSockets feature state.' }

if (-not $CertificateThumbprint) {
    if (-not $GenerateSelfSignedCertificate) {
        throw 'Pass -CertificateThumbprint for a certificate in Cert:\LocalMachine\My, or -GenerateSelfSignedCertificate.'
    }
    $dns = if ($CertificateDnsName) { $CertificateDnsName } elseif ($HostName) { $HostName } else { 'localhost' }
    $names = @($dns, 'localhost', $env:COMPUTERNAME) | Where-Object { $_ } | Select-Object -Unique
    $newCert = New-SelfSignedCertificate -DnsName $names -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 `
        -CertStoreLocation 'Cert:\LocalMachine\My' -NotAfter (Get-Date).AddYears($CertificateYears)
    $CertificateThumbprint = $newCert.Thumbprint
    Write-Host "Generated self-signed TLS certificate $CertificateThumbprint for $($names -join ', '). Clients must trust it explicitly."
}
$cert = Get-Item -LiteralPath "Cert:\LocalMachine\My\$CertificateThumbprint" -ErrorAction Stop
if (-not $cert.HasPrivateKey) {
    throw "Certificate $CertificateThumbprint is missing from Cert:\LocalMachine\My or has no private key."
}

# Reverse-proxy config and allowed forwarded-proto server variable.
Copy-Item -LiteralPath $proxyConfig -Destination (Join-Path $physical 'web.config') -Force
$allowed = @(Get-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter 'system.webServer/rewrite/allowedServerVariables' -Name '.' -ErrorAction SilentlyContinue)
if (-not ($allowed | Where-Object { $_.name -eq 'HTTP_X_FORWARDED_PROTO' })) {
    Add-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter 'system.webServer/rewrite/allowedServerVariables' -Name '.' -Value @{ name = 'HTTP_X_FORWARDED_PROTO' } | Out-Null
}

$pool = $SiteName
if (-not (Test-Path -LiteralPath "IIS:\AppPools\$pool")) {
    New-WebAppPool -Name $pool | Out-Null
}
Set-ItemProperty -LiteralPath "IIS:\AppPools\$pool" -Name managedRuntimeVersion -Value ''
Set-ItemProperty -LiteralPath "IIS:\AppPools\$pool" -Name managedPipelineMode -Value 'Integrated'

$site = Get-Website -Name $SiteName -ErrorAction SilentlyContinue
if ($site) {
    Set-ItemProperty -LiteralPath "IIS:\Sites\$SiteName" -Name physicalPath -Value $physical
    Set-ItemProperty -LiteralPath "IIS:\Sites\$SiteName" -Name applicationPool -Value $pool
}
else {
    New-Website -Name $SiteName -PhysicalPath $physical -ApplicationPool $pool -Port $Port -HostHeader $HostName -Ssl | Out-Null
}

$binding = Get-WebBinding -Name $SiteName -Protocol https -Port $Port -ErrorAction SilentlyContinue |
    Where-Object {
        if ($HostName) { $_.bindingInformation -like "*:$Port`:$HostName" }
        else { $_.bindingInformation -like "*:$Port`:" }
    } | Select-Object -First 1
if (-not $binding) {
    $sslFlags = if ($HostName) { 1 } else { 0 }
    New-WebBinding -Name $SiteName -Protocol https -Port $Port -HostHeader $HostName -SslFlags $sslFlags | Out-Null
    $binding = Get-WebBinding -Name $SiteName -Protocol https -Port $Port -ErrorAction Stop |
        Where-Object {
            if ($HostName) { $_.bindingInformation -like "*:$Port`:$HostName" }
            else { $_.bindingInformation -like "*:$Port`:" }
        } | Select-Object -First 1
}
if (-not $binding) { throw "Could not locate the HTTPS binding for site $SiteName on port $Port." }
$binding.AddSslCertificate($CertificateThumbprint, 'My')
Start-Website -Name $SiteName -ErrorAction SilentlyContinue

Write-Host "IIS site $SiteName ready: $displayUrl -> $physical (certificate $CertificateThumbprint)"
Write-Host 'Ensure the HTTPS firewall port is open and the computers/browser trust the certificate.'
