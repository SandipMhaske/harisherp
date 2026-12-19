<#
.SYNOPSIS
    Remove generated build/test artifacts from a HarishERP source distribution.

.DESCRIPTION
    Safe cleanup: removes bin/obj/dist/test results only. Does NOT delete
    artifacts/ backups, evidence, databases, node_modules, secrets or source.
    Use -WhatIf to preview. `artifacts/` is not source distribution content
    (.gitignore), but backups/evidence are preserved on disk unless you choose
    to move/remove them yourself.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$Root = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent)
)

$root = (Resolve-Path $Root).Path
Write-Host "Cleaning generated artifacts under $root"

$names = @('bin','obj','dist','out','test-results','TestResults','coverage','.nyc_output')

# Enumerate first; mutate after. Skip node_modules internals to avoid deleting package contents.
$targets = Get-ChildItem -Recurse -Directory -Path $root -Force -ErrorAction SilentlyContinue |
    Where-Object { $names -contains $_.Name -and $_.FullName -notmatch '\\node_modules\\' } |
    Sort-Object { $_.FullName.Length } -Descending

foreach ($t in $targets) {
    if ($PSCmdlet.ShouldProcess($t.FullName, 'Remove generated directory')) {
        Remove-Item -LiteralPath $t.FullName -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host 'Done. artifacts/, node_modules, databases and secrets were left untouched.'
