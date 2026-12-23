# Inventory & Stock Reservation — local delivery

Date: 2026-12-03, America/Sao_Paulo. Branch: `codex/inventory-stock-reservation`. Baseline: `0edef5349004e63e362ebdff3fb5c69e5309de71`.

Status: **local delivery verified and ready for review**. All 149 cases passed after the final OpenAPI correction; final container HTTP/schema checks passed and both EF models match their migration snapshots. No Inventory commit, push, PR, merge or remote workflow was performed. Existing main protection and experimental PR #1 were not changed. The published main badge is historical Foundation evidence, not validation of this uncommitted branch.

## Strategy and ownership

The [specification](inventory-design.md) compares conditional atomic updates, pessimistic row locks and optimistic EF/Npgsql version tokens using official documentation. Conditional updates with affected-row checks under **Read Committed** were selected: all operations concern one product, PostgreSQL rechecks predicates after contending writers, and no application conflict/retry loop is needed. Explicit SELECT locks add read/lock steps; optimistic tokens add whole-operation retry policy. Both can work, but are unnecessary here. [Transaction ADR](adr/0003-inventory-atomic-transactions.md).

Catalog still owns products. Inventory owns balances, reservations, movements, idempotency receipts, context and migration history. Dependency direction is Inventory → Catalog through a public lookup contract. Catalog executes its own parameterized identity lookup using Inventory's caller-owned connection/transaction. This preserves ownership and avoids holding a connection while checking out another from the same pool. The database FK references the existing product identity; Inventory does not map or copy Catalog's entity. One shared PostgreSQL database is an explicit architectural constraint.

## Implemented model and invariants

| Table | Responsibility |
| --- | --- |
| `inventory_stock` | Product identity, physical and reserved int32 balances. Available is derived. CHECK: `0 <= reserved <= physical`. Product FK restricts deletion. |
| `inventory_reservations` | UUID, product, positive quantity, active/confirmed/cancelled status and creation time. |
| `inventory_movements` | Receipt/reserved/confirmed/cancelled history, quantity, reservation reference and physical/reserved deltas. CHECKs enforce kind/delta consistency. |
| `inventory_operations` | Global key, canonical semantic fingerprint, original HTTP status/body/Location. Response text is retained exactly. |

Quantities are positive 32-bit JSON integers; null, missing, fractional, string and overflowing values are rejected. Physical additions above int32 capacity conflict. Existing products have implicit zero stock until the first successful mutation; their data is preserved. No operation can create stock for an unknown product.

Each mutation is one transaction: unique key claim → conditional balance/reservation changes → movement → original response receipt → commit. Any exception rolls everything back, including the claim. Errors do not consume a key. A later retry can succeed after replenishment or a transient failure.

The mandatory `Idempotency-Key` is 1–128 ASCII letters/digits/`.`/`_`/`:`/`-`, globally scoped to Inventory writes. Equal key plus action/target/quantity replays the original response; changed semantic content returns 409, including another action or product. Equivalent JSON formatting is irrelevant. Successful keys are retained indefinitely in this scope. A replay is a historical response: the UI refreshes current stock/history separately.

## Reservation states

```text
active ──confirm──> confirmed   physical -= quantity; reserved -= quantity
active ──cancel───> cancelled   physical unchanged; reserved -= quantity
```

Repeating a terminal action with another key returns the same terminal reservation without a new movement. Reusing the original key replays its original response. The opposite terminal action conflicts. Concurrent confirm/cancel has one transition winner and one 409. Lock order is claim, existing reservation if applicable, then balance; creation inserts a new reservation rather than locking an existing one in reverse order.

## API and interface

| Route | Success | Failure contracts |
| --- | --- | --- |
| GET `/api/inventory/products/{productId}` | 200 physical/reserved/available | 404, 503 |
| POST `/api/inventory/products/{productId}/receipts` | 200 stock snapshot; `{quantity}` + key | 400, 404, 409, 503 |
| POST `/api/inventory/reservations` | 201 reservation + Location; `{productId,quantity}` + key | 400, 404, 409, 503 |
| GET `/api/inventory/reservations/{id}` | 200 reservation | 404, 503 |
| POST `/api/inventory/reservations/{id}/confirm` | 200 reservation; key, no body | 400, 404, 409, 503 |
| POST `/api/inventory/reservations/{id}/cancel` | 200 reservation; key, no body | 400, 404, 409, 503 |
| GET `/api/inventory/products/{id}/reservations` | Reservation page | 400, 404, 503 |
| GET `/api/inventory/products/{id}/movements` | Movement page | 400, 404, 503 |

