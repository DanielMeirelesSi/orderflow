param([switch]$SkipNode, [switch]$SkipDotnet)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$localSdk = Join-Path $projectRoot '.tools/dotnet'
$localNode = Join-Path $projectRoot '.tools/node/node-v24.23.0-win-x64'
if (Test-Path (Join-Path $localSdk 'dotnet.exe')) {
    $env:DOTNET_ROOT = $localSdk
    $env:PATH = "$localSdk$([IO.Path]::PathSeparator)$env:PATH"
}
if (Test-Path (Join-Path $localNode 'node.exe')) {
    $env:PATH = "$localNode$([IO.Path]::PathSeparator)$env:PATH"
}
$env:DOTNET_CLI_HOME = Join-Path $projectRoot '.tools/dotnet-home'
$env:NUGET_PACKAGES = Join-Path $projectRoot '.tools/nuget-packages'
$env:npm_config_cache = Join-Path $projectRoot '.tools/npm-cache'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
if (-not $SkipDotnet -and (dotnet --version) -ne '10.0.404') { throw 'SDK 10.0.404 required.' }
if (-not $SkipNode) {
    if ((node --version) -ne 'v24.23.0') { throw 'Node 24.23.0 required.' }
    if ((npm --version) -ne '11.21.3') { throw 'npm 11.21.3 required.' }
}
