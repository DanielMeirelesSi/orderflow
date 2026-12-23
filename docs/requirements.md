# OrderFlow requirements and acceptance

## Product contract

| ID | Requirement | Verification |
| --- | --- | --- |
| P1 | Generate UUID identity, normalize SKU by trim/uppercase; allow 1–32 ASCII letters/digits/underscore/hyphen, first character alphanumeric. | Domain tests; persisted HTTP representation. |
| P2 | Trim name; require 1–120 UTF-16 code units. | Missing/blank/length domain cases. |
| P3 | Require a JSON numeric BRL price, `0.01`–`99999999.99`, no more than two meaningful fractional digits. | Domain boundaries and strict/malformed HTTP input. |
| P4 | Persist once for equivalent SKUs under concurrent inserts; return one 201 and one 409. | PostgreSQL concurrent HTTP test and row count. |
| P5 | Return retrievable Location, product lookup/404, stable bounded pagination and empty list. | Real PostgreSQL HTTP integration. |
| P6 | Show loading, empty/product list, create success, duplicate/field/network feedback; preserve failed form and prevent overlapping submission. | React component tests with simulated HTTP. |
| P7 | Fail safely on invalid JSON or unexpected response shape and allow recovery. | HTTP-boundary interface tests. |

## Engineering contract

| ID | Requirement | Evidence |
| --- | --- | --- |
| E1 | Modular monorepo with API, Catalog, React and separated tests. | Source tree and architecture ADR. |
| E2 | Liveness independent of DB; readiness rejects unavailable/absent/stale required schema. | PostgreSQL integration tests plus running-container probes. |
| E3 | First-party OpenAPI describes product success/error responses. | Integration test and actual JSON endpoint. |
| E4 | PostgreSQL development/test identities, endpoints, networks and storage separated; tests refuse development targets. | Test guard, Compose and isolation checks. |
| E5 | PostgreSQL 18 parent mount and persistence through container recreation. | Container smoke/persistence evidence. |
| E6 | Exact supported toolchain and generated NuGet/npm locks; disabled npm install scripts. | Locked restores/ci, dependency metadata/signature records. |
| E7 | Formatting, analyzers/lint, TypeScript, Release/production builds and meaningful tests. | Shared verification scripts and actual outputs. |
| E8 | Preserve native failures; intentional failing tests make actual verification commands fail; clean state restored. | Failure probe record and subsequent green run. |
| E9 | Independent Linux CI jobs, read-only token, SHA-pinned Actions, timeouts, PR concurrency, failure reports/coverage and stable final gate. | Foundation remote runs/protection verified separately; Inventory local checks verified, publication/remote run pending authorization. |
| E10 | Avoid credential exposure in source, diagnostics, reports, contexts and image layers. | Ignore/allowlist rules, sanitized errors, credential comparison scan and image/context checks. |
| E11 | English README, architecture, ADRs, requirements and actual verification record remain consistent. | Final review. |

## Non-goals

Orders, stock reservation, payments, general idempotency, auth, asynchronous processing, brokers, observability backends, security scanner installation, browser E2E framework, production deployment and remote repository creation are outside Foundation.

## Acceptance limits

A passing mocked interface test is not E2E evidence. A successful Linux image build is not a remote GitHub Actions run. A workflow definition is not branch protection. Coverage percentages describe the measured instrumentation scope and are not a guarantee of correctness. The verification report records executed checks, failures corrected and outstanding limitations explicitly.

## Inventory extension — local scope

Foundation non-goals above describe the earlier delivery. Stock/reservations and Inventory-scoped idempotency now belong to this mission; orders, payments, auth, brokers and automatic expiry remain excluded.

| ID | Requirement | Verification |
| --- | --- | --- |
| I1 | Receive positive int32 units for existing products; prevent physical overflow/negative stock. | Unit validation, PostgreSQL HTTP and DB constraints. |
| I2 | Derive available as physical minus reserved; reserved never exceeds physical. | Persisted state/active-reservation sums/movement-delta assertions after real races. |
| I3 | Create reservations atomically under last-unit, insufficient and fitting concurrent demand. | Independent blocked PostgreSQL sessions, then release and verify winners/final state. |
| I4 | Global Inventory key, same content replays original response; different content conflicts. | Simultaneous duplicate writes, target/action/quantity conflicts, exact replay after later state changes. |
| I5 | Active → confirmed/cancelled only; repeated same action has no extra movement. | Unit transition cases; simultaneous confirm/cancel and duplicate terminal operations. |
| I6 | Balance, reservation, movement and operation receipt are atomic. | Trigger-injected intermediate failure, persisted rollback assertions and retry with the same key. |
| I7 | Preserve existing Foundation products during upgrade; both schemas required for readiness. | Migration test, missing column/history checks and independent liveness. |
| I8 | Usable stock/reservation/history interface with safe uncertain-outcome recovery. | React/HTTP-simulated cases, late response/remount regression and real browser/container checks. |
| I9 | Required key survives the real HTTP proxy; unrelated sensitive headers remain filtered. | Native loopback HTTP regression and actual web-origin commands. |
| I10 | Bounded pool support and internally consistent history pages under writes. | Pool size one; deterministic count/query interleaving with independent writers. |
| I11 | No new dependency identities, tools, host installations, commits/publication, global/GitHub-rule changes or PR #1 mutation. | Package identity/hash comparison, local branch/status and final security/scope review. |

Contracts and limits: [specification](inventory-design.md), [architecture decision](adr/0003-inventory-atomic-transactions.md), [real results/manual examples](inventory-verification.md). Foundation remote CI remains verified by its earlier report; this unpublished Inventory branch is not claimed remotely validated.
