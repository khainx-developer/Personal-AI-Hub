# 0011. Paperless-ngx document management

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses to integrate an existing document management system instead of building one.

## Decision

- Paperless-ngx is integrated for document management.
- Reason: reuse mature document and OCR features.

## Consequences

- Paperless-ngx sits behind an adapter.
- No custom OCR engine is built.
- plan.md Milestone 3 also lists a minimal document pipeline. Choosing that pipeline over Paperless-ngx, or alongside it, needs a new ADR.
