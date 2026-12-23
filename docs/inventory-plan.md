# Inventory implementation plan

Goal: complete local Inventory implementation under [the specification](inventory-design.md), using the approved .NET/PostgreSQL/React tools and existing pipeline.

Global constraints: local-only branch; no commits/publication/new installations; preserve main rules and PR #1; no new dependency identities; no sensitive logs or build contexts; original 73 tests remain with only justified fixture changes.

1. Confirm/synchronize green main and create `codex/inventory-stock-reservation`. Record a local ledger. **Done**: baseline `0edef5349004e63e362ebdff3fb5c69e5309de71`, observed required check success.
2. Add API-first failing Inventory acceptance tests. Introduce Catalog's existence contract, Inventory project/domain and separate migrations. Prove missing behavior before implementation; then add atomic store, idempotency, endpoints, readiness and migration orchestration. Extend original test fixture to migrate both modules; retain its assertions.
3. Add deterministic PostgreSQL concurrency/rollback/migration tests, unit rules/state tests and failure boundaries. Run targeted red/green cycles and persist sanitized evidence. Reuse existing unit/integration projects and verification scripts so CI runs the same tests.
4. Add Inventory UI and HTTP-simulated tests before behavior. Preserve existing catalog rendering/tests and native-server tests. Validate malformed responses, network uncertainty/key reuse, paging and stale loads.
5. Run full local shared verifiers, real test PostgreSQL, container build/migration/HTTP tests on an isolated test-backed stack. No development migration without authorization. Update OpenAPI, requirements/ADRs/docs and report actual coverage/results. Request independent read-only review of the complete uncommitted target, correct important findings with regressions, finish with a clean verified local change ready for publication approval.

Review focus: multi-row rollback including idempotency receipt; duplicate/reordered terminal operations; lock order and independent concurrent sessions; numeric boundaries and invalid JSON; uncertain HTTP outcomes and UI key retention; module migration isolation and Foundation upgrade; errors/readiness without sensitive data. Each is covered by unit, real database or interface cases at its owning boundary.
