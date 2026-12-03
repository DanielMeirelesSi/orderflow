# Remote CI Validation

Status: **experiment A passed remotely; protected PR experiments in progress**. Date: 2026-12-03. Local Foundation validation is complete. Remote runs and branch-enforcement outcomes are recorded only after they actually occur.

## Repository and authorization

Repository: [DanielMeirelesSi/orderflow](https://github.com/DanielMeirelesSi/orderflow), public, default branch `main`. The owner explicitly authorized MIT attribution `DanielMeirelesSi`, portable GitHub CLI 2.106.0, secure official authentication, this repository's commits/pushes, Actions, protection rules and controlled regression/correction PR experiments. No deployment, spending, global configuration change, unrelated repository change or bypass is authorized.

The empty repository was created and its identity, public visibility and default branch were verified through GitHub's API. The README badge points to that actual repository and `ci.yml`; it does not assert a fabricated passing status.

## Pre-publication review

The approved review covered every non-ignored candidate: source, tests, migrations, scripts, configuration, manifests/locks, docs and sanitized evidence. A workstation absolute path and unnecessary local process identifier were removed. Actual private/generated paths remain ignored: `.env`, `.tools`, caches, installed dependencies, bin/obj/dist and raw reports in `artifacts`. `.env.example` contains placeholders.

Independent static review found no actionable P1/P2 publication blocker. The four official Action version/SHA pairs were revalidated upstream. All 261 npm lock entries matched their provenance inventory; the four NuGet locks contained 83 unique identities with hashes and matching inventory entries. No application dependency was added. The broader tool/package inventory has a different documented scope.

Existing raw Foundation TRX/JUnit files were inspected: 23 domain, 32 PostgreSQL integration, 12 interface and 6 native HTTP cases passed. These are prior local executions, not new remote runs. Historical one-use image/persistence checks remain identified as prior-session evidence. See [Foundation verification](foundation-verification.md) and [pre-publication review snapshot](evidence/prepublication-review.json).

The [publication inventory](publication-inventory.json) is revalidated before the first commit, including the approved LICENSE, badge, this document and new sanitized metadata. Its own hash is excluded to avoid self-reference. The initial business/test C# sources are separately captured so the controlled regression can be restored exactly.

## Authentication and free resources

The portable CLI archive matched the approved official SHA-256; Authenticode identified GitHub, Inc. with a valid signature. Authentication used GitHub's official browser/device flow. During login, write denial on the project-local config directory prevented plaintext fallback. The CLI then confirmed `tokenSource=keyring`; no token field/value was persisted to config, and only that directory's original permissions were restored. Git credential use will be command-scoped, without changing global Git configuration. No credential is printed or committed.

Free-resource gate passed before any push-triggered CI: the repository is public, standard Ubuntu runners and public-repository rulesets are available on GitHub Free, and the owner-provided Actions UI showed **0 GB storage used / 0.5 GB included** on 2026-12-03. Screenshots and billing/customer identifiers are not published. Remote artifact sizes will be monitored against a conservative 50 MB mission budget inside that allowance; retention is seven days, and no cache, package, deployment or image publication is configured. [Sanitized publication context](evidence/remote-ci/publication-context.json).

## Actual pipeline architecture

| Job | Definition |
| --- | --- |
| Backend | Independent `ubuntu-24.04`; 15-minute timeout; SDK 10.0.404; isolated PostgreSQL 18.7 service. Shared verifier performs locked restore, formatting/analyzers, Release build, unit and real-PostgreSQL HTTP tests; TRX/Cobertura reports. |
| Frontend | Independent `ubuntu-24.04`; 10-minute timeout; Node 24.23.0/npm 11.21.3. Shared verifier performs locked installation with hooks disabled, formatting/lint/types, production build, Vitest/JUnit/coverage and actual loopback HTTP/JUnit server tests. |
| CI / Required | Two-minute timeout, `if: always()`, depends on both jobs; succeeds only when both mandatory job results are exactly `success`. |

Triggers are pushes to `main` and PRs targeting it. Permissions are `contents: read`; checkout credentials are not persisted; four official Actions are pinned to verified full SHAs. Concurrency cancels obsolete PR runs. Report uploads use `if: always()` and explicit TRX/JUnit/Cobertura/LCOV paths, not logs, environments, caches or general directories. No `continue-on-error` masks failure. Interface HTTP mocks are not E2E tests.

## Execution ledger

| Stage | Commit/run/PR evidence | Current result |
| --- | --- | --- |
| Initial main publication / experiment A | Commit `882fd98540d74801a2de963aaf80ae5e26ce232b`; [run 47113055412](https://github.com/DanielMeirelesSi/orderflow/actions/runs/47113055412). | Backend, Frontend and final gate succeeded. |
| Backend, Frontend and final gate | No observed run URLs yet. | No claimed remote result. |
| Job durations and remote tests/coverage | Not observed. | Pending downloaded logs/reports. |
| Artifacts | Not generated remotely. | Names, IDs, sizes, expiry and digests will be recorded. |
| Main protection | [Ruleset 28659240](https://github.com/DanielMeirelesSi/orderflow/rules/28659240), API readback recorded. | Active on main; `CI / Required`, GitHub Actions App 15368; no bypass. |
| Experiment B: regression | [PR #1](https://github.com/DanielMeirelesSi/orderflow/pull/1); [run 47114153207](https://github.com/DanielMeirelesSi/orderflow/actions/runs/47114153207), commit `633ba3e962f13685506627624c32b28b98876026`. | 1 unit + 2 integration failures; Backend/final gate failed; owner-authenticated `BLOCKED`. |
| Experiment C: correction | Approved business source restored byte-for-byte; original assertions unchanged. | Next remote run and merge-state observation pending. |

## Main protection and controlled experiments

After experiment A, activate a repository branch ruleset on exactly `refs/heads/main`: require a PR, zero second-person approvals, the successful observed final check/App, an up-to-date branch, no force pushes/deletion and an empty bypass list. Read back the active applied rules; do not infer enforcement merely from a workflow file. Owner administrative authority will not be used to bypass the policy.

For experiment B, capture main's SHA, create `ci/remote-validation`, remove SKU trimming from the business implementation while retaining the original assertion, and open a PR with a genuine experiment-documentation change. Observe the failed original test, failed Backend/final check, active policy and owner-authenticated `BLOCKED` merge state. Never attempt a potentially successful merge of faulty code.

For C, restore the exact approved business source on the same branch. Keep the meaningful documentation diff so a zero-diff/closed PR cannot be mistaken for merge eligibility. Confirm current-head checks pass, the branch is current and merge state becomes unblocked; compare business/test hashes against baseline. Preserve the experiment history. Main remains healthy and free of artificial business changes; final documentation follows the protected PR process.

## Costs, limitations and next steps

No paid service, larger runner, server, plan upgrade, deployment or spending-limit change is used. The current observed account UI showed zero Actions billable use before execution, and report storage fits the confirmed free allowance. This is not a claim to have queried a post-run invoice: actual runner durations and artifact bytes will be recorded separately. [GitHub billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions).

The remaining work is the real GitHub execution, any demonstrated runner-compatibility correction without weaker checks, active protection and the two controlled PR states. The local browser-automation limitation remains documented in the Foundation report. No new scanner or E2E framework was introduced.
