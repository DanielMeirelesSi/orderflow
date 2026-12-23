# Inventory & Stock Reservation — local specification

Date: 2026-12-03. Baseline: `0edef5349004e63e362ebdff3fb5c69e5309de71`. Implementation is authorized locally only: no commits, pushes, PR, merge, new installation, paid resource, global change or modification to experimental PR #1.

## Decision and boundaries

| Strategy | Guarantee and trade-off | Decision |
| --- | --- | --- |
| Conditional atomic UPDATE | PostgreSQL rechecks the predicate on the current row after a competing writer commits under Read Committed. Affected-row count decides availability/state. Requires an explicit transaction for ledger and idempotency. | Chosen: smallest fit for single-product operations. |
| Pessimistic SELECT FOR UPDATE | Serializes readers intending to write; correct with short transactions and consistent lock order. More explicit locking/query steps and deadlock-order discipline. | Not needed for this scope; UPDATE already acquires row locks. |
| Optimistic EF concurrency token / Npgsql xmin | Detects stale writes, but requires conflict handling and whole-operation retries under contention. Does not by itself make a multi-row workflow atomic. | Adds retry policy without a current benefit. |

Sources: [PostgreSQL Read Committed](https://www.postgresql.org/docs/18/transaction-iso.html), [row locks](https://www.postgresql.org/docs/18/explicit-locking.html), [EF concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency), [EF ExecuteUpdate](https://learn.microsoft.com/en-us/ef/core/saving/execute-insert-update-delete), [EF transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions), [Npgsql xmin](https://www.npgsql.org/efcore/modeling/concurrency.html), [Npgsql parameters/transactions](https://www.npgsql.org/doc/basic-usage.html).

Catalog remains the sole owner of products. Inventory owns balances, reservations, operation receipts and append-only application movement history. Inventory depends on Catalog's public product-existence contract using the caller-owned open connection/transaction; Catalog has no Inventory dependency. This prevents a nested pool checkout and keeps cached replay/key conflicts ahead of fresh product validation. Inventory has its own DbContext, migrations and `__InventoryMigrationsHistory` in the same database/search path. Database foreign keys reference Catalog's existing product identity without copying its entity/data. The host applies Catalog then Inventory migrations explicitly; startup never migrates. Readiness requires both exact migration histories and all required columns; liveness stays independent.

## Invariants and transaction

`0 <= reserved <= physical <= 2147483647`; available is derived as physical minus reserved. Quantities are positive JSON int32 values; additions exceeding total capacity return 409. CHECK constraints enforce balances, reservation quantity/status and movement deltas. Product identity must exist. Existing products start with an implicit zero balance; their first mutation creates Inventory's balance row transactionally.

Each mutation is one short Read Committed transaction: insert unique idempotency claim → conditional balance/state mutation → movement → stored HTTP response → commit. SQL is parameterized. Claims use INSERT ON CONFLICT DO NOTHING; a concurrent duplicate waits for the first transaction, then reads its committed receipt. No process lock, mock database or optimistic retry is used. Failed transactions roll back the claim and every effect. Errors do not consume a key, allowing retry after replenishment or a transient failure.

Keys are mandatory `Idempotency-Key` headers, 1–128 ASCII letters/digits/`.`/`_`/`:`/`-`, globally unique across Inventory mutation routes. A canonical operation/target/integer fingerprint defines semantic content; equivalent JSON formatting is irrelevant. Same key/content replays the original status/body/Location, even after subsequent state changes. Same key/different semantic content returns 409. Successful receipts are retained indefinitely in this scope. Unknown JSON fields are not part of a command's defined semantic content.

Active reservations can become confirmed (physical and reserved both decrease) or cancelled (reserved decreases). Terminal states never change to the opposite state. Repeating the same terminal action with a new key returns the current terminal reservation without another movement. With the original key it replays the original response. A racing confirm/cancel performs one transition, one movement and one stock change; the loser returns 409. Lock order is idempotency claim, reservation state where applicable, then balance. Creation updates the balance then inserts a new reservation; it never locks an existing reservation, avoiding a reverse lock-order cycle.

## HTTP contract

| Route | Result |
| --- | --- |
| GET /api/inventory/products/{productId} | 200 `{productId,physical,reserved,available}`, or 404 |
| POST /api/inventory/products/{productId}/receipts | `{quantity}` + key; 200 stock snapshot |
| POST /api/inventory/reservations | `{productId,quantity}` + key; 201 reservation + Location |
| GET /api/inventory/reservations/{id} | 200 reservation, or 404 |
| POST /api/inventory/reservations/{id}/confirm | Key, no body; 200 reservation |
| POST /api/inventory/reservations/{id}/cancel | Key, no body; 200 reservation |
| GET /api/inventory/products/{productId}/reservations | Paginated reservation history |
| GET /api/inventory/products/{productId}/movements | Paginated movement history |

Reservation: `{id,productId,quantity,status,createdAt}` with lowercase active/confirmed/cancelled. Movement: `{id,productId,reservationId,kind,quantity,physicalDelta,reservedDelta,createdAt}`. History page: `{items,page,pageSize,totalCount}`, default 1/20, maximum page size 100, deterministic descending timestamp/ID order. Invalid commands/headers/pages return 400; missing identities 404; unavailable quantity, incompatible state, key reuse and capacity return 409; storage failures are sanitized 503. Stock GET is a live snapshot; mutation replay is a historical response, so the UI refreshes after success.

Each history count/page pair shares a short Repeatable Read transaction. Later pages may use a newer snapshot; this is not a cross-page frozen export. The production proxy forwards Idempotency-Key explicitly, while unrelated sensitive request headers remain filtered.

The UI preserves catalog behavior and adds per-product Inventory access, balances, receipt/reservation commands, terminal actions, paged history and explicit refresh/error/loading states. A retry after an uncertain network outcome must retain the same key/content. Editing a command or deliberately starting a new operation must allocate a new key. No orders, payments, auth, broker or automatic expiry.

## Acceptance and review

Preserve the original 73 cases. Add meaningful domain tests and real-PostgreSQL independent-connection races for insufficient stock, last unit, fitting sums, duplicate keys, conflicting payloads, terminal races/replays and rollback on injected database failure. Assert persisted balances, active-reservation sums, movement deltas and receipt uniqueness. Hold a database row lock in a separate connection until competing requests are observed blocked, proving overlap rather than relying on scheduling alone. Verify Foundation-to-Inventory migration preserves existing products. Add interface mocked-HTTP tests without calling them E2E, full local verifiers, container builds and container HTTP checks. Independent final review before requesting publication authorization. No new dependency identities or tools.
