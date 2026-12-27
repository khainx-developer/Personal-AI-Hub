---
name: add-tool
description: Expose a capability to AI features as a tool (search, knowledge read/write, document lookup, Home Assistant state or action, automation trigger). Use when an AI feature needs to act on or read from the platform.
---

# Add an AI tool

A tool is a thin adapter over an Application use case. The use case holds the rules; the tool validates, calls, and maps.

1. Implement or extend the use case in the owning module's Application layer with typed request and result records. Authorization, policy and limits go here.
2. Register the tool in the tool registry, which is an allowlist. A tool that is not registered cannot be called by a model.
3. Give the tool a JSON schema for its arguments and validate every call against it before running the use case. Reject unknown fields.
4. Declare the tool's effect: `read` or `write`, and whether it is external (sends a message, spends money, changes access, or acts on a home device). Read tools need no confirmation. Write, external and safety-sensitive tools require an explicit user confirmation step; the model cannot confirm for the user.
5. Use an idempotency key for any tool that may be retried, so a repeated call does not repeat the side effect.
6. Results are focused and bounded: a limit with a sane default and a maximum, a truncation flag, and source references. No whole-document dumps.
7. Log every call: tool name, arguments with secrets redacted, the requesting feature, confirmation outcome, and result status.
8. Home Assistant tools use an entity and service allowlist. Read-only first. Locks, doors, alarms and ovens always require confirmation.
9. Tests: schema rejection, confirmation required for write tools, idempotent retry, and the use case being called (not bypassed).
