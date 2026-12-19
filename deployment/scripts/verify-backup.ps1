param(
    [Parameter(Mandatory)][string] $BackupFile,
    [string] $Server,
    [string] $SourceDatabase = 'HarishERP',
    [string] $ScratchDatabase = 'HarishERP_RestoreTest',
    [string] $ScratchDirectory = (Join-Path $env:TEMP 'HarishERP-restore-test'),
    [string] $LogicalData = 'HarishERP',
    [string] $LogicalLog = 'HarishERP_log',
    [switch] $WhatIf
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')
Import-HarishEnv
if (-not $Server) { $Server = Require-Env 'HARISHERP_SQL_SERVER' }
if (-not (Test-Path -LiteralPath $BackupFile)) { throw "Backup file not found: $BackupFile" }
# sqlcmd runs in the server's context, so a relative path resolves against the wrong folder.
$BackupFile = (Resolve-Path -LiteralPath $BackupFile).Path

function Invoke-Sql {
    param([Parameter(Mandatory)][string] $Sql)
    if ($WhatIf) { Write-Host "SQL: $Sql"; return @() }
    $output = & sqlcmd -S $Server -E -b -h -1 -W -s "`t" -Q $Sql 2>&1
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $Sql`n$output" }
    return $output
}

# Compares row and total checks between the source and restored databases.
# The source does not have to be internally balanced for the comparison to succeed.
function Get-Checks {
    param([Parameter(Mandatory)][string] $Database)
    $sql = "SET NOCOUNT ON; SELECT (SELECT COUNT(*) FROM [$Database].dbo.JournalEntries), (SELECT COUNT(*) FROM [$Database].dbo.JournalLines), (SELECT COUNT(*) FROM [$Database].dbo.Invoices), (SELECT ISNULL(SUM(Debit),0) FROM [$Database].dbo.JournalLines), (SELECT ISNULL(SUM(Credit),0) FROM [$Database].dbo.JournalLines), (SELECT ISNULL(SUM(Total),0) FROM [$Database].dbo.Invoices);"
    $line = @(Invoke-Sql $sql)[0]
    $parts = @("$line".Split("`t") | Where-Object { $_ -ne '' })
    if ($parts.Count -ne 6) { throw "Unexpected output: $line" }
    return $parts
}

$safeBackup = $BackupFile.Replace("'", "''")
$safeScratch = $ScratchDatabase.Replace(']', ']]')
$safeDataLogical = $LogicalData.Replace("'", "''")
$safeLogLogical = $LogicalLog.Replace("'", "''")
$dataFile = Join-Path $ScratchDirectory "$ScratchDatabase.mdf"
$logFile = Join-Path $ScratchDirectory "$ScratchDatabase.ldf"
$safeDataFile = $dataFile.Replace("'", "''")
$safeLogFile = $logFile.Replace("'", "''")
$restore = "RESTORE DATABASE [$safeScratch] FROM DISK = N'$safeBackup' WITH MOVE N'$safeDataLogical' TO N'$safeDataFile', MOVE N'$safeLogLogical' TO N'$safeLogFile', REPLACE, RECOVERY;"
$drop = "DROP DATABASE [$safeScratch];"

if ($WhatIf) {
    Invoke-Sql $restore
    Invoke-Sql $drop
    return
}

if (-not (Test-Path -LiteralPath $ScratchDirectory)) { New-Item -ItemType Directory -Path $ScratchDirectory -Force | Out-Null }
try {
    $source = Get-Checks $SourceDatabase
    Invoke-Sql $restore | Out-Null
    $restored = Get-Checks $ScratchDatabase
    if (($source -join ',') -ne ($restored -join ',')) {
        throw "Restore mismatch: source=$($source -join ',') restored=$($restored -join ',')"
    }
    Write-Host "Verified ${BackupFile}: JournalEntries=$($source[0]) JournalLines=$($source[1]) Invoices=$($source[2]) JournalSumDebit=$($source[3]) JournalSumCredit=$($source[4]) InvoiceTotalSum=$($source[5])"
}
finally {
    Invoke-Sql "IF DB_ID('$safeScratch') IS NOT NULL $drop" | Out-Null
}


