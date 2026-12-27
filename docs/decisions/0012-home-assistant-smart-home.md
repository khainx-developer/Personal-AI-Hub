# 0012. Home Assistant for smart home

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses the smart home platform.

## Decision

- Home Assistant is the smart home platform.
- Reason: reuse a mature device and automation platform.

## Consequences

- Home Assistant is the system of record for devices.
- Access uses an allowlist of entities and services, and starts read-only.
- Safety-critical behaviour is deterministic rules in Home Assistant, not model output.
