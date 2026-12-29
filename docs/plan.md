# Implementation plan

Current focus: **Milestone 1, core infrastructure.** In progress. Current item: none open here besides the health-check item (sign-in, sign-out and protected routes are in; see [ADR 0015](decisions/0015-single-admin-login-in-memory-session.md) and [ADR 0016](decisions/0016-logout-and-protected-routes.md)).

Source: [personal-ai-hub-technical-design.md §14](../personal-ai-hub-technical-design.md#14-implementation-roadmap) and the initial backlog in §15. Tick a box only when the work is built, tested and passing.

## Milestone 1: core infrastructure

- [x] Repository and solution structure (`PersonalAIHub.slnx`, `Directory.Build.props`, `Directory.Packages.props`)
- [x] Architecture decision records in `docs/decisions/`
- [x] Core Docker Compose: PostgreSQL, Qdrant, Ollama, pinned image versions
- [x] ASP.NET Core API and Worker hosts
- [x] React application shell
- [x] Authentication for the home user
- [ ] Health checks and basic structured logging
- [ ] Database migrations (EF Core)
- [ ] Model Router skeleton: task classification, `routing_rules` and `model_capabilities` tables, single-hop routing with no fallback. Task types include speech-to-text and text-to-speech so voice can be added without reshaping the router
- [ ] Backup and restore procedure

Follow-up gap: the PostgreSQL readiness probe has no healthy-path test against a real database, because Testcontainers is deferred. Add one when Testcontainers is approved.

Note: the Model Router skeleton has no policy engine, no usage or audit record and no cloud routes; it refuses any provider except local Ollama and never falls back. Its migration `AddModelRouterTables` is applied automatically on deploy by the migrator ([ADR 0018](decisions/0018-migrator-runs-migrations-on-every-deploy.md)); it has not been applied to any database yet. The table shape is recorded in [ADR 0017](decisions/0017-model-router-table-shape.md). `routing_rules` and `model_capabilities` join the stores the Backup and restore item must cover (see [backup.md](backup.md)). Deploy steps (backup first; the migrator runs before the API and Worker) are in [the runbook](runbooks/model-router-migration.md).

Note: backup and restore for the new stores (Postgres, Qdrant and Ollama volumes) is a follow-up under the Backup and restore item.

Acceptance:

- [x] All core containers start reliably
- [ ] API persists and retrieves a test record
- [ ] API calls the local model runtime
- [x] Data survives container recreation
- [ ] No internal service is publicly exposed

## Milestone 2: knowledge engine

- [ ] Create and edit knowledge items
- [ ] Ingestion pipeline (durable jobs)
- [ ] Chunking and local embedding
- [ ] Qdrant indexing
- [ ] PostgreSQL full-text search
- [ ] Hybrid retrieval
- [ ] RAG answer with source citations

Acceptance:

- [ ] A note can be ingested and retrieved
- [ ] Search returns both keyword and semantic matches
- [ ] Answers include source references
- [ ] Reprocessing is idempotent
- [ ] Updating or deleting a source updates its indexed chunks

## Milestone 3: document intelligence

- [ ] Paperless-ngx integration or a minimal document pipeline
- [ ] PDF and image text extraction, OCR
- [ ] Metadata classification
- [ ] Document chunking and indexing
- [ ] Document Q&A with page references
- [ ] Reprocessing and error handling

Acceptance:

- [ ] A scanned sample document can be processed
- [ ] Search results link to the original document and page
- [ ] Failed processing can be retried
- [ ] Sensitive documents stay local by default

## Milestone 4: AI automation

- [ ] n8n deployment
- [ ] Webhook integration
- [ ] Scheduled workflows
- [ ] Document-ingestion automation
- [ ] Daily digest
- [ ] Notifications
- [ ] Approval flow for consequential actions

Acceptance:

- [ ] A new document triggers the expected workflow
- [ ] Workflow execution status is visible
- [ ] Retries do not duplicate side effects
- [ ] Sensitive actions require approval

## Milestone 5: smart home

- [ ] Home Assistant integration
- [ ] Zigbee devices paired through Home Assistant ZHA with a USB coordinator; MQTT is not added unless a device needs it
- [ ] Read-only entity and state access first
- [ ] Approved scripts and actions
- [ ] Typed commands (for example, turn a light on or off) mapped to allowlisted entities by deterministic rules, without an LLM
- [ ] Selected sensor summaries
- [ ] Notifications
- [ ] Audit trail and confirmation UI

Acceptance:

- [ ] The hub reads selected Home Assistant states
- [ ] AI explains state from current data
- [ ] Only allowlisted actions can be requested
- [ ] Sensitive actions cannot run without confirmation
- [ ] Home Assistant keeps working when the hub is offline
- [ ] A typed light command works while the Ollama and cloud services are stopped

## Milestone 6: optimization

Start only after measuring real usage.

- [ ] Model evaluation harness, and re-benchmark local models against cloud quality before changing any default route
- [ ] GPU acceleration, if throughput requires it
- [ ] 64 GB RAM, if memory pressure is observed
- [ ] Reranking
- [ ] More embedding models or collections
- [ ] Voice and mobile capture
- [ ] Room microphone and speaker: wake word runs on the home network, not in the cloud
- [ ] Vietnamese speech-to-text through a cloud provider, after an ADR and a policy decision on voice audio (see [0014](decisions/0014-voice-command-pipeline.md))
- [ ] Voice command pipeline: typed rules first, local model second for free-form requests, then confirmation for sensitive actions
- [ ] Spoken replies through text-to-speech on the room speaker
- [ ] Measured accuracy of Vietnamese commands in the real rooms, recorded before choosing the speech provider and microphone
- [ ] Additional integrations
