# Foundation execution ledger

Plan: `docs/superpowers/plans/2026-12-02-foundation.md`. Approved 2026-12-02 with ten user amendments. No commits or publication authorized.

## Decisions and progress

- Work in the newly initialized local `foundation` branch. No worktree is created: there is no initial commit, existing code or branch to isolate, and commits are explicitly prohibited.
- Use inline execution and retain this ledger; Git-commit-dependent skill helper scripts do not apply to an unborn repository. No external helper script is executed automatically.
- Docker: initial sandbox startup did not expose an engine. Starting the installed Desktop outside the sandbox succeeded; engine `29.6.1`, OS `linux`. No WSL repair or administrative operation.
- Frontend server: Node built-in `node:http`, static serving and same-origin API proxy; no new image/dependency. Review and test HTTP boundary/path handling before shipping.
- Readiness must check migrations and the required schema, beyond database connectivity. PostgreSQL 18 volume mounts at `/var/lib/postgresql`; verify recreation persistence.
- Toolchain: SDK ZIP SHA-512 matches the official release metadata. Node archive SHA-256 matches official HTTPS checksums; detached signature authentication is still pending.
- Node signature subsequently authenticated with the official Node release keyring, fingerprint `5BE8A3F6C8A5C01D106C0AD820B1A390B168D356`. Trust is from the official keyring source, not a local personal web of trust.
- Compatibility: TypeScript 7 conflicts with typescript-eslint's `<6.1.0` peer range; selected stable TypeScript 6.0.3 and Node 24 type declarations. npm lifecycle scripts remain disabled (the lock only marks macOS fsevents as requiring an install hook).
- .NET runner: xunit.v3 4 defaults its application flag to MTP. Explicitly set `IsTestingPlatformApplication=false` in VSTest projects to keep the approved adapter and Coverlet workflow; a runner-configuration failure is not counted as a red domain test.
- Ports: another local service listens on 5432. It was not modified. Native listener checks confirmed 55432/55433 available; use those for development/test, retaining CI's job-owned 5432 test service. Workstation process identifiers are omitted from this public record.
- Shared interfaces: API module composition methods feed the host; HTTP contracts feed the UI and integration tests; all verification scripts feed both local execution and CI. No incompatible interface found at plan review.

## Status

1. Toolchain and skeleton: complete; verified distributions, generated locks, registry metadata, blocked npm hooks and 88 NuGet archive signatures.
2. Product/API and persistence: complete; 23 unit and 32 real PostgreSQL HTTP cases passed after review fixes. Schema validation, exact JSON price conversion and sanitization covered.
3. Frontend: complete; full locked installation, format/lint/types/production build, 12 mocked-HTTP UI cases and 6 actual loopback HTTP server cases passed. No E2E claim.
4. Containers and isolation: complete; API/web Linux build/start healthy; real HTTP proxy create/get/409 and fixed-input 400 passed; development product survived actual PostgreSQL recreation with `/var/lib/postgresql` mount. Build-context and runtime filesystem/config/history checks found no generated credentials or application .env/source.
5. CI: definition complete; full official SHAs reviewed; 16 local gate combinations passed. The identical backend script also passed in Linux with a passwordless ephemeral database: 23 unit + 32 integration, exit 0. Remote scheduling/artifact upload/branch protection explicitly unvalidated.
6. Final verification/documentation: complete; intentional failing backend/frontend assertions produced exit 1 despite subsequent green groups; restored files then passed clean checks. Development connection refusal observed before schema initialization. English README/ADRs/requirements/dependencies and actual test/coverage report written; final documentation/source review by author.

Final additional evidence: native Windows API + real PostgreSQL readiness/list, Vite HTML/TSX transformation and Vite API proxy passed; temporary processes stopped. Workflow/Compose YAML parsed, all ten Markdown documents' local links/fences checked, current backend/config/script inputs match Linux-verified copies byte-for-byte. Git has no stage entries, commits or remotes. Generated credential comparison rerun after final diagnostics. Browser visual QA remains the explicitly recorded runtime limitation.

## Independent review

- Read-only reviewer found the passwordless CI test defect and pre-validation decimal rounding. Exact-stack HTTP probes reproduced excessive precision as 201 and NUL name as 503.
- Regression execution: four HTTP failures (including no-password sanitizer and two rounded numeric tokens), plus one unit failure for NUL name. Existing cases remained green.
- Fixes: inspect the original JSON numeric scale, including exponents/trailing zeros, before decimal conversion; reject NUL names in the domain; test outage behavior both with a synthetic password sentinel and without a password. No new package, image or global setting.
- Readiness, race protection, test ownership, HTTP server containment, report allowlists and gate behavior had no further actionable review finding.
- Real browser visual QA is blocked by both available UI runtimes failing to initialize with `failed to write kernel assets`; HTTP smoke and component tests remain separate evidence.
