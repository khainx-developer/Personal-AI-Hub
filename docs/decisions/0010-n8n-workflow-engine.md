# 0010. n8n workflow engine

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses how workflows are executed.

## Decision

- n8n is the workflow engine.
- Reason: avoid building workflow execution initially.

## Consequences

- No custom workflow designer is built.
- n8n arrives with Milestone 4.
- Workflow configuration needs a backup and restore step in the backup procedure.
