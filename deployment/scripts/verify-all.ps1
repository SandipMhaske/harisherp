<#
.SYNOPSIS
    Runs the local verification gate and keeps one log per step.

.DESCRIPTION
    Every step runs even when an earlier one fails, the summary records PASS/FAIL/SKIP
    with timings, and the script exits 1 if anything failed.

    Steps: backend and AuthServer xUnit suites; tenant, salesman and delivery Angular builds;
    tenant Karma; tenant Playwright E2E (when a browser is found).

    Runs the local verification steps and writes one timestamped log per step under
    artifacts\verification. This is a local runner, not a hosted CI or release gate.

.PARAMETER EvidenceRoot
    Root folder for timestamped logs. Defaults to artifacts\verification.
#>
param(
    [string] $EvidenceRoot = 'artifacts\verification'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$evidence = [System.IO.Path]::GetFullPath((Join-Path $root (Join-Path $EvidenceRoot (Get-Date -Format 'yyyyMMdd-HHmmss'))))
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$summary = Join-Path $evidence 'summary.txt'
$results = New-Object System.Collections.Generic.List[string]

foreach ($tool in @('dotnet', 'npm', 'npx')) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool was not found on PATH." }
}

function Add-Result {
    param(
        [Parameter(Mandatory)][string] $Name,
        [Parameter(Mandatory)][string] $Status,
        [Parameter(Mandatory)][string] $Log,
        [TimeSpan] $Duration = [TimeSpan]::Zero
    )
    $results.Add(('{0,-5} {1,-28} {2,7}  {3}' -f $Status, $Name, $Duration.ToString('mm\:ss'), $Log))
    $results | Set-Content -LiteralPath $summary
}

function Write-Skip {
    param(
        [Parameter(Mandatory)][string] $Name,
        [Parameter(Mandatory)][string] $Reason
    )
    $log = Join-Path $evidence "$Name.log"
    "SKIPPED: $Reason" | Set-Content -LiteralPath $log
    Add-Result $Name 'SKIP' $log
    Write-Host "==> $Name (skipped: $Reason)"
}

function Invoke-Step {
    param(
        [Parameter(Mandatory)][string] $Name,
        [Parameter(Mandatory)][string] $Command,
        [string[]] $Arguments = @(),
        [Parameter(Mandatory)][string] $WorkingDirectory
    )
    $log = Join-Path $evidence "$Name.log"
    Write-Host "==> $Name"
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    $exit = 0
    Push-Location $WorkingDirectory
    try {
        # Native tools report warnings on stderr; keep them in the log instead of aborting the step.
        $ErrorActionPreference = 'Continue'
        & $Command @Arguments 2>&1 | Tee-Object -FilePath $log
        $exit = $LASTEXITCODE
    }
    catch {
        "ERROR: $($_.Exception.Message)" | Add-Content -LiteralPath $log
        $exit = 1
    }
    finally {
        Pop-Location
        $watch.Stop()
        $ErrorActionPreference = 'Stop'
    }

    if ($exit -eq 0) {
        Add-Result $Name 'PASS' $log $watch.Elapsed
    }
    else {
        Add-Result $Name 'FAIL' $log $watch.Elapsed
        Write-Host "     failed (exit $exit) - see $log"
    }
}

function Ensure-Dependencies {
    param(
        [Parameter(Mandatory)][string] $Directory,
        [Parameter(Mandatory)][string] $Name
    )
    if (-not (Test-Path -LiteralPath (Join-Path $Directory 'node_modules'))) {
        Invoke-Step "$Name-install" 'npm' @('ci') $Directory
    }
}

# Karma/Playwright launch ChromeHeadless through CHROME_BIN.
$browser = $false
foreach ($candidate in @(
    $env:CHROME_BIN,
    'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe',
    'C:\Program Files\Microsoft\Edge\Application\msedge.exe',
    'C:\Program Files\Google\Chrome\Application\chrome.exe',
    'C:\Program Files (x86)\Google\Chrome\Application\chrome.exe'
)) {
    if ($candidate -and (Test-Path -LiteralPath $candidate)) {
        $env:CHROME_BIN = $candidate
        $browser = $true
        break
    }
}
if (-not $browser) {
    foreach ($name in @('chrome', 'google-chrome', 'chromium')) {
        $found = Get-Command $name -ErrorAction SilentlyContinue
        if ($found) {
            $env:CHROME_BIN = $found.Source
            $browser = $true
            break
        }
    }
}

$tenantUi = Join-Path $root 'src\frontend\harisherp'

Invoke-Step 'backend-tests' 'dotnet' @('test', 'src/backend/HarishERP.slnx', '--nologo') $root
Invoke-Step 'authserver-tests' 'dotnet' @('test', 'src/authserver/HarishERP.AuthServer.slnx', '--nologo') $root

Ensure-Dependencies -Directory $tenantUi -Name 'tenant-ui'
Invoke-Step 'tenant-ui-build' 'npx' @('ng', 'build') $tenantUi
Invoke-Step 'salesman-ui-build' 'npx' @('ng', 'build', 'harisherp-salesman') $tenantUi
Invoke-Step 'delivery-ui-build' 'npx' @('ng', 'build', 'harisherp-delivery') $tenantUi
Invoke-Step 'tenant-ui-unit' 'npm' @('test', '--', '--watch=false', '--browsers=ChromeHeadless') $tenantUi

if ($browser) {
    Invoke-Step 'tenant-e2e' 'npm' @('run', 'test:e2e') $tenantUi
}
else {
    Write-Skip 'tenant-e2e' 'no Chrome/Edge/Chromium binary found (set CHROME_BIN)'
}

Write-Host ''
Write-Host "Verification evidence: $evidence"
Get-Content -LiteralPath $summary

$pass = @($results | Where-Object { $_ -like 'PASS*' }).Count
$skip = @($results | Where-Object { $_ -like 'SKIP*' }).Count
$fail = @($results | Where-Object { $_ -like 'FAIL*' }).Count
Write-Host "Result: $pass passed, $fail failed, $skip skipped."

if ($fail -gt 0) { exit 1 }
exit 0
