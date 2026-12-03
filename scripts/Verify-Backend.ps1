param([switch]$SkipRestore)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Use-Toolchain.ps1" -SkipNode
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot
try {
    if (-not $SkipRestore) {
        dotnet restore OrderFlow.slnx --locked-mode --configfile NuGet.Config
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    dotnet format OrderFlow.slnx --verify-no-changes --no-restore
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet build OrderFlow.slnx --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $testFailed = $false
    foreach ($suite in @(@('OrderFlow.Catalog.UnitTests','unit'), @('OrderFlow.Api.IntegrationTests','integration'))) {
        dotnet test "tests/$($suite[0])" --configuration Release --no-build --logger "trx;LogFileName=$($suite[1]).trx" --collect:'XPlat Code Coverage' --results-directory "artifacts/backend/$($suite[1])"
        if ($LASTEXITCODE -ne 0) { $testFailed = $true }
    }
    if ($testFailed) { exit 1 }
} finally { Pop-Location }
