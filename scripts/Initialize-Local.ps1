$ErrorActionPreference = 'Stop'
$configFile = Join-Path (Split-Path -Parent $PSScriptRoot) '.env'
if (Test-Path -LiteralPath $configFile) { throw '.env already exists; it was not overwritten.' }
$devPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
$testPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
[IO.File]::WriteAllText($configFile, "ORDERFLOW_DEV_PASSWORD=$devPassword`nORDERFLOW_TEST_PASSWORD=$testPassword`n")
Write-Output 'Created ignored local database configuration. Values were not printed.'
