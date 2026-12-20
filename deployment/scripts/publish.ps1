<#
.SYNOPSIS
    Builds the HarishERP release folder, and optionally a zip with a checksum.

.DESCRIPTION
    Publishes the tenant API and AuthServer in Release, builds the tenant, salesman and
    delivery Angular apps, and copies the runtime documentation plus the idempotent SQL
    scripts into deployment\out.
    With -Package the folder is zipped into artifacts\releases and hashed.

    This is a build helper, not a release gate and not code signing. Run
    deployment\scripts\verify-all.ps1 before shipping. Backups (deployment\backups) and local
    settings are never included.

.PARAMETER Version
    Label used in the zip filename. Defaults to 0.0.0-<yyyyMMdd> so no product version is invented.

.PARAMETER Package
    Zip deployment\out into artifacts\releases\HarishERP-<Version>.zip and write the .sha256 file.

.PARAMETER SkipFrontend
    Skip the Angular builds (backend-only iteration).
#>
param(
    [string] $Version = '',
    [switch] $Package,
    [switch] $SkipFrontend
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$out = Join-Path $root 'deployment\out'
if (-not $Version) {
    $versionFile = Join-Path $root 'VERSION'
    $Version = if (Test-Path -LiteralPath $versionFile) { (Get-Content -LiteralPath $versionFile -Raw).Trim() } else { "0.0.0-$(Get-Date -Format 'yyyyMMdd')" }
}

function Invoke-Native {
    param([string] $Command, [string[]] $Arguments)
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command failed (exit $LASTEXITCODE)" }
}

Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $out | Out-Null

foreach ($p in @(
    @{ Dir = 'api'; Project = 'src\backend\HarishERP.Api\HarishERP.Api.csproj' },
    @{ Dir = 'authserver'; Project = 'src\authserver\HarishERP.AuthServer.Api\HarishERP.AuthServer.Api.csproj' }
)) {
    Write-Host "==> publishing $($p.Dir)"
    Invoke-Native 'dotnet' @(
        'publish', (Join-Path $root $p.Project), '-c', 'Release', '--nologo', '-o', (Join-Path $out $p.Dir)
    )
}

if (-not $SkipFrontend) {
    $ui = Join-Path $root 'src\frontend\harisherp'
    if (-not (Test-Path -LiteralPath (Join-Path $ui 'node_modules'))) {
        Write-Host '==> installing frontend dependencies'
        Invoke-Native 'npm' @('--prefix', $ui, 'ci')
    }
    foreach ($app in @(
        @{ Target = 'web'; Script = 'build'; Dist = 'dist\harisherp' },
        @{ Target = 'web-salesman'; Script = 'build:salesman'; Dist = 'dist\harisherp-salesman' },
        @{ Target = 'web-delivery'; Script = 'build:delivery'; Dist = 'dist\harisherp-delivery' }
    )) {
        Write-Host "==> building $($app.Target)"
        Invoke-Native 'npm' @('--prefix', $ui, 'run', $app.Script)
        $target = Join-Path $out $app.Target
        Copy-Item -LiteralPath (Join-Path $ui $app.Dist) -Destination $target -Recurse
        # The application builder nests static files under browser\; hoist them so the
        # released folder is directly servable by IIS or nginx.
        $browser = Join-Path $target 'browser'
        if (Test-Path -LiteralPath $browser) {
            Get-ChildItem -LiteralPath $browser -Force | Move-Item -Destination $target -Force
            Remove-Item -LiteralPath $browser -Recurse -Force
        }
    }
}

$docs = @('README.md', 'LICENSE', 'SECURITY.md', 'CONTRIBUTING.md', 'CHANGELOG.md', 'VERSION')
foreach ($doc in $docs) {
    $src = Join-Path $root $doc
    if (-not (Test-Path -LiteralPath $src)) { throw "Missing release file: $doc" }
    Copy-Item -LiteralPath $src -Destination (Join-Path $out $doc)
}

$deployOut = Join-Path $out 'deployment'
foreach ($sample in @(
    @{ Src = 'deployment\iis\web.config'; Rel = 'iis\web.config' },
    @{ Src = 'deployment\nginx\harisherp.conf'; Rel = 'nginx\harisherp.conf' },
    @{ Src = 'deployment\scripts\backup-databases.ps1'; Rel = 'scripts\backup-databases.ps1' },
    @{ Src = 'deployment\scripts\configure-iis.ps1'; Rel = 'scripts\configure-iis.ps1' },
    @{ Src = 'deployment\scripts\deploy-release.ps1'; Rel = 'scripts\deploy-release.ps1' },
    @{ Src = 'deployment\scripts\env.ps1'; Rel = 'scripts\env.ps1' },
    @{ Src = 'deployment\scripts\verify-install.ps1'; Rel = 'scripts\verify-install.ps1' }
)) {
    $src = Join-Path $root $sample.Src
    if (-not (Test-Path -LiteralPath $src)) { throw "Missing release file: $($sample.Src)" }
    $dst = Join-Path $deployOut $sample.Rel
    New-Item -ItemType Directory -Path (Split-Path -Parent $dst) -Force | Out-Null
    Copy-Item -LiteralPath $src -Destination $dst
}

$sqlOut = Join-Path $out 'database\migrations'
New-Item -ItemType Directory -Path $sqlOut -Force | Out-Null
foreach ($sql in @('tenant.sql', 'authserver.sql')) {
    $src = Join-Path $root "database\migrations\$sql"
    if (-not (Test-Path -LiteralPath $src)) { throw "Missing release file: database/migrations/$sql" }
    Copy-Item -LiteralPath $src -Destination (Join-Path $sqlOut $sql)
}

# Dev-only settings never belong in a shipped bundle.
Get-ChildItem -LiteralPath $out -Recurse -Filter 'appsettings.Development.json' | Remove-Item -Force

# Secrets belong in appsettings.Production.json overrides or environment variables, never in appsettings.json.
# Fail the release if any published appsettings.json still contains a non-empty secret value.
foreach ($settings in Get-ChildItem -LiteralPath $out -Recurse -Filter 'appsettings.json') {
    try { $json = Get-Content -LiteralPath $settings.FullName -Raw | ConvertFrom-Json }
    catch { throw "Invalid JSON in $($settings.FullName): $($_.Exception.Message)" }
    $secretKeys = @(
        $json.Jwt.Key,
        $json.ConnectionStrings.Default,
        $json.ConnectionStrings.AuthConnection,
        $json.OpenIddict.ApiClientSecret,
        $json.OpenIddict.SigningCertPassword,
        $json.OpenIddict.EncryptionCertPassword,
        $json.Provisioning.SharedSecret,
        $json.Notifications.VapidPrivateKey,
        $json.Email.Password,
        $json.Email.SendGridKey,
        $json.Sms.ApiKey,
        $json.Duo.ClientSecret,
        $json.ExternalAuth.Google.ClientSecret,
        $json.ExternalAuth.GitHub.ClientSecret
    )
    $nonEmpty = @($secretKeys | Where-Object { $_ -and $_.ToString().Trim() })
    if ($nonEmpty.Count -gt 0) { throw "Release appsettings contains non-empty secrets: $($settings.FullName)" }
}

# Fail the build rather than ship data dumps or local secrets.
$leaks = Get-ChildItem -LiteralPath $out -Recurse -File |
    Where-Object { $_.Extension -eq '.bak' -or $_.Name -eq 'appsettings.Development.json' -or $_.Name -like '.env*' -or $_.Name -eq 'LICENSE.md' }
if ($leaks) { throw "Release contains excluded files: $(($leaks | ForEach-Object FullName) -join ', ')" }

Write-Host "Release folder: $out"

if ($Package) {
    $releases = Join-Path $root 'artifacts\releases'
    New-Item -ItemType Directory -Path $releases -Force | Out-Null
    $name = "HarishERP-$Version"
    $zip = Join-Path $releases "$name.zip"
    Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue
    Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zip
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    "$hash *$name.zip" | Set-Content -LiteralPath (Join-Path $releases "$name.zip.sha256")
    Write-Host "Package: $zip"
    Write-Host "SHA256 : $hash"
}
