# ADR 0002: PostgreSQL as Source of Truth

## Status
Accepted

## Context
The product requires durable, queryable, relational state with transactional guarantees. MVP needs deterministic writes and later deterministic projections.

## Decision
PostgreSQL is the only system of record. EF Core migrations define and evolve schema.

## Consequences
- Single authoritative persistence model.
- Strong consistency and transactional boundaries for command commits.
- Clear migration path for future projections and memory features.
