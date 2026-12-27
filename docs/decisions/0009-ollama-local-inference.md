# 0009. Ollama for local inference

Status: Accepted

## Context

The [design section 17](../../personal-ai-hub-technical-design.md#17-key-architecture-decisions) chooses the local model runtime.

## Decision

- Ollama is the local inference runtime.
- Reason: a simple local model runtime.

## Consequences

- Local AI runs on CPU first.
- Modules reach Ollama only through the AI Gateway, never directly.
- The embedding model is not decided here. It is chosen by benchmark on real content.
