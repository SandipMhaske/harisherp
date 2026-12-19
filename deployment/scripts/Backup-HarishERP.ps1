<#
.SYNOPSIS
  HarishERP backup -> local folder -> (optional) Google Drive sync folder and/or Gmail.

  Minimal wrapper over existing SQL-native backups. Reuses verify-backup.ps1 for restore proof.

  "Cloud backup (no API key)" reference (see README in output): install Google Drive for
  Desktop on your Google/Gmail account and point -SyncFolder at your synced Drive folder.
  Files then auto-sync to your cloud. No Google API key, no app code. (snippet: Cloud Backup
  Google Drive for Desktop.) -SendGmail is a SEPARATE option that emails the artifact via
  Gmail SMTP + app password; it is not verified in this environment.

.PARAMETER SendGmail
  Also email the artifact as an attachment via Gmail SMTP (smtp.gmail.com:587) + app password.
  Secrets from parameters or env BACKUP_GMAIL_USER / BACKUP_GMAIL_APP_PASSWORD / BACKUP_GMAIL_TO.
  NOTE: '.bak' contains your full business data; Gmail is not a durable primary backup;
  attachment size limits apply; NO encryption is applied here. NOT tested without real Gmail creds.
#>
param(
    [string] $Server,
    [string] $Database = 'HarishERP',
    [string] $BackupRoot = '',
    [string] $SyncFolder = '',                 # e.g. G:\My Drive\HarishERP-Backups  (Google Drive for Desktop; no API key)
    [switch] $Verify,                          # restore-to-scratch + count check
    [string] $ScratchDirectory = "$env:TEMP\HarishERP-restore-test",
    [string] $LogicalData = 'HarishERP',
    [string] $LogicalLog = 'HarishERP_log',
    [switch] $SendGmail,
    [string] $GmailUser = $env:BACKUP_GMAIL_USER,
    [string] $GmailAppPassword = $env:BACKUP_GMAIL_APP_PASSWORD,
    [string] $GmailTo = $env:BACKUP_GMAIL_TO,
    [string] $GmailFrom = $env:BACKUP_GMAIL_USER
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'env.ps1')
Import-HarishEnv
if (-not $Server) { $Server = Require-Env 'HARISHERP_SQL_SERVER' }
if (-not $BackupRoot) {
    $root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $BackupRoot = if ($env:HARISHERP_BACKUP_DIR) { $env:HARISHERP_BACKUP_DIR } else { Join-Path $root 'deployment\backups' }
}
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$safeDb = $Database.Replace(']', ']]')
$safeFileDb = $Database -replace '[^\w.-]', '_'

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { throw "sqlcmd not found. Install SQL Server command-line tools." }
New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null

# 1. SQL-native FULL backup, INIT + CHECKSUM (same contract as backup-databases.ps1 / verify-backup.ps1).
$bak = Join-Path $BackupRoot ("{0}_FULL_{1}.bak" -f $safeFileDb, $stamp)
$safeBak = $bak.Replace("'", "''")
& sqlcmd -S $Server -E -b -Q "BACKUP DATABASE [$safeDb] TO DISK = N'$safeBak' WITH INIT, CHECKSUM;"
if ($LASTEXITCODE -ne 0) { throw "sqlcmd BACKUP failed for [$Database]." }
Write-Host "Backed up [$Database] -> $bak"

# 2. Copy into a cloud-synced folder (Google Drive for Desktop / Gmail Google account; NO API key).
if (-not [string]::IsNullOrWhiteSpace($SyncFolder)) {
    New-Item -ItemType Directory -Path $SyncFolder -Force | Out-Null
    Copy-Item -LiteralPath $bak -Destination (Join-Path $SyncFolder (Split-Path $bak -Leaf)) -Force
    Write-Host "Copied to sync folder $SyncFolder (Drive/Gmail Google account auto-syncs; verify it uploaded)."
}

# 3. Prove restorable: scratch DB + JournalEntries/JournalLines/Invoices count match.
if ($Verify) {
    & powershell -NoProfile -File (Join-Path $PSScriptRoot 'verify-backup.ps1') `
        -BackupFile $bak -Server $Server -SourceDatabase $Database `
        -LogicalData $LogicalData -LogicalLog $LogicalLog -ScratchDirectory $ScratchDirectory
    if ($LASTEXITCODE -ne 0) { throw "verify-backup.ps1 failed." }
}

# 4. OPTIONAL Gmail SMTP email of the artifact (app password; NOT tested here; not encrypted).
if ($SendGmail) {
    if ([string]::IsNullOrWhiteSpace($GmailUser) -or [string]::IsNullOrWhiteSpace($GmailAppPassword) -or [string]::IsNullOrWhiteSpace($GmailTo)) {
        throw "SendGmail requires GmailUser, GmailAppPassword (Gmail app password, NOT account password), GmailTo (env BACKUP_GMAIL_* or params)."
    }
    $smtp = New-Object System.Net.Mail.SmtpClient('smtp.gmail.com', 587)
    $smtp.EnableSsl = $true
    $smtp.Credentials = New-Object System.Net.NetworkCredential($GmailUser, $GmailAppPassword)
    $msg = New-Object System.Net.Mail.MailMessage
    $msg.From = $GmailFrom
    $msg.To.Add($GmailTo)
    $msg.Subject = "HarishERP backup $safeFileDb $stamp"
    $msg.Body = "Full SQL backup. Restore: RESTORE DATABASE ... WITH MOVE, REPLACE, then run deployment\scripts\verify-backup.ps1. Contains sensitive data; secure it. Secrets are NOT in this file."
    $attachment = New-Object System.Net.Mail.Attachment($bak)
    $msg.Attachments.Add($attachment)
    $smtp.Send($msg)
    Write-Host "Emailed backup to $GmailTo via Gmail SMTP."
}

Write-Host "Artifact: $bak"
