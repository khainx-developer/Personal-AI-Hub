# 0004. Hybrid, local-first AI

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) sets the AI strategy. Personal content is private, and cloud models help with harder reasoning.

## Decision

- AI is hybrid and local-first: local models handle routine work, and cloud models are used only when policy allows.
- Reasons: privacy and cost control, with cloud reasoning when allowed.

## Consequences

- All model calls go through the AI Gateway, which applies policy before any content leaves the home host.
- The cloud provider and the routing rules are not decided here. Enabling any cloud provider route needs the human's approval (AGENTS.md).
