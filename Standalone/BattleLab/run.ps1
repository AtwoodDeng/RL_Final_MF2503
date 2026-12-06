[CmdletBinding()]
param(
    [ValidateSet('help','validate','battle','rl')][string]$Mode = 'help',
    [string]$DataTableDir,
    [string]$Config
)
$ErrorActionPreference = 'Stop'
$harness = Join-Path $PSScriptRoot 'artifacts/runtime/P10Battle.Harness.dll'
if (-not (Test-Path -LiteralPath $harness)) { throw 'Run build.ps1 first.' }
if ($Mode -eq 'help') {
    & dotnet $harness --help
} else {
    if (-not $DataTableDir) { throw '-DataTableDir is required.' }
    $snapshot = (Resolve-Path -LiteralPath $DataTableDir).Path
    if (-not (Test-Path -LiteralPath (Join-Path $snapshot 'manifest.json'))) { throw 'Snapshot manifest.json is required.' }
    $arguments = @($harness, '--repo-root', $PSScriptRoot, '--datatable-dir', $snapshot)
    if ($Mode -eq 'rl') {
        $arguments += '--rl-stdio'
    } else {
        if (-not $Config) { throw '-Config is required for validate/battle.' }
        $configPath = (Resolve-Path -LiteralPath $Config).Path
        $runName = 'run_' + (Get-Date -Format 'yyyyMMdd_HHmmss_fff') + '_' + [guid]::NewGuid().ToString('N').Substring(0,8)
        $output = Join-Path $PSScriptRoot ('out/BattleLab/' + $runName)
        $arguments += @('--config', $configPath, '--out', $output)
        if ($Mode -eq 'validate') { $arguments += '--validate-only' }
    }
    & dotnet @arguments
}
if ($LASTEXITCODE -ne 0) { throw "Harness exited with code $LASTEXITCODE" }
