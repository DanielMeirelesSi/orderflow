# OrderFlow Foundation Implementation Plan

> For execution after explicit approval: implement locally and incrementally using the executing-plans workflow. This document grants no permission for installations, commits, pushes, remote repository creation or deployment.

**Goal:** Deliver a small, demonstrably working product-registration slice and a reproducible engineering foundation for a future order-processing platform.

**Architecture:** A modular monolith with an ASP.NET Core host and one Catalog module containing product rules, HTTP endpoints and EF Core persistence. React uses the HTTP API; PostgreSQL is the only datastore. No generic repository, mediator, CQRS, message broker or distributed infrastructure.

**Stack:** .NET 10 / ASP.NET Core, EF Core 10 / Npgsql, PostgreSQL 18, React / TypeScript / Vite, xUnit, Vitest, Docker Compose and GitHub Actions. Researched version candidates and execution boundaries are in [the preflight](../../foundation-preflight.md).

**Spec:** The user's Foundation brief, transcribed into the scope and acceptance criteria below. All decisions in this plan are proposals awaiting approval.

## Global constraints

- Only Foundation; inventory reservation, payments, orders, authentication, authorization, retries, idempotency infrastructure, RabbitMQ, OpenTelemetry, Prometheus, Grafana, Semgrep, Gitleaks, Trivy and browser E2E automation belong to later phases.
- No real customer data, secret inspection, global config edits, paid service provisioning, remote repository creation, commit, push or deploy.
- External dependency installation/execution requires user approval of the preflight manifest. New direct packages or unexpected lifecycle scripts require a separate decision.
- Use supported stable versions, exact package versions, committed lockfiles, verified full action SHAs with version comments, and container digests; resolve missing pins rather than inventing them.
- README, architecture, ADRs, requirements and developer instructions are in English. No claims of successful checks without actual execution evidence.
- API and development database are local-only. No public production exposure before later authentication and deployment work.

## Approaches and decisions

Use local application processes with project-local .NET/Node toolchains and Compose databases for daily development. This supports direct debugging and hot reload without modifying the installed SDKs, user profile or global PATH. Also supply container execution of API/frontend for portability and acceptance checks.

A fully containerized development loop is viable and avoids native SDK extraction, but depends on a working Docker engine even for unit tests and complicates interactive debugging. Do not make it the only development path. A PostgreSQL installed directly on Windows would add global state and make isolation harder, so it is not proposed.

Separate only the API host and Catalog module, rather than introducing Domain/Application/Infrastructure assemblies for each future module. This creates a real module boundary with little scaffolding. Enforce ownership by placing Catalog persistence and product behavior in Catalog; the host only composes and configures it. Do not create empty future modules.

Use EF Core directly within the module, with explicit migrations and database constraints. PostgreSQL integration tests exercise the actual provider. EF InMemory/SQLite would miss PostgreSQL precision, unique-constraint and migration behavior, so they do not substitute for persistence tests.

## Vertical slice contract

Register and browse a catalog of products. This is sufficient to prove the database, API, UI and failure handling without implementing stock operations early.

| Field | Rule |
| --- | --- |
| `id` | Server-generated UUID. |
| `sku` | Trim and uppercase invariant; 1–32 ASCII characters matching `[A-Z0-9][A-Z0-9_-]{0,31}`. Unique after normalization. |
| `name` | Trimmed, nonempty, maximum 120 UTF-16 code units; reject null and whitespace-only input. |
| `price` | Required JSON number in BRL, decimal with at most two fractional digits, between `0.01` and `99999999.99`; PostgreSQL `numeric(10,2)`. Reject excess precision instead of rounding silently. |

- `POST /api/products`: successful create returns 201, representation and a usable Location header; invalid/missing/null/malformed fields return 400 Problem Details; normalized SKU collision returns 409 Problem Details. Database uniqueness, not a preflight query alone, guarantees correctness under simultaneous requests.
- `GET /api/products/{id}`: returns 200 or 404; used by the create Location header.
- `GET /api/products?page=1&pageSize=20`: returns `{ items, page, pageSize, totalCount }`, stable SKU ordering; empty catalog returns `items: []`; invalid page or pageSize returns 400; pageSize maximum 100. Unknown query parameters do not change results.
- `GET /health/live`: process liveness independent of the database. `GET /health/ready`: checks PostgreSQL connectivity, returns 503 when unavailable, does not expose connection details.
- `/openapi/v1.json`: documents request/response contracts and error statuses in development/testing. Use first-party OpenAPI generation; no extra documentation UI package initially.
- Database outages produce sanitized 503 for affected catalog requests; unexpected failures produce sanitized 500. Logs retain diagnostic context without request bodies, credentials or connection strings.
- Frontend: accessible form and paged list, loading/empty/success/error states, clear field and duplicate-SKU feedback, prevent overlapping submissions, support recovery after a network failure. Validate unexpected JSON before using it. Duplicate SKU protection is not a general idempotency guarantee.
- Use same-origin `/api` URLs via Vite proxy locally and the web container proxy in Compose. Keep credentials on the server; frontend configuration contains no secrets.

