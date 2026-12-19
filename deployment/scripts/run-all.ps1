param([switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')
Import-HarishEnv
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$apiUrl = Require-Env 'HARISHERP_API_URL'
$authUrl = Require-Env 'HARISHERP_AUTH_URL'
$erpUrl = Require-Env 'HARISHERP_ERP_UI_URL'
$salesmanUrl = Require-Env 'HARISHERP_SALESMAN_UI_URL'
$deliveryUrl = Require-Env 'HARISHERP_DELIVERY_UI_URL'

function Start-Term($title, $workdir, $command) {
  Start-Process powershell -ArgumentList @('-NoExit','-ExecutionPolicy','Bypass','-Command', "`$host.UI.RawUI.WindowTitle='$title'; Set-Location -LiteralPath '$workdir'; $command") | Out-Null
}

function Wait-ForHttp($name, $url, $timeoutSeconds = 120) {
  $deadline = (Get-Date).AddSeconds($timeoutSeconds)
  while ((Get-Date) -lt $deadline) {
    try {
      Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 3 | Out-Null
      Write-Host "READY $name  $url"
      return $true
    } catch { Start-Sleep -Seconds 2 }
  }
  Write-Warning "Timed out waiting for $name at $url; check the '$name' PowerShell window."
  return $false
}

$api = Join-Path $root 'src/backend/HarishERP.Api'
$auth = Join-Path $root 'src/authserver/HarishERP.AuthServer.Api'
$ui = Join-Path $root 'src/frontend/harisherp'

if (-not (Test-Path $api)) { throw "Repo root not found: $root" }

if (-not (Test-Path (Join-Path $ui 'node_modules'))) {
  Write-Host 'node_modules not found; running npm install...'
  Push-Location $ui
  try { npm install } finally { Pop-Location }
}

Start-Term 'HarishERP AuthServer' $auth 'dotnet run --launch-profile AuthServer'
Start-Sleep -Seconds 2
Start-Term 'HarishERP API' $api 'dotnet run'
Start-Term 'HarishERP ERP UI' $ui 'npm run start'
Start-Term 'HarishERP Salesman UI' $ui 'npm run start:salesman'
Start-Term 'HarishERP Delivery UI' $ui 'npm run start:delivery'

$checks = @(
  @{ Name = 'HarishERP AuthServer'; Url = "$authUrl/api/auth/status" },
  @{ Name = 'HarishERP API';       Url = "$apiUrl/api/auth/status" },
  @{ Name = 'HarishERP ERP UI';    Url = "$erpUrl/login" },
  @{ Name = 'HarishERP Salesman UI'; Url = "$salesmanUrl/login" },
  @{ Name = 'HarishERP Delivery UI'; Url = "$deliveryUrl/login" }
)
foreach ($check in $checks) { [void](Wait-ForHttp $check.Name $check.Url) }

if (-not $NoBrowser) {
  Start-Process $erpUrl | Out-Null
  Start-Process $salesmanUrl | Out-Null
  Start-Process $deliveryUrl | Out-Null
}

Write-Host 'Started:'
Write-Host "  AuthServer  $authUrl"
Write-Host "  API         $apiUrl"
Write-Host "  ERP UI      $erpUrl"
Write-Host "  Salesman UI $salesmanUrl"
Write-Host "  Delivery UI $deliveryUrl"
Write-Host 'Close the opened PowerShell windows to stop services.'