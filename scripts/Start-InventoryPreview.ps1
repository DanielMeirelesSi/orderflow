param([switch]$SkipBuild, [switch]$Stop)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot
try {
    . "$PSScriptRoot/Set-LocalEnvironment.ps1"
    $prefix = 'Host=127.0.0.1;Port=55433;Database=orderflow_test;Username=orderflow_test;'
    if (-not $env:ORDERFLOW_TEST_CONNECTION.StartsWith($prefix, [StringComparison]::Ordinal)) {
        throw 'Refusing a connection outside the isolated local test database.'
    }
    $previous = $env:ORDERFLOW_INVENTORY_CONNECTION
    $env:ORDERFLOW_INVENTORY_CONNECTION = $env:ORDERFLOW_TEST_CONNECTION.Replace('Host=127.0.0.1;Port=55433;', 'Host=db-test;Port=5432;') + ';Search Path=inventory_preview'
    try {
        if ($Stop) {
            docker compose -f compose.inventory.yaml stop
            if ($LASTEXITCODE -ne 0) { throw 'Preview stop failed.' }
            return
        }
        docker compose -f compose.yaml --profile test up -d --wait db-test
        if ($LASTEXITCODE -ne 0) { throw 'The dedicated test database is unavailable.' }
        docker compose -f compose.yaml --profile test exec -T db-test psql -U orderflow_test -d orderflow_test --set=ON_ERROR_STOP=1 --command='CREATE SCHEMA IF NOT EXISTS inventory_preview'
        if ($LASTEXITCODE -ne 0) { throw 'Preview schema initialization failed.' }
        if (-not $SkipBuild) {
            $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
            $staging = [IO.Path]::GetFullPath((Join-Path $tempRoot ('OrderFlow-Inventory-' + [Guid]::NewGuid().ToString('N'))))
            if (-not $staging.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe staging path.' }
            $previousContext = $env:ORDERFLOW_INVENTORY_BUILD_CONTEXT
            try {
                [IO.Directory]::CreateDirectory($staging) | Out-Null
                $rootFiles = @('.dockerignore', 'global.json', 'NuGet.Config', 'Directory.Build.props', 'Directory.Packages.props', 'OrderFlow.slnx')
                $candidates = @(git -c core.quotepath=false ls-files --cached --others --exclude-standard | Sort-Object -Unique)
                if ($LASTEXITCODE -ne 0) { throw 'Unable to enumerate build inputs.' }
                foreach ($relative in $candidates) {
                    if ($relative -notin $rootFiles -and $relative -notmatch '^(src/|apps/web/)') { continue }
                    if ($relative -match '(^|/)(\.env(?:\.|$)|bin/|obj/|node_modules/|dist/|coverage/|artifacts/|\.tools/)') { continue }
                    $source = [IO.Path]::GetFullPath((Join-Path $projectRoot $relative))
                    $rootPrefix = [IO.Path]::GetFullPath($projectRoot).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
                    if (-not $source.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Build source escaped project.' }
                    if ((Get-Item -LiteralPath $source).LinkType) { throw 'Symbolic links are not supported build inputs.' }
                    $destination = Join-Path $staging $relative
                    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
                    [IO.File]::WriteAllBytes($destination, [IO.File]::ReadAllBytes($source))
                }
                $env:ORDERFLOW_INVENTORY_BUILD_CONTEXT = $staging
                docker compose -f compose.inventory.yaml build api web
                if ($LASTEXITCODE -ne 0) { throw 'Preview image build failed.' }
            } finally {
                $env:ORDERFLOW_INVENTORY_BUILD_CONTEXT = $previousContext
                $resolvedStaging = [IO.Path]::GetFullPath($staging)
                if (-not $resolvedStaging.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -or
                    -not [IO.Path]::GetFileName($resolvedStaging).StartsWith('OrderFlow-Inventory-', [StringComparison]::Ordinal)) { throw 'Refusing unsafe staging cleanup.' }
                if (Test-Path -LiteralPath $resolvedStaging) { Remove-Item -LiteralPath $resolvedStaging -Recurse -Force }
            }
        }
        docker compose -f compose.inventory.yaml run --rm --no-deps api --migrate
        if ($LASTEXITCODE -ne 0) { throw 'Preview test-schema migration failed.' }
        docker compose -f compose.inventory.yaml up -d --wait api web
        if ($LASTEXITCODE -ne 0) { throw 'Preview startup failed.' }
        Write-Output 'Inventory preview: http://localhost:8081; API: http://localhost:5081; test data only, schema inventory_preview.'
    } finally { $env:ORDERFLOW_INVENTORY_CONNECTION = $previous }
} finally { Pop-Location }