## Planned structure

```text
.github/workflows/ci.yml
.config/dotnet-tools.json
.editorconfig
.gitignore
.dockerignore
.env.example
global.json
NuGet.Config
Directory.Build.props
Directory.Packages.props
OrderFlow.slnx
compose.yaml
src/
  OrderFlow.Api/                 # Composition, health, error handling, Dockerfile
  OrderFlow.Modules.Catalog/     # Products, endpoints, DbContext, migrations
tests/
  OrderFlow.Catalog.UnitTests/
  OrderFlow.Api.IntegrationTests/
apps/web/                       # React, HTTP boundary, tests, lockfile, Dockerfile/proxy
scripts/                        # Readable local verification / DB lifecycle commands
docs/
  architecture.md
  requirements.md
  adr/0001-modular-monolith.md
  adr/0002-postgresql-test-isolation.md
  foundation-preflight.md
  superpowers/plans/2026-12-02-foundation.md
README.md
```

Each .NET project with package references gets `packages.lock.json`. Toolchain archives and caches belong to ignored `.tools/`; reports to ignored `artifacts/`. Do not handwrite lockfiles or fake restore output. A local Git repository can be initialized on approval; no commit is required for review or verification.

## Review focus

1. Two simultaneous creates using equivalent SKUs: exactly one row; one 201 and one 409.
2. Missing/null inputs and boundary decimal values: deterministic rejection without silent rounding or persistence.
3. Database unavailable or migrations absent: readiness fails honestly; no false green or secret leakage.
4. Frontend receives network errors, invalid JSON or an unexpected success shape: safe visible error and recoverable form state.
5. A failing test or skipped/cancelled dependency job: nonzero local exit and a final CI check that cannot incorrectly pass.

## Task 1 — approved toolchain and reproducible project skeleton

Files: root solution/configuration, `.config/dotnet-tools.json`, project files under `src/`, `tests/`, `apps/web/`, root ignore files, `docs/dependencies.md` and developer verification scripts.

- [ ] Obtain approval for the plan and external material in the preflight. Check free storage and local port availability without dumping process environments or credentials.
- [ ] Download/verify/extract official .NET and Node archives into `.tools`; keep settings process/project-scoped. Recheck Docker availability; report any concrete host action needed.
- [ ] Resolve exact stable package versions, peer constraints, license notices, lifecycle scripts, official image digests and action SHAs. Record evidence. Do not force incompatible npm peers or suppress package conflicts.
- [ ] Create the host, module, unit/integration projects and frontend manually or with built-in .NET templates using `--no-restore`. Add no unused sample endpoints or dependencies.
- [ ] Set nullable reference types, analyzers and warnings-as-errors, EditorConfig, strict TypeScript, ESLint and Prettier. Use local `dotnet-ef` tool manifest. Select VSTest consistently with `xunit.v3`, compatible adapter/test SDK and Coverlet; do not mix MTP command flags with VSTest.
- [ ] Resolve dependency graphs once; generate real lockfiles; repeat `dotnet restore --locked-mode` and `npm ci --ignore-scripts --no-audit --no-fund` against them. Review required native package behavior before any script exception.

Deliverable: restore and Release build of the skeleton using the documented toolchain; no claimed domain behavior yet.

## Task 2 — product domain, PostgreSQL and API

Files: Catalog `Products/Product.cs`, `Products/ProductEndpoints.cs`, `Products/ProductContracts.cs`, `Persistence/CatalogDbContext.cs`, configuration/migrations; API composition, health and exception handling; unit/integration fixtures and test cases.

Produces: `AddCatalog(IServiceCollection, string connectionString)` and `MapCatalogEndpoints(IEndpointRouteBuilder)` composition methods, the HTTP contracts above and an explicit Catalog DbContext migration command.

