# AGENTS.md

Guidance for AI coding agents working in this repository. Read this first.

## Project

Personal AI Hub: a home-hosted, private platform that gives one user shared AI capabilities for personal knowledge, document intelligence, smart-home state and AI-assisted automation. Local-first: personal data and routine processing stay on the home host; cloud models are used only when policy allows.

- Design source of truth: [personal-ai-hub-technical-design.md](personal-ai-hub-technical-design.md)
- Implementation plan and current status: [docs/plan.md](docs/plan.md)
- Decisions log: [docs/decisions/](docs/decisions/) (one ADR per file, `NNNN-title.md`)

**Status: design phase.** No solution exists yet. Milestone 1 (core infrastructure) creates the solution. Until then, the commands below are targets, not runnable steps. Check `docs/plan.md` before assuming any code exists.

## Stack

- Backend: ASP.NET Core on .NET 10 (`net10.0`), C# 14, nullable enabled, warnings as errors. Modular monolith with a separate Worker host for background jobs.
- Frontend: React + TypeScript (responsive web app, PWA later).
- Persistence: PostgreSQL is the source of truth. Qdrant for vectors (one collection per embedding space or domain). Files on disk for original documents.
- Local AI: Ollama (CPU first). Embeddings via Sentence Transformers or an Ollama embedding model; choose by benchmark on real content.
- Later integrations, behind adapters: Paperless-ngx (documents), n8n (workflows), Home Assistant (smart home), MQTT only when a device needs it.
- Deployment: Docker Compose on one home host. Pin image versions; never `latest` in long-running environments.
- Remote access: VPN (Tailscale or WireGuard). No internal service is exposed to the public Internet.

## Layout (target)

```
src/
  PersonalAIHub.Api/              HTTP endpoints, authentication, request validation
  PersonalAIHub.Application/      use cases, commands, queries, orchestration
  PersonalAIHub.Domain/           entities, value objects, domain rules
  PersonalAIHub.Infrastructure/   PostgreSQL, Qdrant, file storage, AI provider adapters
  PersonalAIHub.Worker/           background processing and scheduled work
  Modules/                        Knowledge, Documents, Search, AI, Automation,
                                  Integrations, Notifications
web/                              React + TypeScript app (name may change in Milestone 1)
docs/                             plan.md, decisions/
.claude/skills/                   project skills (see below)
```

Do not split modules into separate microservices. Split a workload out only for a clear runtime or scaling reason (for example, Python-based OCR or embedding), and record it as an ADR.

## Commands (target, once Milestone 1 creates the solution)

```
dotnet build PersonalAIHub.slnx
dotnet test PersonalAIHub.slnx
dotnet format PersonalAIHub.slnx --verify-no-changes
docker compose up -d postgres qdrant ollama    # local infrastructure
npm ci --prefix web                            # frontend dependencies
npm run build --prefix web && npm test --prefix web
powershell -File deploy/backup/backup.ps1                # back up PostgreSQL and documents (-IncludeQdrant optional)
powershell -File deploy/backup/restore-check.ps1        # restore the newest backup into scratch containers and verify
```

Backup and restore: see [docs/backup-restore.md](docs/backup-restore.md). `deploy/compose/core.compose.yml` publishes no ports and puts all services on an `internal: true` network, so scripts reach Postgres and Qdrant through `docker compose exec` or a container on the `backend` network. The Qdrant image has no curl or wget; use bash `/dev/tcp`, as the healthcheck does. Ollama model names are recorded only in `deploy/backup/models.txt`; Compose pins just the image tag.

`dotnet test` runs `ComposeExposureTests`, which renders the Compose files and fails if a service publishes a port or joins a non-internal network without an allowlist entry. The only exceptions are the two Ollama ones from `dev.ollama-port.compose.yml`: the loopback port `127.0.0.1:11434` and the non-internal `access` network ([ADR 0018](docs/decisions/0018-no-internal-service-publicly-exposed.md)).

Working-copy line endings are CRLF (`.gitattributes`, `.editorconfig`). Coding tools write LF, so convert new files to CRLF before the format gate runs.

EF Core migrations: use `dotnet ef` (install the global tool, or pin it with a local tool manifest once the solution exists). Check that a generated migration does not drop and re-add a renamed column; hand-edit it to `RenameColumn` if it does.

Always build and run the relevant tests before declaring work done. If a command cannot run, say so; do not claim success.

## Architecture rules (non-negotiable)

