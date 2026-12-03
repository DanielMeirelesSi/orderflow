param([switch]$SkipInstall)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Use-Toolchain.ps1" -SkipDotnet
New-Item -ItemType Directory -Force (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/frontend') | Out-Null
Push-Location (Join-Path (Split-Path -Parent $PSScriptRoot) 'apps/web')
try {
    if (-not $SkipInstall) {
        npm ci --ignore-scripts --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    foreach ($check in @('format:check','lint','typecheck','build')) {
        npm run $check
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
    npm run test:ci
    $uiExit = $LASTEXITCODE
    npm run test:server
    $serverExit = $LASTEXITCODE
    if ($uiExit -ne 0 -or $serverExit -ne 0) { exit 1 }
} finally { Pop-Location }
