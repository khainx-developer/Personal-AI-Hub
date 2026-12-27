# 0001. Record architecture decisions

Status: Accepted

## Context

The technical design makes several choices (modular monolith, PostgreSQL as source of truth, local-first AI, Docker Compose on one host). Some are still open questions. Without a record, the reasons behind a choice get lost and agents or contributors may reverse it by accident.

## Decision

- Each significant decision or settled open question gets its own file here: `NNNN-title.md`, numbered in order and never reused.
- The baseline decisions in §17 of [the technical design](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) are accepted as the starting point. A new ADR supersedes one of them only by stating so and linking back.
- An ADR has a status (Proposed, Accepted, Superseded by NNNN), a context, the decision, and its consequences.

## Consequences

- Changes that deviate from the design must come with an ADR, and the plan links to it.
- Agents follow [AGENTS.md](../../AGENTS.md) and ask before deviating from the design.