- [ ] Write unit cases first: valid product; SKU normalization; SKU null/blank/overlength/invalid character; name null/blank/overlength; price omitted, zero, negative, extra decimals, maximum and overflow. Assert accepted normalized values and explicit validation errors.
- [ ] Run new tests and confirm failure attributable to missing/incorrect behavior before implementing the product rules.
- [ ] Implement rules and rerun unit tests; add EF unique SKU index and not-null/check/precision constraints mirroring domain requirements.
- [ ] Write HTTP integration cases for create/get/list/pagination, empty database, malformed/null/missing requests, duplicate normalized SKU and two concurrent equal-SKU creates. Assert response bodies/statuses and persisted row counts using real PostgreSQL.
- [ ] Confirm failures, then implement the smallest endpoints and database exception mapping required. Only map the specific SKU unique constraint to 409; unrelated database failures must not become duplicate errors.
- [ ] Run migrations against the dedicated test database; verify persistence across independent HTTP requests. Include an empty-database migration test, live/ready success, DB-unavailable readiness and sanitized API 503, and OpenAPI contracts. No skip fallback if PostgreSQL is unavailable.

Deliverable: tested PostgreSQL-backed API with a real business rule and observable failure behavior.

## Task 3 — frontend consuming the API

Files: `apps/web/src/features/products/` form/list/API boundary and colocated tests, application entry/style, Vite proxy and test configuration.

- [ ] Write Vitest/Testing Library tests for initial loading, empty list, product rendering, successful create/reload and field/409 feedback. Mock only HTTP at the frontend boundary.
- [ ] Add tests for network rejection, malformed JSON, unexpected response shape, repeated submission while pending and recovery after an error. Confirm the behavior tests fail before implementation.
- [ ] Implement the form/list using browser fetch, accessible labels and status messages. Keep currency display and the API numeric contract consistent; do not add a state-management framework or generic API library.
- [ ] Run format/lint/typecheck, production build and Vitest with JUnit plus coverage outputs. Verify the real frontend/API flow locally later in Task 4; unit mocks do not count as end-to-end evidence.

Deliverable: small UI for the actual product contract, including meaningful error handling.

## Task 4 — isolated runtime and developer commands

Files: `compose.yaml`, API/web Dockerfiles, frontend reverse-proxy configuration, safe configuration examples, migration and verification scripts, README execution/debugging instructions.

- [ ] Define `db-dev` with its own persistent volume and generated ignored local credentials; bind host database access only to `127.0.0.1:5432`.
- [ ] Define opt-in `db-test` with a different service, network boundary, database/user, `127.0.0.1:5433` binding and ephemeral storage. Test fixtures reset only owned test data. Validate the explicitly supplied test target; reject the development endpoint/database and fail if isolation cannot be proven. Never drop arbitrary databases.
- [ ] Pin base images by digest and version comment; use multi-stage Release builds and a non-root API/web runtime. Web serves production assets and proxies `/api` on its private Compose network. Bind API/web ports to loopback.
- [ ] Add database healthchecks and explicit development/test migration commands. No runtime production auto-migration or fake password committed in config. Document process-scoped local environment setup without printing secret values.
- [ ] Provide scripts that call the same verification commands as CI and propagate native exit codes on PowerShell and Linux. Describe debugger attachment / `dotnet watch`, Vite hot reload and VS Code usage without installing extensions.
- [ ] Validate Compose config without interpolating/printing real credentials; build/start the stack and check liveness, readiness, OpenAPI, create/list and persistence. Stop the owned test services without removing the development volume. Record unavailable steps as blocked, never passed.

Deliverable: working native debug loop and container smoke evidence with genuinely separate databases.

## Task 5 — first CI with stable required check

File: `.github/workflows/ci.yml`; reuse local verification scripts where practical.

| Job | Contract |
| --- | --- |
| `backend` | Independent job, `ubuntu-24.04`, 15-minute timeout; install exact SDK from `global.json`; locked restore, format/analyzers, Release build, unit and PostgreSQL integration tests, TRX + Cobertura. A job-owned PostgreSQL service with the same pinned version/digest is empty on every run. |
| `frontend` | Independent job, `ubuntu-24.04`, 10-minute timeout; exact Node/npm; locked `npm ci` with script policy, Prettier check, ESLint with zero warnings, `tsc --noEmit`, production build and Vitest run with JUnit + coverage. |
| `ci` | Stable display name `CI / Required`; depends on both jobs, `if: always()`, 2-minute timeout. Exit successfully only when both `needs` results equal `success`; skipped, failed and cancelled are failures for the gate. |

