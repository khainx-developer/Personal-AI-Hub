# 0007. PostgreSQL as source of truth

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses the primary database.

## Decision

- PostgreSQL is the primary database.
- Reason: it holds relational data and metadata as the source of truth.

## Consequences

- The durable job table lives in PostgreSQL.
- Integration tests use a real PostgreSQL, not a mock.
