# Implementation plan

Current focus: **Milestone 1, core infrastructure.** In progress. Current item: core Docker Compose (PostgreSQL, Qdrant, Ollama).

Source: [personal-ai-hub-technical-design.md §14](../personal-ai-hub-technical-design.md#14-implementation-roadmap) and the initial backlog in §15. Tick a box only when the work is built, tested and passing.

## Milestone 1: core infrastructure

- [x] Repository and solution structure (`PersonalAIHub.slnx`, `Directory.Build.props`, `Directory.Packages.props`)
- [x] Architecture decision records in `docs/decisions/`
- [x] Core Docker Compose: PostgreSQL, Qdrant, Ollama, pinned image versions
- [ ] ASP.NET Core API and Worker hosts
- [ ] React application shell
- [ ] Authentication for the home user
- [ ] Health checks and basic structured logging
- [ ] Database migrations (EF Core)
- [ ] Model Router skeleton: task classification, `routing_rules` and `model_capabilities` tables, single-hop routing with no fallback
- [ ] Backup and restore procedure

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
- [ ] Read-only entity and state access first
- [ ] Approved scripts and actions
- [ ] Selected sensor summaries
- [ ] Notifications
- [ ] Audit trail and confirmation UI

Acceptance:

- [ ] The hub reads selected Home Assistant states
- [ ] AI explains state from current data
- [ ] Only allowlisted actions can be requested
- [ ] Sensitive actions cannot run without confirmation
- [ ] Home Assistant keeps working when the hub is offline

## Milestone 6: optimization

Start only after measuring real usage.

- [ ] Model evaluation harness, and re-benchmark local models against cloud quality before changing any default route
- [ ] GPU acceleration, if throughput requires it
- [ ] 64 GB RAM, if memory pressure is observed
- [ ] Reranking
- [ ] More embedding models or collections
- [ ] Voice and mobile capture
- [ ] Additional integrations
