# OrderFlow

[![CI](https://github.com/DanielMeirelesSi/orderflow/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/DanielMeirelesSi/orderflow/actions/workflows/ci.yml)

**Order Management & Processing Platform** — a modular monolith built to demonstrate verifiable software engineering through a small, working ecommerce workflow.

The approved Foundation implements a PostgreSQL-backed product catalog. The local Inventory extension adds transactional stock receipts, reservations, cancellation/confirmation, idempotency and movement history through API and React. Orders, payments, authentication, asynchronous processing and production deployment remain future work. Inventory changes are local and uncommitted pending publication authorization; the badge describes published main, not these unpublished changes.

## Architecture

```text
Browser → React / Node static server → ASP.NET Core host → Catalog / Inventory → PostgreSQL
                                      /health/live         explicit ownership
                                      /health/ready        separate migrations
                                      /openapi/v1.json     atomic stock + history
```

Catalog owns products; Inventory owns balances, reservations, operation receipts and movements. Catalog's lookup contract uses the caller's connection/transaction without a second pool checkout during writes. See [architecture](docs/architecture.md), [Inventory decisions](docs/adr/0003-inventory-atomic-transactions.md) and [requirements](docs/requirements.md).

## Try Inventory locally

The current mission authorizes migrations only in the test database. Start the isolated preview:

```powershell
./scripts/Start-InventoryPreview.ps1
# Restart unchanged images without a build:
./scripts/Start-InventoryPreview.ps1 -SkipBuild
# Stop only Inventory API/web:
./scripts/Start-InventoryPreview.ps1 -Stop
```

Open **[Inventory preview](http://localhost:8081)**, [API readiness](http://localhost:5081/health/ready) and [OpenAPI](http://localhost:5081/openapi/v1.json). Add a product, choose **Manage stock**, receive/reserve units and confirm/cancel reservations. [Manual/API examples and actual verification](docs/inventory-verification.md).

Preview uses `orderflow_test`, schema `inventory_preview`, and loopback ports 8081/5081. Its disposable data disappears if the tmpfs test database is recreated. It does not migrate development or alter the Foundation containers at port 8080. Do not apply the development migration command below for Inventory without separate authorization.

## Requirements

- .NET SDK **10.0.404**, Node.js **24.23.0**, npm **11.21.3**.
- Docker with a running Linux engine and Docker Compose v2 or later.
- PowerShell 7 (`pwsh`) for the shared Windows/Linux verification scripts; GitHub-hosted Ubuntu runners provide it.
- Loopback ports **5080** (API), **5173** (Vite), **8080** (container web), **55432** (development PostgreSQL), **55433** (test PostgreSQL).

The current workspace has verified SDK/Node distributions in ignored `.tools/`. A fresh checkout needs the exact toolchain versions from their official publishers. `scripts/Use-Toolchain.ps1` uses local distributions when present, otherwise validates tools on PATH. It modifies only the current process environment. No global tools, profile changes or paid service are required.

## Run the containers

From the repository root, in PowerShell:

```powershell
# First run only: generates ignored, random local database passwords.
./scripts/Initialize-Local.ps1
docker compose up -d --wait db-dev
docker compose build api web
docker compose run --rm --no-deps api --migrate
docker compose up -d --wait api web
```

Open [OrderFlow](http://localhost:8080), [API readiness](http://localhost:5080/health/ready) and [OpenAPI JSON](http://localhost:5080/openapi/v1.json). Use the `http://` scheme explicitly. OpenAPI is exposed only in Development/Testing. The Compose stack deliberately uses Development and is a **local development configuration**.

Migrations are explicit: application startup never modifies the schema. Readiness remains unsuccessful until the expected migrations and required product columns exist; liveness is independent of the database.

```powershell
docker compose stop                         # preserve development data
docker compose --profile test stop db-test  # test service is opt-in
```

PostgreSQL 18 stores its versioned data directory below `/var/lib/postgresql`. The development volume is mounted at that parent path. Do not replace it with the old `/var/lib/postgresql/data` mount pattern. See the [persistence and isolation ADR](docs/adr/0002-postgresql-test-isolation.md). Do not use `down --volumes` unless you intend to delete the project's development data.

## Run and debug native processes

Stop container API/web first so they release port 5080:

```powershell
docker compose stop api web
. ./scripts/Use-Toolchain.ps1
. ./scripts/Set-LocalEnvironment.ps1
docker compose up -d --wait db-dev
dotnet restore OrderFlow.slnx --locked-mode --configfile NuGet.Config
dotnet run --project src/OrderFlow.Api --configuration Release -- --migrate
dotnet watch --project src/OrderFlow.Api run
```

In a second PowerShell terminal:

```powershell
. ./scripts/Use-Toolchain.ps1 -SkipDotnet
Set-Location apps/web
npm ci --ignore-scripts --no-audit --no-fund
npm run dev
```

Vite serves [the development UI](http://127.0.0.1:5173) and proxies `/api` to port 5080. VS Code can launch the `OrderFlow.Api` launch profile or attach a C# debugger to the running API when a debugger is already installed. Set a breakpoint in `Products/ProductEndpoints.cs`; use browser developer tools for the React request and validation flow. No editor extension is installed automatically.

To add a deliberate schema change, edit the EF model, then use the pinned project-local tool:

```powershell
dotnet tool restore --configfile NuGet.Config
dotnet ef migrations add DescriptiveName --project src/OrderFlow.Modules.Catalog --startup-project src/OrderFlow.Api --context CatalogDbContext --output-dir Persistence/Migrations
# Inventory uses its own project/context/history:
dotnet ef migrations add DescriptiveName --project src/OrderFlow.Modules.Inventory --startup-project src/OrderFlow.Api --context InventoryDbContext --output-dir Persistence/Migrations
```

Review the migration and snapshot, test against an empty test schema, then apply it explicitly. No production connection string belongs in this repository.

## Product API example

```powershell
$product = @{ sku = 'KEY-001'; name = 'Mechanical keyboard'; price = 199.90 } | ConvertTo-Json
Invoke-RestMethod http://127.0.0.1:5080/api/products -Method Post -ContentType application/json -Body $product
Invoke-RestMethod 'http://127.0.0.1:5080/api/products?page=1&pageSize=20'
```

SKUs are trimmed, uppercased and unique. A valid price is a JSON number in BRL between `0.01` and `99999999.99` with at most two decimal places. Invalid input returns 400 Problem Details; an equivalent existing SKU returns 409. Simultaneous creates are protected by PostgreSQL's unique constraint. This is duplicate-SKU protection, not an order/payment idempotency mechanism.

## Verify exactly what CI verifies

```powershell
docker compose --profile test up -d --wait db-test
. ./scripts/Set-LocalEnvironment.ps1
./scripts/Verify-Backend.ps1
./scripts/Verify-Frontend.ps1
```

The scripts require pinned tools and fail on nonzero native exit codes. CI calls the same scripts without skip flags. This local Inventory mission uses `Verify-Frontend.ps1 -SkipInstall` because new host installations are not authorized; npm locks and dependency identities are unchanged. Container builds retain isolated locked dependency restoration.

- **Unit tests:** product rules and Inventory quantities, keys and reservation transitions, reusing the existing domain-unit project.
- **PostgreSQL HTTP integration:** real migrations, isolated schemas, deterministic concurrency/idempotency races, rollback, bounded-pool behavior, histories, health and OpenAPI through `WebApplicationFactory`.
- **Interface tests:** real React components with HTTP simulated at `fetch`; these are **not E2E tests**.
- **HTTP server tests:** actual loopback HTTP tests of the native Node static server and proxy, using a controlled upstream server.

Reports are generated in ignored `artifacts/backend/` (TRX/Cobertura) and `artifacts/frontend/` (JUnit/Cobertura/LCOV). Coverage is measured without an arbitrary minimum threshold. Read [the verification report](docs/foundation-verification.md) for actual results and limits.

Tests refuse the development database. Local tests require the dedicated loopback port 55433 plus `orderflow_test` database/user; GitHub Actions uses its own ephemeral service on 5432. Each HTTP test owns and cleans a random schema in that test database. Missing PostgreSQL is a failure, never a skipped integration suite.

## CI definition

[`.github/workflows/ci.yml`](.github/workflows/ci.yml) runs on PRs targeting `main` and pushes to `main`. Independent Backend and Frontend jobs perform locked installation, formatting, lint/analyzers, types, production builds and tests. They upload only explicit report paths, even after test failure, with seven-day retention. The final **CI / Required** check requires success from both jobs, rejecting failure, cancellation and skipped results. All Actions are fixed to full verified SHAs; token permissions are read-only; obsolete PR runs are cancelled.

The public repository is [DanielMeirelesSi/orderflow](https://github.com/DanielMeirelesSi/orderflow). [Baseline CI](https://github.com/DanielMeirelesSi/orderflow/actions/runs/47113055412) passed **73 tests**. In [PR #1](https://github.com/DanielMeirelesSi/orderflow/pull/1), a controlled business regression failed three original tests and the required gate; GitHub blocked merge for the owner. Restoring the exact approved implementation passed all 73 tests and changed the PR state from `BLOCKED` to `CLEAN`. The active main ruleset requires an up-to-date PR and `CI / Required` from GitHub Actions, without bypass. See [real runs, coverage, artifacts and enforcement evidence](docs/remote-ci-verification.md). The badge reads main's actual workflow state.

OrderFlow is licensed under [MIT](LICENSE), copyright 2026 DanielMeirelesSi. Third-party license notices remain applicable.

## Local configuration and dependency policy

`.env.example` contains placeholders. `Initialize-Local.ps1` generates `.env` without printing values; Git and Docker contexts exclude it. Application logging excludes raw exceptions, request bodies, SQL values and connection strings. Container builds do not receive database credentials; runtime containers receive only the local connection they need. Do not publish `docker inspect`, expanded Compose output or raw process environments: runtime configuration contains the generated local credentials.

API/web run as non-root users with read-only filesystems, dropped Linux capabilities and no-new-privileges. The frontend HTTP server is Node's built-in `node:http`, not an additional package or image. It serves only the production entrypoint/assets, restricts proxying to a fixed API origin and returns sanitized proxy errors. Local database connections explicitly disable unused GSS negotiation; production transport/authentication is a future decision.

Dependency changes require review of identity, stable version/peer compatibility, license, integrity and execution hooks. npm installation scripts are disabled. NuGet and npm lockfiles are generated by their package managers. See [dependency provenance and licenses](docs/dependencies.md) and [the preflight](docs/foundation-preflight.md).

## Next step

Review this local Inventory delivery and authorize commits/publication separately. Define any subsequent order lifecycle as a new mission. Keep the modular monolith and introduce asynchronous infrastructure only when a concrete workflow needs it.
