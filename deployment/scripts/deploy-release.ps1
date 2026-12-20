<#
.SYNOPSIS
    Deploys a HarishERP release ZIP to a Windows host (manual or CI).
.DESCRIPTION
    Backs up databases/uploads, stops services, expands the release over the install
    directory, restarts services, and runs verify-install.ps1. Build once, promote the
    same ZIP to staging/UAT/production. Run as Administrator.
.PARAMETER ZipPath
    Path to HarishERP-*.zip produced by publish.ps1 -Package.
.PARAMETER InstallDir
    Target install directory. Default: C:\HarishERP.
.PARAMETER AppUrl
    Public app URL passed to verify-install.ps1 (optional).
.PARAMETER SkipBackup
    Skip the backup step (not recommended for UAT/production).
#>
param(
    [Parameter(Mandatory)][string] $ZipPath,
    [string] $InstallDir = 'C:\HarishERP',
    [string] $AppUrl = '',
    [switch] $SkipBackup
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $ZipPath)) { throw "Zip not found: $ZipPath" }

$backupScript = Join-Path $InstallDir 'deployment\scripts\backup-databases.ps1'
if (-not $SkipBackup) {
    if (Test-Path -LiteralPath $backupScript) {
        & powershell -ExecutionPolicy Bypass -File $backupScript
        if ($LASTEXITCODE -ne 0) { throw "Backup failed (exit $LASTEXITCODE)" }
    } else {
        Write-Warning "Backup script not found at $backupScript; skipping backup."
    }
}

foreach ($name in @('HarishERP.Api', 'HarishERP.AuthServer')) {
    $svc = Get-Service -Name $name -ErrorAction SilentlyContinue
    if ($svc -and $svc.Status -ne 'Stopped') { Stop-Service -Name $name -Force }
}

$stage = Join-Path $env:TEMP ("harisherp-deploy-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage -Force | Out-Null
try {
    Expand-Archive -LiteralPath $ZipPath -DestinationPath $stage -Force
    $root = $stage
    $entries = @(Get-ChildItem -LiteralPath $stage)
    if ($entries.Count -eq 1 -and $entries[0].PSIsContainer) { $root = $entries[0].FullName }
    foreach ($dir in @('api', 'authserver', 'web', 'web-salesman', 'web-delivery', 'database', 'deployment')) {
        $src = Join-Path $root $dir
        if (Test-Path -LiteralPath $src) {
            $dst = Join-Path $InstallDir $dir
            New-Item -ItemType Directory -Path $dst -Force | Out-Null
            Copy-Item -LiteralPath (Join-Path $src '*') -Destination $dst -Recurse -Force
        }
    }
    foreach ($file in @('README.md', 'LICENSE', 'SECURITY.md', 'CONTRIBUTING.md', 'VERSION')) {
        $src = Join-Path $root $file
        if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $InstallDir $file) -Force }
    }
}
finally {
    Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
}

foreach ($name in @('HarishERP.Api', 'HarishERP.AuthServer')) {
    $svc = Get-Service -Name $name -ErrorAction SilentlyContinue
    if ($svc) { Start-Service -Name $name }
}

$verify = Join-Path $InstallDir 'deployment\scripts\verify-install.ps1'
if (Test-Path -LiteralPath $verify) {
    $args = @('-ExecutionPolicy', 'Bypass', '-File', $verify)
    if ($AppUrl) { $args += @('-AppUrl', $AppUrl) }
    & powershell @args
    if ($LASTEXITCODE -ne 0) { throw "verify-install.ps1 failed (exit $LASTEXITCODE)" }
}
Write-Host "Deploy complete: $ZipPath -> $InstallDir"
