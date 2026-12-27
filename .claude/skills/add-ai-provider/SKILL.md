---
name: add-ai-provider
description: Add or change a model provider adapter (Ollama, embedding runtime, cloud vendor) behind the AI Gateway. Use whenever code needs to call a language or embedding model.
---

# Add an AI provider adapter

Application modules never call a model runtime or vendor SDK directly. They call the AI Gateway. Adapters are the only code that knows a vendor.

1. Define or reuse the provider-neutral contract in the AI module (chat completion, embedding, capabilities). Do not leak vendor DTOs past the adapter.
2. Implement the adapter in Infrastructure as an `internal sealed` class. Register it through the AI module's DI extension.
3. Declare its capabilities (context size, modalities, locality: `local` or `cloud`) so the router can match tasks to models. Record the named model, not just "local" or "cloud".
4. Cloud adapters: the policy engine must allow the content's classification before the call. Minimize the request, redact secrets, and record provider, model, source IDs and the policy decision. Never log full prompts or completions by default.
5. Keys come from configuration or a secret store. Never commit them, never log them, and validate their presence at startup (`ValidateOnStart`).
6. Use `HttpClientFactory` with timeouts and bounded retries. Honour cancellation tokens.
7. Add the model to the routing table only after it passes the evaluation set (design section 7.7). Until then it is reachable only by an explicit test route.
8. Tests: fake the HTTP endpoint or use a recorded response; assert the request is minimized, the policy check runs first, and secrets do not appear in logs or errors.