- [ ] Trigger on `pull_request` targeting `main` and `push` to `main`; avoid path filters that could leave a required check absent. Do not use `pull_request_target`.
- [ ] Set `permissions: contents: read` and `persist-credentials: false` for checkout. Use only the four official action families from the preflight, pinned to verified 40-character SHAs with exact version comments.
- [ ] Group concurrency by workflow plus PR number or branch; cancel obsolete PR runs, while preserving main push execution. Set the required timeouts.
- [ ] Run unit and integration test steps with `if: ${{ !cancelled() }}` where needed so one test failure does not hide other test evidence. Do not execute tests against failed/unavailable prerequisites as though successful.
- [ ] Upload distinct backend/frontend test and coverage artifacts under `if: always()` with 7-day retention. Missing reports generate an explicit warning; they do not replace the failed test status. Never upload `.env`, tool caches or configuration containing local credentials.
- [ ] Keep native test exit codes; do not use `continue-on-error`, `|| true`, exit-code-losing pipes, or an always-green aggregation job. Reports are diagnostics; required results govern the gate.
- [ ] Document exact command payloads, expected report paths and the runner boundary: an Ubuntu label is stable, but the hosted OS image receives updates and is not bit-for-bit immutable.

Expected payloads, finalized after runner compatibility is verified:

```text
dotnet restore OrderFlow.slnx --locked-mode --configfile NuGet.Config
dotnet format OrderFlow.slnx --verify-no-changes --no-restore
dotnet build OrderFlow.slnx --configuration Release --no-restore
dotnet test tests/OrderFlow.Catalog.UnitTests --configuration Release --no-build --logger trx --collect:"XPlat Code Coverage"
dotnet test tests/OrderFlow.Api.IntegrationTests --configuration Release --no-build --logger trx --collect:"XPlat Code Coverage"

# apps/web
npm ci --ignore-scripts --no-audit --no-fund
npm run format:check
npm run lint
npm run typecheck
npm run build
npm run test:ci
```

Give each backend test project its own results directory. Commit all configuration needed for the exact test adapter/collector and frontend JUnit/Cobertura or LCOV coverage outputs. Lockfile generation is a one-time authoring operation, never a CI repair step.

Deliverable: locally reproduced job commands and reviewable CI configuration. Hosted scheduling, remote artifact behavior and branch protection remain unvalidated until later publication authorization.

## Task 6 — evidence, failure probe and documentation

- [ ] Record test names/counts, tool versions, command exit codes, report paths and Docker smoke results in `docs/foundation-verification.md`. Run no artificial tests merely to validate prose/config edits.
- [ ] Prove the real verification wrapper returns nonzero for an intentionally failing backend test and for a failing frontend test. Use isolated temporary copies or a narrowly scoped temporary test with a guaranteed cleanup step. Confirm the failure is a test assertion, restore/remove the probe, then rerun the clean checks. Leave no broken test, disabled gate or probe toggle.
- [ ] Self-review the final diff against this plan and the user's brief; explicitly state that the review was by the author unless an independent review is separately requested.
- [ ] Synchronize English README, architecture, ADRs, requirements and acceptance matrix. Include runnable examples, process-scoped configuration, migration commands, debugging, DB separation, failure handling, CI job behavior, licenses and evidence limits.
- [ ] Re-run affected checks after fixes. Produce the user's ten-part delivery report, separating executed evidence, limitations and next-phase recommendations. No commit/push/deploy or remote workflow execution.

## Acceptance matrix

| Requirement | Evidence required |
| --- | --- |
| Compiles | Clean locked restore and .NET Release / frontend production builds return zero. |
| Rule is real and tested | Product boundary/normalization tests plus database-enforced SKU uniqueness and concurrent HTTP integration test pass. |
| Local API and frontend | Actual create/list flow, health and OpenAPI checked against running processes/containers. |
| Isolated PostgreSQL | Separate development/test endpoints, identities and storage; integration tests refuse development target. |
| Reproducible CI commands | Exact documented tool versions and lockfiles; local executions and report artifacts. |
| Failure propagation | Intentional failed tests return nonzero through the actual wrappers; clean rerun succeeds after cleanup. |
| Coherent documentation | Self-review compares README/ADRs/requirements to actual files and executed commands. |
| Remote enforcement | Explicitly deferred: GitHub execution, artifact uploads and required-check branch protection. |

## Approval request

Approve this Foundation scope and the preflight dependency families (including necessary transitive dependencies), project-local verified toolchain downloads, package restores, package-backed builds/tests, official image pulls and execution of project-owned local containers. Starting the already-installed Docker Desktop is included only if explicitly approved. No global installation/configuration change, WSL repair, new paid service, external publication or arbitrary dependency lifecycle script is included.

Current status: plan written and self-reviewed for scope, edge cases, test isolation, dependency boundaries, failure propagation and acceptance coverage. Implementation has not started.
