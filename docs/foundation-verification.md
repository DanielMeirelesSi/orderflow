# Foundation delivery and verification report

Date: 2026-12-02, America/Sao_Paulo. Scope: local Foundation implementation. No remote GitHub workflow, branch-protection change, commit, push, repository creation or deployment was performed.

This is the historical local-delivery snapshot. Publication, actual GitHub Actions runs and main protection were subsequently verified on 2026-12-03; see [Remote CI Validation](remote-ci-verification.md) for the current remote evidence. The local results below are not presented as new remote executions.

## 1. Implemented behavior

- Monorepo with an ASP.NET Core host, Catalog module, React/TypeScript interface and separate unit/HTTP integration/interface test projects.
- Product create/get/paged-list endpoints with generated UUIDs, SKU trim/uppercase/unique constraint, required trimmed name, NUL rejection and bounded decimal BRL prices.
- Original JSON numeric-scale validation before decimal conversion, including exponent notation and insignificant trailing zeros. Values that would silently round are rejected.
- First-party OpenAPI, independent liveness and schema-aware PostgreSQL readiness; sanitized 400/409/503/500 behavior.
- UI loading/empty/list/create/error/retry states and overlap protection; native Node static/proxy server with fixed upstream, path containment and browser headers.
- Explicit EF migration, development/test Compose services, multi-stage non-root API/web images and reproducible quality scripts.
- GitHub Actions definition with independent backend/frontend jobs, explicit reports and a strict stable final check.

## 2. Architectural decisions

Use a modular monolith with one implemented Catalog module. EF Core directly serves that module; no generic repository, mediator, CQRS, event sourcing, microservices or future empty modules were added. A database unique constraint resolves concurrent equivalent SKUs; a pre-check query would not be sufficient.

The HTTP numeric converter validates the unconverted token because the default decimal parser can round a 29-plus-digit fraction before domain validation. This decision follows a reproduced regression, not a speculative abstraction. Readiness compares migration history and queries the required product columns because mere database connectivity can report a false success.

The web image uses the existing Node runtime's `node:http`, avoiding a new image/server dependency. PostgreSQL 18 development data mounts at `/var/lib/postgresql`; tests use separate tmpfs storage and per-test schemas. Local ports 55432/55433 avoid an existing unrelated process on 5432. No host service or global setting was changed.

See [architecture](architecture.md) and [ADRs](adr/0001-modular-monolith.md).

## 3. Structure

```text
src/OrderFlow.Api/                    host, health, errors, configuration, Dockerfile
src/OrderFlow.Modules.Catalog/        product rules, contracts, endpoints, EF migrations
tests/OrderFlow.Catalog.UnitTests/    domain behavior
tests/OrderFlow.Api.IntegrationTests/ real PostgreSQL + HTTP boundary
apps/web/                            React, Vite, UI tests, native HTTP server/tests
scripts/                             shared local/CI verification and local configuration
.github/workflows/ci.yml             CI jobs and stable final gate
docs/adr/                            architectural decisions
docs/evidence/                       sanitized machine-readable execution summaries
artifacts/                           ignored raw local reports and logs
.tools/                              ignored local tools, caches and verification scratch
```

Root solution, central versions, EditorConfig, NuGet source policy, .NET tool manifest, package locks, Git/Docker ignore rules and configuration examples are included. Git was initialized on `foundation`; no files were staged and no commit exists.

## 4. Tools and dependencies

SDK 10.0.404, Node 24.23.0/npm 11.21.3, EF Core 10.0.15, Npgsql provider 10.0.4, PostgreSQL 18.7, React 19.3.1, TypeScript 6.0.3, Vite 8.4.1, Vitest 5.1.2, xunit.v3 4.0.3, VSTest adapter 4.0.1, Microsoft.NET.Test.Sdk 18.12.0 and Coverlet 10.1.1.

Exact remaining packages are recorded in their generated locks; the chosen Actions and official image digests are recorded under `docs/evidence/`. SDK/Node archives matched official checksums; Node's detached checksum signature passed against the official keyring. NuGet archive signature verification returned exit 0. npm install hooks remained blocked. No new skill, scanner, global tool or server dependency was installed.

