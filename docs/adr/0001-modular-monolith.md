# ADR 0001: Start with a modular monolith

Status: accepted for Foundation, 2026-12-02.

## Context

OrderFlow needs to demonstrate order-processing engineering eventually. Foundation currently needs only a product slice, health, persistence and verifiable automation. Distributed infrastructure would add failure modes without a product workflow to justify them.

## Decision

Use an ASP.NET Core composition host and a Catalog class library, organized by responsibility within that module. EF Core is used directly for the module's persistence. React consumes HTTP; PostgreSQL is the single datastore. Define module composition methods explicitly and add another module only when its behavior is implemented.

## Alternatives and consequences

A single unstructured host would save one project but make ownership less explicit. Separate Domain/Application/Infrastructure assemblies per future module would add unused boundaries and maintenance. Microservices would require deployment, networking and consistency decisions unrelated to Foundation acceptance.

The chosen structure keeps local debugging and transactions simple. Module discipline still requires review: a class library alone does not prevent a developer from bypassing ownership. Extract a service only when independent deployment or measured operational requirements justify it.
