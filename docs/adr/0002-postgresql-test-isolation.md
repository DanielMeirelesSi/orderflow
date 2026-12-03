# ADR 0002: Real PostgreSQL with explicit development/test ownership

Status: accepted for Foundation, 2026-12-02.

## Context

SKU races, EF migrations and decimal storage need the real PostgreSQL provider. EF InMemory or SQLite cannot establish these guarantees. Tests must not reset development data or depend on a production database.

## Decision

Use the same PostgreSQL 18.7 image digest in development, local integration and the CI service. Development uses `orderflow_dev` on loopback 55432 and its own named volume. Tests use `orderflow_test` on loopback 55433, a separate Compose network and tmpfs storage; each HTTP test owns a random schema. The guard checks database, user, host and environment-specific port before creating any schema.

CI has an ephemeral job-owned PostgreSQL service on 5432. Trust authentication is confined to that disposable runner service; it is not the local development authentication policy. The local services use separately generated passwords stored only in ignored configuration. The PostgreSQL image's bootstrap user is its instance superuser; production least-privilege/migration roles require a later explicit design.

Mount development data at `/var/lib/postgresql`, the parent volume expected by the official PostgreSQL 18 image, which uses a version-specific PGDATA subdirectory. Verify persistence by inserting a synthetic product, force-recreating only the owned container without deleting the volume, then fetching that product again.

## Consequences

Integration tests require Docker/PostgreSQL and fail when the service is missing. Tmpfs test data is disposable on container recreation; a persistent development volume survives it. Never call `EnsureDeleted` on user-provided connections or delete a shared/public schema. Cleanup drops only the random schema that the current test generated.

The development port differs from PostgreSQL's default because an unrelated local process already uses 5432. No existing service or Windows port reservation was modified.