See [dependency review](dependencies.md) and [verification metadata](evidence/dependency-verification.json). The NuGet signature count describes verified archives; the package inventory describes resolved package identities, which are distinct scopes.

## 5. Commands executed

The initial environment inspection is recorded in [preflight](foundation-preflight.md). Principal implementation/verification commands were:

```powershell
git init -b foundation
# Official metadata/downloads, Get-FileHash, isolated Expand-Archive and Node GPG verification.
dotnet restore OrderFlow.slnx --configfile NuGet.Config
dotnet tool restore --configfile NuGet.Config
dotnet ef migrations add InitialCatalog --project src/OrderFlow.Modules.Catalog --startup-project src/OrderFlow.Api --output-dir Persistence/Migrations
dotnet format OrderFlow.slnx --no-restore
npm --prefix apps/web install --package-lock-only --ignore-scripts --no-audit --no-fund
npm --prefix apps/web ci --ignore-scripts --no-audit --no-fund
npm --prefix apps/web run format
docker compose --profile test config --quiet
docker compose --profile test up -d --wait db-dev db-test
docker compose build api web
docker compose run --rm --no-deps api --migrate
docker compose up -d --wait api web
docker compose up -d --force-recreate --wait db-dev
./scripts/Verify-Backend.ps1
./scripts/Verify-Frontend.ps1
./scripts/Verify-Frontend.ps1 -SkipInstall
```

Commands ran with the project-local toolchain and scoped environment configuration. The final backend pass performed locked restore, verify-only formatting, Release build and both suites, exit **0**. The full frontend pass performed locked install, formatting/lint/types/production build and both test groups, exit **0**. After restoring the intentional frontend failure, a clean `-SkipInstall` pass also returned **0**; dependency manifests/lock/installed graph were unchanged, so the earlier successful installation evidence is reused only for that installation step.

The SDK's already-bundled PowerShell also ran **the same `scripts/Verify-Backend.ps1` in Linux**, against a project-owned PostgreSQL container with no password and no published host port. It completed locked restore, formatting, Release build and all 55 backend tests with exit **0**. Its clean source input excluded `.env`, secrets, outputs and caches; NuGet cache reuse did not replace locked restore. That temporary database, check container and private network were removed afterward. This is local Linux CI-parity evidence, not GitHub execution.

Additional local checks executed the real gate for all 16 success/failure/cancelled/skipped pairs; deliberate assertion-failure probes through the actual verification scripts; a negative development-connection guard probe; HTTP smoke calls; runtime image filesystem/config/history scans; and a build-context exclusion probe. Machine-readable results are linked below.

## 6. Actual tests and coverage

Final clean results, with **zero failures and zero skipped tests**:

| Test group | Passed | Scope |
| --- | ---: | --- |
| Product unit tests | 23 | Real domain normalization, null/empty/length/NUL and decimal boundaries. |
| PostgreSQL HTTP integration | 32 | Real schema migrations, persistence, pagination, strict/lossless JSON input, duplicate races, health/OpenAPI, outage/sanitization with and without passwords. |
| React interface tests | 12 | Real components; HTTP simulated at `fetch`. **Not E2E.** |
| Node HTTP server tests | 6 | Actual loopback requests, controlled upstream, static/proxy/error/containment contracts. |

There are **73 distinct passing cases**. Repeating the 55 backend cases on Windows and Linux is not counted as 110 distinct tests.

Raw measured coverage from the final Windows collection:

| Measurement | Lines | Branches | Interpretation |
| --- | ---: | ---: | --- |
| Product class under domain tests | 100% | See raw report | The business rule is exercised directly. |
| Whole Catalog assembly under unit tests | 10.34% (21/203) | 60.46% | This instrumented denominator also contains endpoints, EF and converters, which pure unit tests intentionally do not execute. |
| Catalog assembly under HTTP integration | 96.05% | 89.53% | Provider-backed module behavior. |
| API assembly under HTTP integration | 46.66% | 36.25% | Includes generated OpenAPI code and CLI migration/probe paths; container smoke is not collected by Coverlet. |
| Full instrumented backend under HTTP integration | 67.21% (328/488) | 50.30% | Raw aggregate, not a merged unit/integration metric. |
| React/interface code under Vitest | 95.65% (66/69) | 86.36% | Excludes tests, setup and the trivial browser entrypoint; HTTP server is a separate uninstrumented group. |

