[CmdletBinding()]
param([ValidateSet('Release','Debug')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Harness/P10Battle.Harness.csproj'
$destination = Join-Path $PSScriptRoot 'artifacts/runtime'
& dotnet publish $project -c $Configuration -o $destination --configfile (Join-Path $PSScriptRoot 'NuGet.Config') --nologo
if ($LASTEXITCODE -ne 0) { throw "Standalone publish failed ($LASTEXITCODE)" }
Write-Host "Runtime: $destination"
