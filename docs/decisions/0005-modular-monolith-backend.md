# 0005. .NET modular monolith backend

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses the backend shape for a single-user platform run on one home host.

## Decision

- The backend is an ASP.NET Core modular monolith on .NET.
- A separate Worker host runs background jobs.
- Reasons: familiar stack and simpler operations.

## Consequences

- Modules are not split into microservices. A workload is split out only for a clear runtime or scaling reason, recorded as an ADR.
- Modules reach each other only through their published contracts.
