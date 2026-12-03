# OrderFlow Foundation — preflight

Date: 2026-12-02 (America/Sao_Paulo). Scope: environment inspection, official documentation research and planning only. Implementation and external downloads/execution await the user's approval.

Historical record: the user subsequently approved Foundation execution with additional requirements. Final selected versions and execution evidence are maintained in [dependencies](dependencies.md), [the execution ledger](foundation-progress.md) and [verification](foundation-verification.md); the observations below describe the initial preflight.

## Workspace check

- Current directory: the OrderFlow repository root. The absolute workstation path is omitted from this public record.
- `Get-ChildItem -Force` found zero entries before these planning documents were written.
- `.git` was absent. There is no existing checkout or source code to preserve or review.
- No Git initialization, scaffolding, package restore, installation, image pull, container startup, commit, push or deployment was performed.
- Only the supplied attachment, applicable skill instructions and workspace inventory were read locally. Credential files and secret stores were not inspected.

## Toolchain check

| Tool | Observed result | Implication |
| --- | --- | --- |
| Git | `2.48.1.windows.1` | Available; no need to install Git for this task. |
| .NET SDK | `6.0.428`, `8.0.418`, `9.0.315` | SDK 10 is missing. The existing SDKs cannot build the proposed `net10.0` solution. |
| .NET runtime | `Microsoft.NETCore.App 10.0.10` present | A runtime is not an SDK. ASP.NET Core runtime 10 was not listed. |
| Node.js | `v22.14.0` | Meets the documented Vite/Vitest version floor, but is an old patch. Recommend a project-local, current Node 24 LTS toolchain. |
| npm | `10.9.2` | Available; proposed local Node distribution supplies its own npm. |
| Docker CLI | `29.6.1`, build `8900f1d` | Client installed; does not prove container execution works. |
| Docker Compose | `v5.3.0` | Compose command available; configuration and execution remain untested. |
| Docker engine | Linux engine pipe not found | Cannot run PostgreSQL or Docker acceptance checks yet. Engine may be stopped or inaccessible; root cause is not established. |
| WSL | `Wsl/E_ACCESSDENIED` | Status could not be inspected from this session. Do not infer that WSL is absent or broken. |
| Supporting tools | `rg`, `pwsh`, VS Code command available | No editor extension or additional skill needs installing for Foundation. |

`dotnet --info` partially printed SDK information, then reported `Cannot open Service Control Manager` / access denied while inspecting workloads. Subsequent `dotnet --list-sdks` and `dotnet --list-runtimes` returned the inventory above. This is an inspection limitation, not evidence of a failed application build.

## Commands actually executed

These commands inspected installed tools; they did not restore dependencies or run application code:

```powershell
Get-Location
Get-ChildItem -Force
rg --files -g AGENTS.md -g global.json -g package.json -g '*.sln' -g '*.slnx' -g '*lock*' -g '!*node_modules*' -g '!.git'
Get-Command git,dotnet,node,npm,docker,docker-compose,code,pwsh,rg
git --version
dotnet --info
dotnet --list-sdks
dotnet --list-runtimes
node --version
npm --version
docker --version
docker compose version
Test-Path -LiteralPath '.git'
docker version --format 'Client={{.Client.Version}} Server={{if .Server}}{{.Server.Version}}{{else}}unavailable{{end}}'
docker info --format 'OSType={{.OSType}} Architecture={{.Architecture}}'
wsl --status
```

The file search returned exit 1 because the directory was empty. Docker daemon queries failed with a missing named pipe. WSL denied access. The initial inventory used a loop around `Get-Command`; the consolidated spelling above documents the same tool names. Local file reads retrieved the user attachment and the using-superpowers, brainstorming, writing-plans, verification-before-completion skills and Codex tool adaptation reference.

## Official documentation and version candidates

These are researched candidates, not installed or compatibility-tested dependencies. Exact remaining package patches, transitive graph, image digests and action SHAs must be resolved and recorded before the corresponding material is executed.

