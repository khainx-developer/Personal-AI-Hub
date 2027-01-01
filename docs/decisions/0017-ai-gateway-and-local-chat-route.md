# 0017. AI Gateway and local chat route

Status: Accepted

## Context

Milestone 1 has a Model Router skeleton but nothing sends a prompt to a model. This ADR adds the first model call: `POST /api/ai/chat`, through an AI Gateway, to the local Ollama runtime.

## Decision

- `AiGateway` (Application) is the only code path that triggers a model call. It fixes the task type to chat and the classification to private, routes with `ModelRouter`, calls the `IChatProvider` whose name equals the routed provider, and cuts the reply to the output limit. The provider contract holds no Ollama types.
- The Ollama adapter is `internal` in Infrastructure. It uses a named `IHttpClientFactory` client, a per-call timeout and no retry layer. No new package is added.
- Limits are options (`Ollama:MaxPromptChars` 8000, `Ollama:MaxOutputChars` 4000, `Ollama:RequestTimeout` 120 s), validated at start.
- The endpoint is the single place that maps results to status codes: 200, 400, 422 (no route), 503 (unreachable), 504 (timeout), 502 (bad provider response).
- The route is seeded by the manual Migrator, straight after the migrations and under the same advisory lock, with `INSERT ... ON CONFLICT DO NOTHING`. The API never seeds at start-up, and no data migration is added. An operator-edited row is kept; a deleted capability row is re-created.
- **The route is provisional and unbenchmarked.** `qwen2.5:3b` has not been run against the evaluation set (design section 7.7). It is the first route, so no existing default changes. Any later change to this route's default model needs the evaluation set first, and that set is not built here.
- Licence: the 3B size of qwen2.5 has a research, non-commercial licence. That is acceptable for personal use only. Any commercial or shared use needs a different model.
- `deploy/compose/dev.ollama-port.compose.yml` is an opt-in override that publishes Ollama on `127.0.0.1:11434` only. `core.compose.yml` is unchanged. Because the base network is `internal: true`, publishing needs a second, non-internal network (`access`) attached to Ollama, which gives the container outbound internet while the override is on. Tested: `backend` only and `backend` + `egress` fail to publish the port; `egress` only and `backend` + `access` work. The likely reason (an inference) is that Docker routes the published port through the network whose name sorts first, so the non-internal network must sort before `backend`; renaming `access` can break the port. Pulling a model needs the same access. The override also sets `OLLAMA_NO_CLOUD=1`, because with outbound access on Ollama otherwise requests cloud model details from ollama.com.
- Usage records are deferred. Architecture rule 3 (provider, model, source IDs, policy decision) is met in this task only by logs holding task type, provider, model, status and duration. Prompts and replies are never logged.

## Consequences

- The pinned model is listed in `deploy/backup/models.txt` as `name:tag`; a test ties it to the seeder constant.
- Provider names in `routing_rules` must equal `ModelRouter.LocalProvider` exactly.
- Persisted usage records, streaming, fallback chains and cloud routes are still to do.
