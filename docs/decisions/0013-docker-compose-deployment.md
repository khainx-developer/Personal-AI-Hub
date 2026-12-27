# 0013. Docker Compose deployment

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses how services are packaged and run.

## Decision

- Docker Compose runs the services.
- Reason: it suits a single home host.

## Consequences

- Image versions are pinned. `latest` is never used in long-running environments.
- Kubernetes and similar orchestration are not used without an ADR (AGENTS.md rule 13).