| Component | Proposed baseline | Official source |
| --- | --- | --- |
| .NET SDK | `10.0.404`; target `net10.0`; runtime line `10.0.15` | [.NET 10 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), [support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) |
| Node / npm | `24.23.0` / bundled `11.21.3`, project-local ZIP | [Version archive](https://nodejs.org/en/download/archive/v24.23.0), [release policy](https://nodejs.org/en/about/previous-releases) |
| React / React DOM | `19.3.0` | [React versions](https://react.dev/versions) |
| Vite | `8.4.1` | [Official release](https://github.com/vitejs/vite/releases/tag/v8.4.1), [requirements](https://vite.dev/guide/) |
| Vitest / V8 coverage provider | `5.1.2`, matching versions | [Official releases](https://github.com/vitest-dev/vitest/releases), [requirements](https://vitest.dev/guide/) |
| TypeScript | `7.0.2` candidate; confirm ESLint plugin compatibility before selection | [Publisher registry metadata](https://registry.npmjs.org/typescript/latest) |
| EF Core / Npgsql provider | Stable compatible `10.x` packages; exact patch to resolve | [Provider release notes](https://www.npgsql.org/efcore/release-notes/10.0.html) |
| PostgreSQL | `18.7`, same image digest in development and tests | [Version policy](https://www.postgresql.org/support/versioning/) |
| xUnit.net | v3 framework, current package candidate `4.0.3`; use a single compatible VSTest configuration | [Release](https://github.com/xunit/xunit/releases/tag/v3-4.0.3), [runner documentation](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform) |

Node 26 is also LTS; Node 24 is proposed for a mature supported toolchain. PostgreSQL 19 is available; 18 is proposed because it remains supported and aligns with the provider's documented PostgreSQL 18 functionality. Neither choice assumes that the newest major is necessary.

Vite documents Node `20.19+` / `22.12+`; Vitest documents Node `>=22.12.0` and Vite `>=6.4.0`. These floors fit the proposed versions, but do not establish that the entire dependency graph works. Installed .NET 8/9 are past their current support window; they will not be used or removed.

Additional consulted sources:

- [ASP.NET Core OpenAPI](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/overview?view=aspnetcore-10.0): first-party document generation; a separate interactive Swagger UI is not required.
- [ASP.NET Core integration tests](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0): `WebApplicationFactory` for HTTP integration tests.
- [NuGet locking](https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files#locking-dependencies): committed package locks and locked restores.
- [npm ci](https://docs.npmjs.com/cli/commands/npm-ci/): lockfile installation and lifecycle-script controls. Use only options supported by the selected npm version.
- [GitHub Actions security](https://docs.github.com/en/actions/reference/security/secure-use): minimum token permissions and full commit SHA pinning.
- [Docker Desktop for Windows](https://docs.docker.com/desktop/setup/install/windows-install/): engine prerequisites and subscription terms.

Some direct metadata URLs were unavailable through the research tool, including the .NET release JSON and selected npm package metadata. The official .NET download page was available. Versions of ESLint, typescript-eslint, Prettier, React test helpers and remaining NuGet packages are deliberately not claimed as verified.

## External material, licenses and execution boundary

The requested approval covers the following dependency families and their necessary transitive dependencies, subject to verification of package identity, compatible stable versions and license metadata. A new direct dependency or an unexpected install script requires a new decision before execution.

| Material | Purpose | Declared / expected license to record from the selected artifact |
| --- | --- | --- |
| .NET SDK, ASP.NET Core, EF Core, `Microsoft.AspNetCore.OpenApi`, `Microsoft.AspNetCore.Mvc.Testing`, EF Design / `dotnet-ef` | Build, API, persistence, migration and integration harness | MIT components plus distribution third-party notices |
| `Npgsql.EntityFrameworkCore.PostgreSQL`, Npgsql | PostgreSQL access | PostgreSQL license; [provider license](https://raw.githubusercontent.com/npgsql/efcore.pg/main/LICENSE) checked |
| `xunit.v3`, compatible Visual Studio adapter and Microsoft.NET.Test.Sdk, `coverlet.collector` | Tests, TRX and Cobertura | xUnit Apache-2.0 with notices ([source](https://raw.githubusercontent.com/xunit/xunit/main/LICENSE)); other exact artifacts to verify |
| Node.js and bundled npm | Frontend runtime and package manager | MIT / Artistic-2.0 components plus third-party notices |
| `react`, `react-dom`, `vite`, `@vitejs/plugin-react` | UI and build | MIT expected; verify exact package manifests |
| `typescript`, `@types/node`, `@types/react`, `@types/react-dom` | Compiler and types | TypeScript Apache-2.0 ([source](https://raw.githubusercontent.com/microsoft/TypeScript/main/LICENSE.txt)); type package notices to verify |
| `eslint`, `@eslint/js`, `typescript-eslint`, React Hooks / React Refresh ESLint plugins, `globals`, `prettier` | Local lint and formatting | MIT expected; verify exact package manifests |
| `vitest`, `@vitest/coverage-v8`, `jsdom`, `@testing-library/react`, `@testing-library/jest-dom`, `@testing-library/user-event` | UI tests, DOM simulation and coverage | MIT expected; verify exact package manifests |
| Microsoft .NET SDK / ASP.NET runtime images, Docker Official Node and PostgreSQL images | Local builds and isolated databases | Component-specific licenses and image notices; images do not have one blanket MIT license |
| `actions/checkout`, `actions/setup-dotnet`, `actions/setup-node`, `actions/upload-artifact` | Future GitHub CI only | Verify license and full SHA against each official repository before writing workflow references |

This is not a completed transitive license audit. Record exact resolved versions, provenance, integrity and license notices after approval, before executable validation. No license for OrderFlow itself is selected by this plan.

Proposed network sources: Microsoft official download endpoints / MCR, nodejs.org, registry.npmjs.org, api.nuget.org and their official delivery endpoints, Docker Hub official image delivery, and the official GitHub action repositories. No application data or workspace uploads are needed for local preparation. Package registries receive dependency requests. CI artifact uploads will occur only on a later authorized remote run.

## Proposed installation and execution commands — not run

Prefer official ZIP archives over MSI, Winget, global npm tools or downloaded bootstrap scripts. Resolve the SDK archive URL and published hash from the official release before downloading. Verify the .NET SHA-512 and Node signed SHA-256 checksums before extraction/execution. A hash mismatch stops execution.

```powershell
# After approval; variables come from verified official release metadata.
Invoke-WebRequest -Uri $verifiedSdkArchiveUri -OutFile .tools/downloads/dotnet-sdk-10.0.404-win-x64.zip
Get-FileHash .tools/downloads/dotnet-sdk-10.0.404-win-x64.zip -Algorithm SHA512
Expand-Archive .tools/downloads/dotnet-sdk-10.0.404-win-x64.zip .tools/dotnet

Invoke-WebRequest -Uri 'https://nodejs.org/dist/v24.23.0/node-v24.23.0-win-x64.zip' -OutFile .tools/downloads/node-v24.23.0-win-x64.zip
Get-FileHash .tools/downloads/node-v24.23.0-win-x64.zip -Algorithm SHA256
Expand-Archive .tools/downloads/node-v24.23.0-win-x64.zip .tools/node

# Use explicit local executables or a process-scoped PATH, never a profile edit.
# Initial graph resolution only; inspect resulting package identities and scripts.
npm install --package-lock-only --ignore-scripts --no-audit --no-fund
npm ci --ignore-scripts --no-audit --no-fund
dotnet restore OrderFlow.slnx --configfile NuGet.Config --packages .tools/nuget-packages
dotnet tool restore --configfile NuGet.Config

# Repeated restores use the checked-in locks.
dotnet restore OrderFlow.slnx --locked-mode --configfile NuGet.Config --packages .tools/nuget-packages
docker compose --profile test pull
docker compose up -d --wait db-dev
docker compose --profile test up -d --wait db-test
docker compose up --build -d --wait api web
```

The npm commands target `apps/web`. Prefixes for the extracted executables will be supplied by documented project scripts; the bare names above describe the command payload, not a reliance on the current global tools. Downloads need destination directories created first. Hash calculation alone is not verification: explicitly compare to authenticated published checksums before extraction. Do not use `npm create ...@latest`, unpinned `npx`, `curl | shell`, `dotnet new` with implicit restore, or blanket lifecycle-script execution.

Application build/test commands will execute package code, native build-tool binaries and NuGet MSBuild targets. `--ignore-scripts` only blocks npm lifecycle scripts; it does not make subsequent builds inert. If a necessary native package cannot work with scripts disabled, inspect its exact script and request approval for that named script before running it. Project-authored verification scripts must be readable, scoped and stop on nonzero exit codes.

Local permissions: writes under this project (`.tools`, build output, logs, source and config), process-only environment settings, Docker engine access, project-owned Docker images/networks/volumes and loopback ports. Docker storage lives outside the project in Docker-managed storage. No administrator privilege or global configuration change is proposed. Environment variables must not be dumped in diagnostics. Generated local-only database passwords stay in ignored configuration and are never printed in reports.

## Risks and unresolved checks

1. Docker engine access blocks real PostgreSQL integration tests and container smoke tests. Recheck after starting the installed Desktop; starting it needs authorization. If host services, WSL installation, virtualization changes or elevation are needed, stop and report the concrete action before proceeding.
2. Downloading and executing dependencies is a supply-chain boundary. Use trusted publisher sources, checksums, committed locks, inspected scripts and pinned container digests. Integrity alone does not prove a dependency is benign.
3. Package compatibility, container image tags/digests, action SHAs and transitive licenses remain to be resolved. No invented pin or prerelease is acceptable. Select another supported stable compiler patch if ESLint does not support the proposed TypeScript version.
4. Docker Desktop is already installed. Its terms distinguish personal use from some professional use; this portfolio plan does not include buying a subscription or accepting new terms on the user's behalf.
5. File synchronization and Windows path handling may affect tool caches, file locks and hot reload. Do not relocate the project or change synchronization settings without a request; report a reproduced problem first.
6. Availability of disk space, free loopback ports and Windows/Linux build parity has not yet been established. Check them before tool extraction and service binding.

## Current result

Preflight evidence and a reviewable implementation proposal are available. No application build, unit test, integration test, formatting check, lint, typecheck, container build or remote CI run was performed. Foundation is not implemented or accepted yet.
