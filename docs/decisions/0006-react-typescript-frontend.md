# 0006. React and TypeScript frontend

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses the frontend technology for the responsive web app.

## Decision

- The frontend is React with TypeScript.
- Reason: a flexible web UI.

## Consequences

- TypeScript runs in strict mode.
- API types are generated from or checked against the API contract, not hand-copied.
- The folder name of the web app is not decided here.
