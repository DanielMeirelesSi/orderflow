# Dependency provenance and execution review

Review date: 2026-12-02. The user approved the preflight dependency families, necessary transitives, official images and isolated toolchain execution. No new direct package, server image, security scanner or skill was added outside those families.

## Toolchain

| Input | Selected version | Verification |
| --- | --- | --- |
| .NET SDK | 10.0.404 | Official Microsoft release metadata; archive SHA-512 matched before extraction. |
| Node | 24.23.0 | Official nodejs.org archive; SHA-256 matched its checksum file; detached checksum signature authenticated with the official release keyring. Signing fingerprint `5BE8A3F6C8A5C01D106C0AD820B1A390B168D356`. |
| npm | 11.21.3 | Bundled with that Node distribution; no global update. |
| TypeScript | 6.0.3 | Selected after metadata showed typescript-eslint 8.74.0 requires TypeScript `>=4.8.4 <6.1.0`. The initial 7.0.2 candidate was not installed. |

SDK/Node archives were downloaded into `.tools/`, verified, extracted locally, then the redundant ZIPs removed to recover disk space. Installed distributions, official metadata and the checksum/signature files remain local. GPG used a project-local copy of the official Node keyring; the cryptographic signature passed, while GPG correctly reported no personal web-of-trust certification. The trust source here is the official publisher keyring, not a pre-existing user trust configuration.

The supplied tooling does not modify global PATH or profiles. Scripts select the project-local tools and project-local package caches with process-scoped variables. Telemetry opt-out variables are set for .NET/testing tools. No downloaded bootstrap shell/PowerShell installer was executed.

## Application and test packages

NuGet direct versions are recorded centrally in `Directory.Packages.props`; every project has a generated `packages.lock.json`. Direct packages are EF Core/EF Design/OpenAPI/MVC Testing 10.0.15, Npgsql EF provider 10.0.4, xunit.v3 4.0.3, xUnit VSTest adapter 4.0.1, Microsoft.NET.Test.Sdk 18.12.0 and Coverlet collector 10.1.1. The local `dotnet-ef` tool is pinned to 10.0.15.

The direct npm graph in `apps/web/package.json` includes React/React DOM 19.3.1, Vite 8.4.1, plugin-react 6.3.1, Vitest and coverage-v8 5.1.2, TypeScript 6.0.3, ESLint/typescript-eslint, Prettier, React/Node type declarations, jsdom and the approved Testing Library helpers. Exact versions and the complete transitive graph are recorded in the generated npm lockfile.

The initial registry review checked package identity, repository metadata, license, engines, peer ranges, tarball origin, integrity and lifecycle declarations. All npm tarballs resolve to the npm registry with lockfile integrity values. npm installation uses `--ignore-scripts --no-audit --no-fund`; `.npmrc` reinforces script blocking and exact versions. No npm install lifecycle hook was executed. The lock marks the macOS-only `fsevents` install hook; it is not installed on this Windows/Linux target. Build/test commands do execute the reviewed package modules and prebuilt native tooling.

NuGet packages resolve only from the explicit nuget.org source. Package manifests/build files were inspected: expected EF/OpenAPI/test manifest generation, xUnit entrypoint generation, VSTest and coverage hooks; no unexpected shell execution hook was identified. `dotnet nuget verify --all` passed for the restored package archives. Exact identity/license/signature counts are in [dependency verification](evidence/dependency-verification.json); package inventories are [NuGet](evidence/nuget-packages.json) and [npm](evidence/npm-packages.json). Package integrity and signatures establish artifact provenance; they are not a claim that a vulnerability scanner ran.

## Licenses and notices

- Microsoft .NET/EF/test components, React/Vite/Vitest/Testing Library and most frontend tools declare MIT; xUnit and TypeScript declare Apache-2.0; Npgsql declares the PostgreSQL license.
- Resolved npm metadata also includes ISC, BSD-2-Clause, BSD-3-Clause, BlueOak-1.0.0, CC-BY-4.0 and MPL-2.0. The MPL packages are Lightning CSS and its platform binaries. Preserve their file-level license/source notices; these dependencies were not modified.
- Keep upstream LICENSE/NOTICE files when redistributing package sources or tooling. Container operating systems and bundled runtimes include their own component notices; an image is not covered by one blanket MIT license.
- The owner explicitly approved MIT for OrderFlow before publication; the root `LICENSE` attributes copyright 2026 DanielMeirelesSi. Upstream components retain their own licenses and notices.

## Containers and frontend server

Only the approved official image families are used: PostgreSQL 18.7-bookworm, Node 24.23.0-bookworm-slim, Microsoft .NET SDK 10.0.404 and ASP.NET runtime 10.0.15. Exact resolved digests are recorded in [container images](evidence/container-images.json) and Dockerfile/Compose references.

The frontend server is the Node **built-in `node:http` implementation**, under the Node distribution's license/notices. `apps/web/server.mjs` is project code; it adds no runtime npm dependency. Its permissions are reading `/app/dist`, binding unprivileged 8080 and contacting the fixed private API origin. It has no reason to access databases, credentials, Docker sockets or host paths. The final image contains only the official Node runtime, generated static assets and that server; its runtime user is `node`. API runs as `app` in the official ASP.NET runtime image.

The reviewed server configuration restricts static paths, blocks dotfiles/source/traversal, checks real paths, uses browser security headers and a fixed-origin proxy with sanitized errors. Loopback HTTP server tests cover those behaviors. Compose uses loopback host bindings, read-only API/web filesystems, dropped capabilities and no-new-privileges. PostgreSQL uses the official entrypoint and its own managed volume/tmpfs; no host system directories are mounted.

## GitHub Actions

Only `actions/checkout`, `actions/setup-dotnet`, `actions/setup-node` and `actions/upload-artifact` are used. Each selected official release tag was resolved through the official repository API to its full commit, and its `action.yml` and MIT license were read. Version/SHA records are in [the action inventory](evidence/github-actions.json). The selected actions use the Node 24 action runtime. They have not been executed remotely in this mission.

The workflow does not receive production credentials or write repository contents. Reports are uploaded only by explicit allowlisted extensions/paths, with seven-day retention. A future GitHub run will contact GitHub artifact storage; no artifact was uploaded during local execution.

## Scope of this review

This is a package/provenance/execution and license-metadata review, not a full legal audit, exhaustive line-by-line review of every upstream dependency, SBOM certification or vulnerability scan. Future Semgrep/Gitleaks/Trivy work was deliberately not installed early. New direct dependencies, images or required install hooks must be reviewed before execution under the user's approval boundary.