History defaults to page 1/20, maximum 100, rejects offset overflow and uses deterministic descending timestamp/ID ordering. Each count/page pair shares a Repeatable Read snapshot. Later pages and separate stock/history requests can observe newer transactions; the entire screen is not a frozen database export.

The React panel preserves catalog behavior and adds receive/reserve/confirm/cancel, balances, independent paged histories, refresh and error/loading states. It saves an unresolved command/key in session storage **before** sending it. Unknown network/server/response outcomes retain that command across panel remount. Late responses clear only their own matching key. A definitive 400/404/409 permits a new command; malformed successful responses remain uncertain. Inputs and duplicate submissions are blocked during unresolved work. The user sees the pending operation details. Storage failures recover without silently losing a retry key.

The approved native Node HTTP server remains in use. Its allowlist now forwards `Idempotency-Key`; unrelated authorization/cookie headers remain filtered. No server framework, frontend routing package or other dependency was added.

## Actual checks and coverage

The final complete checks passed **149 cases**, without failures/skips. The generated schema now requires a non-null positive int32 quantity, the identity fields and the idempotency header. Both EF contexts reported no pending model changes. [Model consistency](evidence/inventory/model-consistency.json). [Sanitized test/case/coverage evidence](evidence/inventory/verification.json).

| Suite | Passing cases | Nature |
| --- | ---: | --- |
| Domain unit | 44 | Original 23 product cases plus 21 Inventory rules/key/state cases; existing unit project reused. |
| PostgreSQL HTTP integration | 71 | Original 32 Catalog cases plus 39 Inventory cases, real independent database sessions/transactions. |
| Interface | 27 | Original 12 plus 15 Inventory cases, HTTP simulated at fetch. Not E2E. |
| Native HTTP/proxy | 7 | Original 6 plus required-header/filtering regression, real loopback HTTP and controlled upstream. |

Commands: `./scripts/Verify-Backend.ps1` (locked restore, format/analyzers, Release build, both suites/coverage) and `./scripts/Verify-Frontend.ps1 -SkipInstall` (format, lint, types, production build, interface coverage and native HTTP). Both exited zero. Backend build had zero warnings/errors. The original 73 cases remain; Catalog fixture changes only add both module migrations, use non-pooled per-schema connections and CASCADE for deliberate destructive table tests. Their assertions were retained.

CI scripts and workflow were not weakened. CI still runs both shared scripts without skip flags. The local frontend uses already installed, unchanged dependencies: automatic approval rejected a new host `npm ci`, and `-SkipInstall` completed the remaining checks. Approved container builds performed their normal isolated locked restoration. No new host tool or package identity was introduced. Comparison found the same 83 unique NuGet identities/content hashes and unchanged npm lock.

| Measured scope | Lines | Branches |
| --- | ---: | ---: |
| Product domain class, unit | 100% | 100% |
| InventoryRules class, unit | 100% | 100% |
| Raw unit instrumentation across module assemblies | 3.57% (32/896) | 49.47% |
| Catalog assembly, integration | 96.26% | 89.53% |
| Inventory assembly, integration | 98.53% | 79.80% |
| API assembly, integration | 50% | 38.52% |
| Whole instrumented backend, integration | 85.83% (1030/1200) | 58.52% |
| Frontend application | 89.91% (205/228) | 82.67% |

Assemblies include EF/generated migrations and infrastructure; the low raw unit aggregate reflects deliberate separation from database/HTTP integration. Inventory's integration percentage is not domain-only coverage. No arbitrary threshold or coverage-only tests were added. Unit/integration percentages are not merged, duplicate Cobertura copies are not summed, and native HTTP has no separate percentage. These figures come from the final backend reports; frontend evidence is reused from the unchanged final frontend sources.

## Concurrency and failure evidence

