# ADR 0003: atomic stock operations and durable idempotency

Date: 2026-12-03. Status: implemented locally; publication not authorized.

Inventory must not reserve more than available stock, repeat effects on retries, or persist a balance without its movement. All operations concern one product; there is no order, payment, broker, authentication or expiry workflow.

## Decision

Use PostgreSQL conditional atomic updates under explicit Read Committed transactions. `physical-reserved >= quantity` guards reservation creation; confirmation/cancellation condition the reservation update on `status='active'`. Affected rows determine the outcome. CHECK constraints enforce nonnegative balances and `reserved <= physical`; stock's FK references existing Catalog product identities. No read-then-unconditional-write or process mutex is used.

A transaction claims a globally unique Inventory idempotency key, compares the canonical action/target/quantity fingerprint, changes balances/state, appends movement and stores the original HTTP status/body/Location. `INSERT ... ON CONFLICT DO NOTHING` makes competing duplicates wait for the winner's commit. Equal payloads replay the receipt; different payloads conflict. Failure rolls back every effect and the claim. Response text is stored as text so JSONB canonicalization cannot alter exact replay bytes. No expiration/retention cleanup is introduced.

Lock order is claim → existing reservation when applicable → balance. Creation changes the balance and inserts a new reservation, never locks an existing one. Same terminal action with a new key returns the terminal representation without another movement; the opposite action conflicts. A confirmed reservation reduces physical/reserved; cancellation reduces reserved only.

Inventory owns its context/tables and separate migration history. Catalog owns products and the lookup SQL behind `ICatalogProducts`. That contract accepts Inventory's caller-owned open connection/transaction, eliminating a second checkout while a transaction holds the pool's last slot. It preserves replay/key conflict handling before Catalog validation and permits cached replay when Catalog lookup is unavailable. The migration adds the cross-module product FK explicitly without mapping Catalog's entity into Inventory's model. Catalog has no Inventory dependency.

History count and page rows share a short Repeatable Read transaction. They remain a consistent page during concurrent writes. Each new page/refresh uses a new snapshot; this is not a frozen cross-page export.

## Alternatives and trade-offs

- Explicit `SELECT FOR UPDATE` can protect the same state but adds lock/read steps and ordering discipline; UPDATE already takes the necessary row locks.
- EF optimistic tokens/Npgsql `xmin` detect stale writes but require conflict/retry policy for every multi-row operation under contention. They do not replace the transaction containing history and receipts.
- Atomic conditional updates fit the current single-product workflow and avoid an application retry loop. They are PostgreSQL-specific, intentionally serialize hot-product writes, and assume one shared database. A future database split or multi-product transaction needs a new decision, not an assumed extension of this guarantee.

Independent review found an initial nested pool checkout, inconsistent history snapshots and a proxy missing the required header. Real PostgreSQL, proxy HTTP and UI regression tests cover their corrections. An old panel's response also needed key-conditional retry cleanup; transient storage errors must recover without leaving controls disabled.

Sources and detailed comparison: [Inventory specification](../inventory-design.md). Verification and limitations: [delivery report](../inventory-verification.md).
