$ErrorActionPreference = 'Stop'
$configFile = Join-Path (Split-Path -Parent $PSScriptRoot) '.env'
if (-not (Test-Path -LiteralPath $configFile)) { throw 'Run scripts/Initialize-Local.ps1 first.' }
$localValues = @{}
foreach ($line in Get-Content -LiteralPath $configFile) {
    if ($line -match '^(ORDERFLOW_(DEV|TEST)_PASSWORD)=([A-Fa-f0-9]{48})$') { $localValues[$Matches[1]] = $Matches[3] }
}
if ($localValues.Count -ne 2) { throw 'Expected two generated local passwords in .env.' }
$env:ConnectionStrings__Catalog = "Host=127.0.0.1;Port=55432;Database=orderflow_dev;Username=orderflow_dev;Password=$($localValues.ORDERFLOW_DEV_PASSWORD);Include Error Detail=false;GSS Encryption Mode=Disable"
$env:ORDERFLOW_TEST_CONNECTION = "Host=127.0.0.1;Port=55433;Database=orderflow_test;Username=orderflow_test;Password=$($localValues.ORDERFLOW_TEST_PASSWORD);Include Error Detail=false;GSS Encryption Mode=Disable"
