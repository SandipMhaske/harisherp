# Loads deployment\.env (gitignored) into the process environment without overriding real env vars.
function Import-HarishEnv {
    param([string] $Path = (Join-Path $PSScriptRoot '..\.env'))
    if (-not (Test-Path -LiteralPath $Path)) { return }
    foreach ($line in Get-Content -LiteralPath $Path) {
        $trim = $line.Trim()
        if (-not $trim -or $trim.StartsWith('#') -or $trim.IndexOf('=') -lt 1) { continue }
        $index = $trim.IndexOf('=')
        $key = $trim.Substring(0, $index).Trim()
        $value = $trim.Substring($index + 1).Trim()
        if ($value.Length -ge 2 -and (($value.StartsWith('"') -and $value.EndsWith('"')) -or ($value.StartsWith("'") -and $value.EndsWith("'")))) {
            $value = $value.Substring(1, $value.Length - 2)
        }
        if (-not [Environment]::GetEnvironmentVariable($key)) {
            [Environment]::SetEnvironmentVariable($key, $value, 'Process')
        }
    }
}

function Require-Env {
    param([Parameter(Mandatory)][string] $Name)
    $value = [Environment]::GetEnvironmentVariable($Name)
    if (-not $value) { throw "$Name must be set (see deployment\.env.example)." }
    return $value
}