Each concurrency test holds a real row lock in a separate PostgreSQL connection. Requests start with their own connections/transactions; the blocker releases only after `pg_stat_activity` reports the expected number of distinct lock-waiting sessions. Assertions then inspect persisted balances, active-reservation sums and movement deltas before the test schema is removed. These are real database outcomes, not simulated scheduling.

| Scenario | Asserted persisted result |
| --- | --- |
| Two reservations of 4 competing for 5 | One 201, one 409; physical 5/reserved 4. |
| 16 contenders for one unit | One 201, fifteen 409; physical 1/reserved 1. |
| Four reservations of 3 against 12 | Four 201; physical 12/reserved 12. |
| 12 identical simultaneous keys | Same 201 body/Location and one reservation effect; replay remains original after confirmation. |
| Eight duplicate receipts | One receipt effect and equal responses. |
| Same key, different quantity/target/action | One owner; incompatible content returns 409. |
| Confirm versus cancel | One 200, one 409; exactly one terminal stock change and movement. |
| Repeated terminal operations, same/new keys | Same-action 200 without extra movement; opposite action 409. |
| Trigger fails movement insert mid-transaction | No partial stock/reservation/movement/claim; same key succeeds after removing test trigger. |
| Pool capacity one | Receipt, reservation and historical replay succeed without another checkout. |
| Count/query interleaving with writer | Count and rows remain one snapshot; next request sees the committed row. |

Upgrade testing constructs a schema equivalent to Foundation, preserves an existing product byte-for-byte through Inventory migration and enables Inventory writes afterward. Separate history/required-column deletion checks fail readiness while liveness remains 200. Database constraints independently reject invalid balances and orphan product identity. Cached responses/key conflicts are resolved before Catalog lookup, even during a partial Catalog failure.

## Independent review and corrections

One fresh independent reviewer inspected the entire uncommitted change. Initial findings were **one P1 and three P2**, plus smaller contract/recovery issues. They were not dismissed because earlier tests passed:

- P1 proxy key stripping: reproduced by native HTTP regression and actual container browser receipt returning 400; fixed allowlist, retained filtering of other sensitive headers.
- P2 nested pool checkout: real `MaxPoolSize=1` receipt returned 503; Catalog now uses the caller-owned connection/transaction. Receipt/reservation/replay regression passes.
- P2 late response erasing another command: deferred-response/remount test reproduced lost key; matching-key cleanup preserves the newer command.
- P2 history snapshots: deterministic writer between COUNT/SELECT produced count 0 with one item; a Repeatable Read page fixes both histories.
- Storage error state, non-string reservation status and missing product identity were reproduced/corrected. OpenAPI required/range metadata and a non-nullable int32 DTO now agree with runtime rejection of null. The strengthened schema assertion first failed (array type permitting null), then passed in the final full suite.

Observed red phase: four backend review regressions failed, four of fifteen Inventory UI cases failed, and the new proxy case failed. Targeted corrected runs passed 5 backend, 27 interface and 7 native HTTP cases; the full 149 run followed. The final OpenAPI regression also failed before its DTO correction and passed afterward. The implementer verified corrections with regressions/full suites; no second independent review is claimed. The original reviewer report and raw logs remain private/ignored, with a sanitized summary here.

## Containers and browser

The isolated `orderflow-inventory` preview builds the same approved Microsoft/Node base images, runs non-root/read-only with dropped capabilities, and connects only to the existing test database/network and its `inventory_preview` schema. Web/API bind loopback 8081/5081. Development data/containers were not migrated or replaced.

Direct BuildKit reads of cloud/reparse source files failed. The preview helper now copies only git-visible allowlisted build inputs to a unique OS-temporary context, excluding environments, dependencies, output and tools, then builds and verifies the bounded cleanup target before removing it. A real staged build passed and the preview containers became healthy. No filesystem-provider, WSL, Docker-global or administrative repair was performed. [Final runtime safety](evidence/inventory/runtime-safety.json) confirms healthy non-root/read-only containers, loopback bindings, zero generated-credential matches in image configuration/history, no environment files under /app, no Inventory tables in development and no remaining temporary build context. This is a scoped check, not an exhaustive vulnerability scan.

