# 0017: Model router table shape

Status: accepted

## Context

The Model Router skeleton (Milestone 1) stores routing as data so it can be retuned without a deploy. Voice task types must fit without reshaping the router, and no cloud route may be selectable yet.

## Decision

- `routing_rules` holds one rule per task type (unique index on `task_type`). `model_capabilities` holds one row per provider, model and capability.
- Task type and capability are stored as their enum names in `varchar` columns, so adding a task type is a code and data change, not a migration.
- No foreign key between the tables. A rule naming an unknown model gives a typed `ModelNotFound` no-route result instead of a constraint error.
- The router accepts a provider only if it is on a local allowlist (`ollama`). Any other provider gives `ProviderNotLocal`.
- Fallback chains, `cloud_allowed` and the cost columns of design section 8.1 are left out. A later migration adds them with the first cloud route and its policy check.
- The separate composite index of design section 8.1 on `model_capabilities` is dropped: the unique index on (`provider`, `model_name`, `capability`) already serves the (`provider`, `model_name`) lookup.

## Consequences

- Task-to-capability mapping is a single static table in the domain, so the router has no per-type branch.
- Cloud routing needs a new migration and a policy engine before the allowlist can widen.