No artificial percentage threshold or tests written merely to raise coverage were added. The API's lower aggregate is reported as measured; do not present Product coverage as whole-backend coverage. See [test summary](evidence/test-summary.json). Local TRX/Cobertura files are in `artifacts/backend/`; UI/server JUnit and V8 Cobertura/LCOV are in `artifacts/frontend/`.

### Red/green and failure propagation

- Before implementation, all 22 original domain cases failed with the absent rule; the HTTP suite reported missing endpoints/schema. Twelve UI cases and six server cases failed against their initial placeholders and passed after implementation.
- Independent review identified passwordless-test handling and decimal conversion loss. Exact-stack HTTP probes returned **201** for an excessively precise numeric token and **503** for a NUL name. Regression cases failed before correction and passed afterward; the rebuilt stack now returns **400** for both. [Before](evidence/review-regressions-before.json), [after](evidence/review-regressions-after.json).
- The backend verifier returned **1** for one intentionally wrong SKU assertion even though the subsequent **32 integration cases passed**. The frontend verifier returned **1** for one intentionally wrong rendered-text assertion even though the subsequent **six server cases passed**. Both files were restored in `finally`, followed by clean green passes. [Failure probe results](evidence/failure-probes.json).
- The real integration harness was pointed at the development connection as a negative check and returned **1** with its explicit refusal before schema initialization. [Isolation refusal](evidence/test-isolation-refusal.json).

### Container and sensitive-data evidence

- API/web Linux images built successfully, ran as `app`/`node` and became healthy. Real loopback liveness/readiness/OpenAPI/static-page/proxy create/get/409 checks passed. [HTTP smoke](evidence/container-smoke.json).
- Native Windows API startup on temporary loopback 5081, its real PostgreSQL readiness/listing, Vite startup on 5173, HTML/TSX module transformation and Vite's configured proxy to the running API on 5080 also passed. The temporary native processes were stopped afterward. This checks the development runtime without claiming JavaScript execution in a browser. [Native runtime](evidence/native-runtime.json).
- The development database container was actually recreated; its ID changed and a previously inserted synthetic product remained retrievable. Mount was `/var/lib/postgresql`. [Persistence](evidence/postgresql-persistence.json).
- The build-context probe confirmed absence of `.env`, `.git`, `.tools`, artifacts, node_modules and .NET bin/obj. Generated credential comparisons found no match in versionable source, local reports/logs, image configuration or history. Runtime filesystem exports scanned 3,986 API and 5,711 web files; generated credentials, application `.env` and application source were absent. Exports and temporary audit containers were removed. [Sensitive data check](evidence/sensitive-data-check.json), [runtime image audit](evidence/runtime-image-audit.json).
- These checks establish the observed local inputs/outputs, not a general security certification or a vulnerability scan. Runtime Compose/container configuration necessarily contains the generated local database connection; it is not dumped, uploaded or included in image builds.

## 7. Pipeline behavior

The workflow is `.github/workflows/ci.yml`:

| Job | Behavior |
| --- | --- |
| Backend | Independent Ubuntu 24.04 job, 15-minute timeout, exact SDK, job-owned PostgreSQL 18.7 service, the shared backend script: locked restore → verify formatting/analyzers → Release build → unit and PostgreSQL integration tests with TRX/Cobertura. |
| Frontend | Independent Ubuntu 24.04 job, 10-minute timeout, exact Node/bundled npm, the shared frontend script: `npm ci` with scripts disabled → formatting → ESLint with zero warnings → TypeScript → production build → Vitest/JUnit/coverage → native HTTP tests/JUnit. |
| CI / Required | Two-minute final job under `if: always()`, depending on both mandatory jobs. The shared gate returns success only if both results are exactly `success`; failure, cancellation, skip and unknown values fail. |

