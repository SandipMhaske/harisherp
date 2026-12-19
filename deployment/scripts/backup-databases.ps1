param(
    [string] $Server,
    [string[]] $TenantDatabases = @('HarishERP'),
    [string] $OutputDir = '',
    [string] $UploadsDir = (Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'src\backend\HarishERP.Api\uploads'),
    [switch] $WhatIf
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')
Import-HarishEnv
if (-not $Server) { $Server = Require-Env 'HARISHERP_SQL_SERVER' }
if (-not $OutputDir) {
    $root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $OutputDir = if ($env:HARISHERP_BACKUP_DIR) { $env:HARISHERP_BACKUP_DIR } else { Join-Path $root 'deployment\backups' }
}
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'

function Invoke-Sql {
    param([Parameter(Mandatory)][string] $Sql)
    if ($WhatIf) { return @() }
    $output = & sqlcmd -S $Server -E -b -h -1 -W -Q $Sql 2>&1
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $Sql`n$output" }
    return $output
}

# AuthServer databases are discovered from the instance (AuthServer*).
$authQuery = @'
SET NOCOUNT ON;
SELECT name FROM sys.databases WHERE name LIKE 'AuthServer%' ORDER BY name;
'@
$authDatabases = @(Invoke-Sql $authQuery | ForEach-Object { "$_".Trim() } | Where-Object { $_ })

$databases = @($TenantDatabases) + $authDatabases | Where-Object { $_ } | Select-Object -Unique
if (-not $WhatIf) { New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null }

foreach ($database in $databases) {
    if ([string]::IsNullOrWhiteSpace($database)) { continue }
    $safeName = $database.Replace(']', ']]')
    $fileName = "{0}_FULL_{1}.bak" -f ($database -replace '[^\w.-]', '_'), $stamp
    $file = Join-Path $OutputDir $fileName
    $safeFile = $file.Replace("'", "''")
    $sql = "BACKUP DATABASE [$safeName] TO DISK = N'$safeFile' WITH INIT, CHECKSUM;"
    if ($WhatIf) { Write-Host "BACKUP $database -> $file" }
    else {
        Invoke-Sql $sql | Out-Null
        Write-Host "Backed up $database to $file"
    }
}

# Invoice/expense attachments live on disk, so a database-only restore loses them.
if (Test-Path -LiteralPath $UploadsDir) {
    $zip = Join-Path $OutputDir ("attachments_{0}.zip" -f $stamp)
    $hasFiles = Get-ChildItem -LiteralPath $UploadsDir -Recurse -File -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($WhatIf) { Write-Host "ZIP $UploadsDir -> $zip" }
    elseif ($hasFiles) {
        Compress-Archive -Path (Join-Path $UploadsDir '*') -DestinationPath $zip -Force
        Write-Host "Archived attachments to $zip"
    }
    else { Write-Host "No attachments to archive" }
}
