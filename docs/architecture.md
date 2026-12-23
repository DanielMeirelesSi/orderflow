# OrderFlow architecture

## Boundaries

`OrderFlow.Api` owns composition, environment configuration, sanitized HTTP errors, health and OpenAPI. `OrderFlow.Modules.Catalog` owns products, HTTP contracts, EF persistence and migrations. The React client consumes that HTTP contract; it does not access PostgreSQL or hold database credentials.

Inventory now owns balances, reservations, movements, operation receipts and separate migrations. It depends on Catalog through a lookup contract using the caller-owned connection/transaction, without copying product ownership or acquiring another connection during a write. Catalog has no Inventory dependency. The modules intentionally share one PostgreSQL database. No generic repository, bus or empty technical layer is added. See [Inventory transaction ADR](adr/0003-inventory-atomic-transactions.md) and [specification](inventory-design.md).

## Product write

1. Validate the original JSON number's exact scale (including exponents and insignificant trailing zeros) before conversion to `decimal`; reject malformed or lossy input with Problem Details.
2. Normalize/validate SKU, name and decimal price in the product domain.
3. Persist through EF Core; PostgreSQL independently enforces required values, bounded price and SKU format/uniqueness.
4. Map only `ux_products_sku` unique violations to 409. A successful insert returns 201 and a retrievable product Location.

The unique constraint is the authority for races. A read-before-write check would not guarantee correctness. `numeric(10,2)` protects storage precision; the domain rejects excess fractional digits before PostgreSQL could round them. Direct SQL clients remain responsible for their input: PostgreSQL numeric typemods can round direct SQL values before check constraints run. The HTTP/domain boundary is the supported write interface.

## Read path and consistency

Listings are bounded (20 by default, maximum 100), ordered by unique SKU, and reject integer-offset overflow. Count and rows are separate queries under PostgreSQL's default isolation; concurrent insertions can change the count between those queries. Foundation does not promise a transactionally frozen catalog view.

## Failure and health

Database errors are classified without exposing provider messages. The host logs error type and trace identifier rather than connection strings or exception details. EF statement/error logging is disabled because even failed SQL can include sensitive values.

Liveness reports whether the host responds, independently of PostgreSQL. Readiness compares the exact Catalog and Inventory migration histories and queries all required columns of both modules. It rejects a reachable database with an empty schema, missing product table or stale migration history. It is not a comprehensive schema-drift audit of every index and constraint; migrations and integration tests provide those checks.

Schema changes are explicit through `--migrate` (Catalog then Inventory) or the existing local EF tool; Inventory has its own migration history. The preview migrates only an isolated test schema. App startup and readiness never run migrations. This makes a missing deployment step visible and avoids modifying a database while reporting health.

## Frontend and HTTP server

React owns catalog presentation and a form; `features/products/api.ts` validates untrusted response shapes. Network/JSON errors are recoverable, failed writes preserve input, and a synchronous pending guard plus disabled fields prevent overlapping submissions. The database still decides whether a SKU is unique.

Development uses Vite's same-origin proxy. The runtime web container uses Node 24's built-in HTTP server to serve `dist` and proxy `/api` to the fixed Compose API origin. It does not install a server framework, Nginx or global package. Static requests are limited to the entrypoint and recognized asset extensions; dotfiles/source files/traversal are denied. A realpath boundary prevents a symlink from serving a file outside `dist`. Proxy failures are sanitized; the allowlist forwards Idempotency-Key for Inventory and excludes unrelated authorization/cookie headers.

The server and API containers are local development artifacts, bound to loopback. Auth, rate limiting, production TLS, production migration credentials, rollout policy and distributed observability are intentionally outside Foundation. Do not expose this unauthenticated catalog publicly.

## Reproducibility and validation

Exact SDK/Node/npm versions, central NuGet versions, generated package locks, full Action SHAs and official image digests describe the executable inputs. Hosted Ubuntu runners still receive OS image updates. Shared PowerShell scripts define local and CI check payloads; Linux Docker builds exercise platform differences without claiming that GitHub scheduling or branch protection was tested.

See [requirements and acceptance](requirements.md), [dependency review](dependencies.md) and [execution evidence](foundation-verification.md).

## Inventory consistency and interface recovery

Writes use conditional updates in a single Read Committed transaction: idempotency claim, balance/state, movement and original response commit or roll back together. Histories use Repeatable Read for a consistent count/page snapshot; later pages can see newer data. Available stock is derived. CHECK/FK constraints complement the supported application write boundary.

The interface saves an unresolved semantic command/key in session storage before sending it. Unknown outcomes retry the same command even after panel remount. Cleanup compares keys so an older response cannot erase a newer pending operation. Storage failures block new mutations until recovery. Session storage is tab-local, not cross-device recovery. No orders, expiry, authentication or production deployment is added.