Triggers are PRs targeting `main` and pushes on `main`. No path filter can omit a required check. `contents: read` is the default token permission and checkout does not persist credentials. Four official Action families are pinned to verified full 40-character commits with release comments. Concurrency cancels obsolete PR runs; it does not cancel a main run already in progress.

The verification wrappers retain an earlier test failure while still running the next test group. There is no `continue-on-error` or failure-swallowing pipe. Artifacts use `if: always()`, explicit test/coverage paths and seven-day retention. Missing reports warn but do not turn a failed job into success. Package caches, source, `.env` and general logs are not artifact upload targets.

The final gate's 16 local combinations all produced the expected exit code. [Gate evidence](evidence/quality-gate.json). Hosted runner images still receive OS updates; pinning an Ubuntu label is not bit-for-bit OS reproducibility.

At this local-delivery snapshot, remote workflow execution, artifact uploads, required-check selection and merge blocking had not been validated. Those checks were subsequently completed in [Remote CI Validation](remote-ci-verification.md).

## 8. Risks, limits and corrected intermediate failures

- No real browser visual QA ran: both available browser/native UI runtimes failed initialization with `failed to write kernel assets`. Static assets, React behavior and real HTTP proxy flow were verified separately. No Playwright dependency or E2E claim was added.
- Foundation is local-only and unauthenticated. Production auth/TLS, least-privilege database roles, secrets management, threat scanning and deployment design remain future work.
- The stock PostgreSQL bootstrap user owns its isolated instance. Local Docker credentials live only in ignored `.env`/runtime configuration. Do not publish expanded Compose, runtime inspect output or raw environment variables.
- Readiness detects required migrations/columns, not every possible manual index/constraint drift. Catalog count and rows are separate reads and can reflect concurrent insertion at slightly different instants.
- API CLI paths and some generated/error branches are not fully covered by the test collector. Their actual container smoke is separate evidence, not added to the percentage.
- Disk availability was monitored; duplicate verified download ZIPs and audit exports were removed. Tool caches and Docker build storage consume several GB. No global Docker prune or unrelated-resource cleanup was performed.
- Early restricted VSTest execution could not connect to testhost; authorized execution outside that sandbox passed. A separate MTP/VSTest default mismatch was fixed with an explicit VSTest project flag. Neither infrastructure failure was counted as a red domain test.
- The generated EF migration initially triggered the namespace style analyzer; generated migration paths were marked as generated. A frontend formatting attempt overlapped package installation and could not find Prettier; sequential installation/format/check passed afterward. A later package.json style failure was corrected before the clean full pass. Those failures remain in ignored local logs, rather than being claimed as successful runs.
- The first Docker database startup hit the unrelated host listener on 5432. Ports were changed instead of touching that service. A missing optional GSS library warning was eliminated by explicit local `GSS Encryption Mode=Disable`; no OS package was installed.
- An independent read-only review covered source/config/test boundaries and found the defects described above; fixes were verified by regression tests and the full suites. The final evidence/documentation review was by the implementer. No additional actionable code finding was left unresolved.

## 9. Run and debug

The [README](../README.md) contains the complete fresh-start, native-debug, migration, container and verification commands. The running container endpoints are:

- UI: `http://localhost:8080`
- API: `http://127.0.0.1:5080/api/products`
- Liveness/readiness: `http://127.0.0.1:5080/health/live` and `/health/ready`
- OpenAPI: `http://127.0.0.1:5080/openapi/v1.json`

Development PostgreSQL is loopback 55432; test PostgreSQL is 55433. The API/web development containers remain running for inspection. Stop them with the scoped Compose commands in the README; preserve the development volume.

## 10. Recommended next step

The originally recommended remote validation was subsequently authorized and completed; see [the remote report](remote-ci-verification.md). Next, define stock ownership/reservation with real concurrent transaction tests. Introduce messaging only when that workflow gives it a concrete purpose.
