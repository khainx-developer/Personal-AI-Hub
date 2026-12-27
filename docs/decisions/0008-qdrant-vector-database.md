# 0008. Qdrant vector database

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses the vector database for semantic retrieval.

## Decision

- Qdrant is the vector database.
- Reason: dedicated vector retrieval.

## Consequences

- There is one Qdrant collection per embedding space or domain.
- Each Qdrant collection needs a backup and restore step in the backup procedure.
- Updating or deleting a source updates or removes its indexed chunks.