[Actual web/container/browser evidence](evidence/inventory/container-browser.json): 15 web-origin HTTP checks validated required header transport, body/Location replay, compatible repeats, conflicts, five persisted movements and final stock **1/0/1** for a synthetic product. A separate real browser flow received 5, reserved/cancelled 2, reserved/confirmed 3 and visibly ended **2/0/2**, with both terminal states/history displayed. It ran after the proxy/concurrency fixes; the subsequent DTO-schema-only adjustment was revalidated by final web-origin HTTP and OpenAPI checks, with unchanged frontend/operation behavior. The real UI and HTTP flows use PostgreSQL through the built containers; these are additional smoke evidence, not mocked interface tests or a newly installed E2E framework. Initial 400 and corrected success were both observed.

## Try it manually

```powershell
./scripts/Start-InventoryPreview.ps1
# Open http://localhost:8081
```

Add a product → Manage stock → receive 5 → reserve 2 → cancel → reserve 3 → confirm. Expected final physical 2, reserved 0, available 2. Refresh shows persisted states and five movements. Try reserving more than 2 to see conflict feedback. Existing preview samples are disposable test data.

API example through the real web proxy, without credentials:

```powershell
$root = 'http://localhost:8081/api'
$productJson = @{ sku = 'INV-' + [Guid]::NewGuid().ToString('N').Substring(0,8); name = 'Inventory demo'; price = 10 } | ConvertTo-Json
$product = Invoke-RestMethod "$root/products" -Method Post -ContentType 'application/json' -Body $productJson
$key = [Guid]::NewGuid().ToString('N')
$body = @{ quantity = 5 } | ConvertTo-Json
Invoke-RestMethod "$root/inventory/products/$($product.id)/receipts" -Method Post -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = $key } -Body $body
# Same body/key replays, without another receipt. A changed quantity with this key returns 409.
$reservationBody = @{ productId = $product.id; quantity = 2 } | ConvertTo-Json
$reservation = Invoke-RestMethod "$root/inventory/reservations" -Method Post -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = [Guid]::NewGuid().ToString('N') } -Body $reservationBody
Invoke-RestMethod "$root/inventory/reservations/$($reservation.id)/cancel" -Method Post -Headers @{ 'Idempotency-Key' = [Guid]::NewGuid().ToString('N') }
Invoke-RestMethod "$root/inventory/products/$($product.id)"
```

[OpenAPI](http://localhost:5081/openapi/v1.json), [readiness](http://localhost:5081/health/ready), [liveness](http://localhost:5081/health/live). Stop only the preview with `./scripts/Start-InventoryPreview.ps1 -Stop`; use `-SkipBuild` to restart unchanged images.

## Limits and next steps

- Test preview data lives in tmpfs and is disposable. Development migration requires separate authorization.
- No auth, order, payment, expiration, broker, deployment or paid service was introduced. Do not expose these unauthenticated local endpoints publicly.
- One shared PostgreSQL database, single-product operations, bounded int32 stock and indefinite idempotency/history retention are explicit limits. Future archival, multi-product workflows or database separation require a new decision.
- Session recovery belongs to the current browser tab. Losing its storage loses client retry information; this is not a cross-device guarantee.
- Readiness checks histories/columns, not every manual constraint/index drift. Coverage does not establish correctness by itself.
- Inventory has not run remote CI. Main's earlier remote validation and protection remain separate, unchanged evidence.
- Remaining step after verified local closure: user review and explicit authorization for commits, push and a new Inventory PR. Merge requires a separate authorized action through existing protection; PR #1 remains untouched.

## Final scope and source review

Changed/new candidate text was scanned for generated credentials, structured tokens, private keys, workstation paths and machine identifiers, with zero matches. JSON/XML and relative Markdown links were checked. Eight generated/lock/evidence files received UTF-8 LF-only normalization after executable checks; semantics were unchanged and formatting was rechecked. Raw TRX/JUnit/coverage and logs remain ignored; only selected sanitized metadata/cases are candidates for later publication. [Scope/privacy review](evidence/inventory/local-scope-review.json), [change inventory](evidence/inventory/change-inventory.json).

Read-only GitHub queries confirmed main at the approved baseline, active strict protection without bypass and experimental PR #1 open at its unchanged head. [Remote preservation](evidence/inventory/remote-preservation.json). No Inventory commit or staged file was created. This local delivery is ready for the owner's review; commits, push, a new PR and any later merge require explicit authorization.
