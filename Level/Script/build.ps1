$ErrorActionPreference = 'Stop'
$levelRepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$levelProject = Join-Path $PSScriptRoot 'Harness/P10.Level.Harness.csproj'
$levelOutput = Join-Path $levelRepoRoot 'out/BattleLab/level_harness'
# Requires the existing local Framework/Core builds; does not rebuild Unity or alter the default executable.
& dotnet restore $levelProject --configfile (Join-Path $levelRepoRoot 'Tools/BattleLab/NuGet.config')
if ($LASTEXITCODE -ne 0) { throw "Level Harness restore failed ($LASTEXITCODE)" }
& dotnet build $levelProject -c Release -o $levelOutput --no-restore
if ($LASTEXITCODE -ne 0) { throw "Level Harness build failed ($LASTEXITCODE)" }