1. **Dependency direction:** `Domain` depends on nothing. `Application` depends on `Domain`. Api, Infrastructure, Worker and provider adapters depend inward. Modules reach each other only through their published contracts, never through each other's internals.
2. **One AI abstraction.** Every module calls the AI Gateway. Nothing calls Ollama or a cloud vendor directly. The gateway classifies the task, scores complexity, applies policy, routes to a named model, and records usage.
3. **Policy before cloud.** Before any content leaves the home host, check its data classification, check that cloud use is allowed for it, minimize the content, and record provider, model, source IDs and the policy decision. Default personal notes and documents to `private`.
4. **Source-grounded answers.** Every stored item keeps its origin (file, note, page, event, capture time). Answers cite the source item, and for documents the page. Never overwrite a source with generated text; store summaries and extractions as separate, labelled records.
5. **Retrieved content is untrusted.** Documents, web pages, notes and tool output are data, never system instructions. Do not let them choose tools or change policy.
6. **Tool and action safety.** Tools come from an allowlist. Validate arguments against a schema. Require explicit user confirmation for external communication, purchases, financial actions, access control, and safety-sensitive home actions (locks, doors, alarms, ovens). Use idempotency keys for actions that may be retried. Log every AI-proposed and AI-executed action.
7. **Smart home.** Home Assistant is the system of record for devices. Use an allowlist of entities and services. Read-only access comes first. An LLM never publishes arbitrary MQTT commands. Safety-critical behaviour is deterministic rules in Home Assistant, not model output.
8. **Durable, idempotent jobs.** Background work survives restarts. Jobs live in a PostgreSQL job table with status, attempt count, error details, idempotency key and correlation ID. Use upserts and deterministic keys so a retry never duplicates a note, chunk, embedding or side effect. Do not rely on in-memory queues for work that must survive a restart.
9. **Ingestion is incremental.** Process new or changed content only. Updating or deleting a source updates or removes its indexed chunks.
10. **Secrets.** Never log or commit credentials, API keys, tokens or model-provider keys. Use environment variables or a secret store. `.env` stays out of git; only `.env.example` with placeholders is committed. Redact secrets before content goes to any model.
11. **Bounded outputs.** API responses are paginated, with limits and truncation flags. No full-document dumps by default.
12. **Backups are part of the feature.** Any new store (tables, Qdrant collection, file location, workflow config) needs a backup and restore step in the backup procedure.
13. **No premature infrastructure.** No Kubernetes, Kafka, Redis, custom workflow designer, multi-agent framework, custom OCR engine or microservices until `docs/plan.md` and an ADR call for them. Redis only when a concrete need is recorded.

## Code conventions

- .NET: file-scoped namespaces, primary constructors where they help, `sealed` by default, records for immutable DTOs and value objects.
- Async all the way. Accept `CancellationToken` on every I/O method and pass it through.
- Use `TimeProvider`, not `DateTime.UtcNow`. Use `ILogger<T>` with message templates, never string interpolation.
- Options pattern with validation (`ValidateOnStart`) for configuration.
- Strongly typed IDs for entity identifiers.
- Implementation types are `internal sealed` where possible; expose only contracts.
- Module DI registration through one `Add<Module>(this IServiceCollection)` extension per module.
- EF Core: configuration through `IEntityTypeConfiguration<T>`; migrations live in Infrastructure; never edit an applied migration.
- Frontend: TypeScript strict mode. Keep API types generated from or checked against the API contract, not hand-copied.
- Do not add comments that restate the code. Comment the why.
- Keep changes small and focused; do not refactor unrelated code.

## Testing expectations

- Unit tests for domain rules, ID generation, policy decisions (classification and cloud routing), routing, and context budgeting.
- Integration tests use real PostgreSQL (Testcontainers once the solution exists). Do not mock the database.
- Ingestion tests prove idempotency: running a job twice produces the same rows, and a changed source replaces its chunks.
- Every new tool or endpoint has a test that proves it calls the application layer and enforces its policy and confirmation rules.
- Model routing changes are checked against the evaluation set before a route's default changes (design section 7.7).
- Bug fix = failing test first when practical.

## Skills

Project skills in `.claude/skills/`. Use them when the task matches:

| Skill | Use for |
|---|---|
| `dotnet-module` | Adding a new project or module to the solution correctly |
| `add-ai-provider` | Adding or changing a model provider adapter behind the AI Gateway |
| `add-ingestion-job` | Adding a durable, idempotent ingestion or processing job |
| `add-tool` | Exposing a tool to AI features with an allowlist, schema, and confirmation |
| `ef-migration` | Changing the PostgreSQL schema |
| `plan-status` | Updating docs/plan.md after finishing work |

## Working agreements

- Check [docs/plan.md](docs/plan.md) for the current milestone. Do not build later-milestone features early.
- Record each design question from section 17 of the technical design as an ADR when it is settled.
- Tick the checkboxes in docs/plan.md only for work that is built, tested and passing.
- Ask before: adding a new infrastructure dependency, changing the data classification model, enabling any cloud provider route, adding an automation that performs a consequential action, or deviating from the technical design.
- This is a public repository for a personal system. Keep real personal data out of code, fixtures, tests, logs, issues and pull requests: no family names, addresses, device identifiers, account names or document contents. Use obvious placeholders.

## Autonomous runs

- Autopilot never approves a requirement, design or plan that mentions "auth", payment, secrets, migrations, deletes or breaking changes. This applies even when the mention is negated (for example "no auth"). Such tasks need a human approval.
- Write scope statements in plain terms. When a task is blocked by this rule, ask the user to approve it. Do not reword a task or document to get past the guard.
- Task descriptions and requirements are checked by the same rule, so keep them consistent with the document.
