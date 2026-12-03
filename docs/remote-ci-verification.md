# Remote CI Validation

Verified on **2026-12-03** against the real public repository [DanielMeirelesSi/orderflow](https://github.com/DanielMeirelesSi/orderflow). The Foundation passed GitHub Actions. An unchanged test suite detected an intentional business regression, the active ruleset blocked the owner's PR, and restoring the exact baseline produced successful checks and a `CLEAN` merge state. No defective revision was merged or submitted to a merge operation.

## Publication and privacy

The owner approved MIT attribution `2026 DanielMeirelesSi`, portable GitHub CLI 2.106.0, secure authentication, repository creation, this mission's commits/pushes, Actions, main protection and controlled experiments. No deployment, spending, global configuration change, unrelated repository change or bypass was performed. No application dependency or feature was added.

Initial commit: [882fd98540d74801a2de963aaf80ae5e26ce232b](https://github.com/DanielMeirelesSi/orderflow/commit/882fd98540d74801a2de963aaf80ae5e26ce232b), 94 reviewed files, approved MIT license and real workflow badge. The [initial publication inventory](publication-inventory.json) is a dated snapshot; later documentation edits do not retain those original hashes. Public text was normalized to UTF-8 LF without changing behavior.

Review covered source, tests, migrations, scripts, configuration, locks, docs and evidence. Workstation paths and unnecessary local identifiers were removed. `.env`, `.tools`, dependencies, caches, bin/obj/dist and raw local reports remain ignored. `.env.example` contains placeholders. New evidence contains public run/check/artifact metadata and sanitized report aggregates; billing screenshots, customer identifiers and credentials are excluded. [Earlier pre-publication snapshot](evidence/prepublication-review.json).

All four official Action release/SHA pairs were revalidated upstream. The 261 npm lock entries matched provenance; four NuGet locks contained 83 unique package identities and reviewed hashes. Broader tool inventories have a different scope. Independent static review found no actionable P1/P2 publication blocker. No new scanner or dependency was installed.

## Pipeline and local equivalence

| Job | Actual verification |
| --- | --- |
| Backend | `ubuntu-24.04`, 15-minute timeout, SDK 10.0.404, PostgreSQL 18.7 service pinned by digest. Shared `Verify-Backend.ps1`: locked restore, formatting/analyzers, Release build, domain unit and real PostgreSQL HTTP integration tests; TRX/Cobertura. |
| Frontend | `ubuntu-24.04`, 10-minute timeout, Node 24.23.0/npm 11.21.3. Shared `Verify-Frontend.ps1`: locked npm installation with hooks disabled, formatting, ESLint, TypeScript, production build, Vitest/JUnit/coverage and native HTTP server/proxy tests. |
| CI / Required | Two-minute timeout, `if: always()`, depends on both jobs. Shared `Check-QualityGate.ps1` succeeds only when both job results equal `success`. |

Local verification and CI use the same scripts. CI uses neither `-SkipRestore` nor `-SkipInstall`. Triggers cover PRs to main and main pushes, without path filters. Permissions are `contents: read`; checkout credential persistence is disabled; official Actions use full verified SHA pins. Obsolete PR runs are cancelled. No `continue-on-error` masks failures. Both verifiers preserve an earlier test failure while executing the next test group; B demonstrates this remotely.

The PostgreSQL service uses ephemeral runner-local trust authentication, with no reusable database password, separately from development data. No image is published or deployed. The frontend server remains the approved Node built-in `node:http`, without another server package/image.

Artifacts upload with `if: always()`, explicit TRX/JUnit/Cobertura/LCOV paths and seven-day retention. Environments, general logs, caches and `.env` are not upload targets. Domain unit, real PostgreSQL HTTP integration, React with simulated HTTP, and real native-server HTTP suites remain separate. Simulated HTTP tests are not E2E.

## Real runs and tests

Durations are completed job intervals from GitHub's API, not billed minutes. Elapsed time uses creation to final update, including orchestration.

| Experiment | Commit | Run | Backend | Frontend | Required | Elapsed | Result |
| --- | --- | --- | ---: | ---: | ---: | ---: | --- |
| A: main baseline | `882fd98540d74801a2de963aaf80ae5e26ce232b` | [47113055412](https://github.com/DanielMeirelesSi/orderflow/actions/runs/47113055412) | 75 s | 27 s | 9 s | 89 s | All jobs succeeded |
| B: SKU regression | `633ba3e962f13685506627624c32b28b98876026` | [47114153207](https://github.com/DanielMeirelesSi/orderflow/actions/runs/47114153207) | 94 s | 35 s | 8 s | 110 s | Backend/final gate failed; Frontend succeeded |
| C: baseline restored | `37b7fd89060c75505b008ddff8f90c140d9cf878` | [47114660212](https://github.com/DanielMeirelesSi/orderflow/actions/runs/47114660212) | 76 s | 21 s | 19 s | 101 s | All jobs succeeded |

Full job/step timing, check identity, SHA, artifact IDs/digests/sizes/expiry: [A metadata](evidence/remote-ci/initial-main.json), [B metadata](evidence/remote-ci/regression.json), [C metadata](evidence/remote-ci/correction.json). Logs and downloaded reports were inspected locally; raw copies are not committed. Published aggregates come from downloaded Actions artifacts, not the badge.

| Test group | A pass/fail | B pass/fail | C pass/fail |
| --- | ---: | ---: | ---: |
| Domain unit | 23 / 0 | 22 / 1 | 23 / 0 |
| Real PostgreSQL HTTP integration | 32 / 0 | 30 / 2 | 32 / 0 |
| React, HTTP simulated | 12 / 0 | 12 / 0 | 12 / 0 |
| Native HTTP server/proxy | 6 / 0 | 6 / 0 | 6 / 0 |
| Total | **73 / 0** | **70 / 3** | **73 / 0** |

B removed only `Trim()` from SKU normalization. No assertion changed. Failures were `Create_normalizes_sku_and_name_and_generates_identity`, `Create_returns_normalized_persisted_product_and_location`, and `Concurrent_equivalent_skus_create_exactly_one_row`. Both backend suites ran despite the unit failure. [A reports](evidence/remote-ci/initial-main-reports.json), [B reports](evidence/remote-ci/regression-reports.json), [C reports](evidence/remote-ci/correction-reports.json).

## Actual coverage

Successful A/C measurements agree with historical local evidence. Duplicate backend Cobertura copies were deduplicated by SHA-256, not summed.

| Scope | Lines | Branches | Interpretation |
| --- | ---: | ---: | --- |
| Product class, unit | 100% | Underlying report | Critical class, not whole module |
| Full Catalog module, unit | 10.34% (21/203) | 60.46% | Unit suite does not execute persistence/HTTP infrastructure |
| Catalog module, integration | 96.05% | 89.53% | Real PostgreSQL HTTP integration |
| API assembly, integration | 46.66% | 36.25% | Includes CLI/generated/error paths outside the scenarios |
| Whole backend, integration | 67.21% (328/488) | 50.30% | Raw integration aggregate, not merged unit/integration coverage |
| React application | 95.65% (66/69) | 86.36% | HTTP simulated |

Native-server tests produce JUnit without a separate coverage percentage. No arbitrary threshold or coverage-only test was added. Coverage does not establish correctness: B still covered every Product line while violating behavior.

## Active protection and owner enforcement

[Ruleset 28659240](https://github.com/DanielMeirelesSi/orderflow/rules/28659240), `main-protection`, was created after A, then read back using the ruleset and applied-main-rules endpoints.

- Target exactly `refs/heads/main`; enforcement `active`; bypass actors `[]`.
- Pull request required; zero second-person approvals for this individual project.
- Required **`CI / Required`**, integration ID **15368**, slug **`github-actions`**, selected from A's actual check.
- Strict up-to-date requirement; force push and deletion blocked.

[Policy and applied rules](evidence/remote-ci/main-protection.json). All 16 local success/failure/cancelled/skipped input pairs were rechecked: only success/success exits zero. [Local matrix](evidence/remote-ci/gate-local-recheck.json). Remote A/B/C prove success/failure behavior; no remote cancellation/skip experiment is claimed.

The same [experiment PR #1](https://github.com/DanielMeirelesSi/orderflow/pull/1) moved through these owner-authenticated states while main stayed at `882fd98540d74801a2de963aaf80ae5e26ce232b`:

| Observation | Head | Check rollup | Merge state | Policy |
| --- | --- | --- | --- | --- |
| B after failed run | `633ba3e962f13685506627624c32b28b98876026` | `FAILURE` | **`BLOCKED`** / REST `blocked` | Active; no bypass |
| C after successful run | `37b7fd89060c75505b008ddff8f90c140d9cf878` | `SUCCESS` | **`CLEAN`** / REST `clean` | Same active rules |

[Blocked snapshot](evidence/remote-ci/regression-pr-state.json), [unblocked snapshot](evidence/remote-ci/correction-pr-state.json). C was open, non-draft, up to date, with eight meaningful documentation/evidence files changed. It was not an empty or closed PR. `mergeable: MERGEABLE` only means no conflicts and was also true during B; enforcement is established by `mergeStateStatus`, the required check and applied rules. No defective merge mutation was attempted.

C restored all 14 approved C# source/test files byte-for-byte. Comparison of every `src`, `tests`, `apps`, `scripts` and `.github` path against the initial baseline produced no executable diff. [Hashes and scope](evidence/remote-ci/business-baseline.json). The experiment branch/PR history preserve B/C without merging experiment code. Current documentation and evidence use a separate documentation-only PR through the same protection rules.

## Artifacts, free resources and costs

| Run | Backend bytes | Frontend bytes | Total |
| --- | ---: | ---: | ---: |
| A | 31,589 | 3,496 | 35,085 B |
| B | 33,072 | 3,493 | 36,565 B |
| C | 31,473 | 3,490 | 34,963 B |

A/B/C retained **106,613 bytes** (about 104.1 KiB). Each run record includes real artifact IDs, SHA-256 digests, sizes and expiry. Additional documentation-verification runs are linked in the final handoff and GitHub history. Reports expire after seven days; sanitized summaries and workflow/PR history remain.

Before the first push, the owner's Actions UI showed **US$0 billable usage, 0 GB used / 0.5 GB included** on GitHub Free. Standard Ubuntu runners in this public repository are free, and public-repository rulesets are available on Free. Artifact sizes are monitored against a conservative 50 MB mission budget within that allowance. No cache, larger runner, plan upgrade, package/image publication, server or paid resource was enabled. [Context](evidence/remote-ci/publication-context.json), [official Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions), [ruleset availability](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets).

This is not a post-run invoice assertion: billing API access required an additional account scope, which was not requested. Runner intervals and artifact bytes are measured separately; artifact size is not GB-hour billing, and account reporting can lag.

## Authentication, findings and limitations

The approved CLI ZIP matched official SHA-256 `d406f442ca0baa3d3e9c695e9cded1aa48e67dad3294b8947e5ab84f980b4844`; Authenticode was valid for GitHub, Inc. Official browser/device authentication confirmed `tokenSource=keyring`. A temporary write barrier on project-local configuration prevented plaintext fallback; its original permissions were restored. Git credential helpers were command-scoped. No token was printed or committed and global Git settings were not changed.

The first device code expired and was renewed. The billing API lacked the necessary account scope, so the owner supplied Actions UI evidence without expanding scopes or sharing credentials. A private report-aggregation helper needed explicit XML `DocumentElement` handling for the Cobertura doctype; application code, reports and checks were unaffected.

No runner compatibility fix was needed: the approved code passed Linux on its first run. B's intentional behavior change was restored in C. No check, assertion, workflow permission or dependency was weakened.

The earlier [Foundation report](foundation-verification.md) remains dated local evidence. Browser visual QA is still limited by unavailable automation runtimes; interface/HTTP tests are not browser E2E. Production authentication/TLS, database privilege design, deployment and further business modules remain future work. Hosted Ubuntu labels receive updates; package/tool locks do not pin the entire OS image.

Final documentation integration requires a successful current-head check on the protected documentation PR. The run triggered by the commit containing this report cannot be embedded into its own commit without another publication; those subsequent run links are supplied in the handoff and GitHub history. Next product work is stock ownership/reservation with concurrent transaction tests, under separately defined scope.
