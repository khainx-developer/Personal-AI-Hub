# Personal AI Hub

## Technical Architecture and Implementation Plan

**Status:** Proposed\
**Deployment:** Home-hosted\
**AI strategy:** Hybrid (local-first, cloud when appropriate)\
**Primary stack:** .NET, React, PostgreSQL, Qdrant, Ollama, Docker
Compose

------------------------------------------------------------------------

## 1. Project Vision

Build a private, home-hosted Personal AI Hub that provides reusable AI
capabilities for:

1.  **Personal Knowledge** --- capture, organize, connect, and retrieve
    personal knowledge.
2.  **Document Intelligence** --- ingest, OCR, classify, search, and ask
    questions about documents.
3.  **Smart Home** --- integrate with Home Assistant to understand
    device and sensor state and support safe automation.
4.  **AI Automation** --- automate repetitive work and personal-life
    workflows using events, schedules, and AI-assisted decisions.

The platform should provide shared infrastructure rather than four
disconnected applications.

### Guiding principles

-   Local-first: keep personal data and routine processing at home by
    default.
-   Hybrid AI: use local models for routine tasks; use cloud models for
    tasks that benefit from stronger reasoning and are allowed by
    policy.
-   Source-grounded answers: provide references to the original note,
    document, page, or event.
-   Human approval: require confirmation for sensitive or consequential
    actions.
-   Modular architecture: begin with a modular monolith; split services
    only when there is a clear operational reason.
-   Provider independence: use adapters so models and vendors can be
    changed without rewriting application features.
-   Incremental processing: process only new or changed content whenever
    possible.
-   Recoverability: back up databases, source files, configuration, and
    workflow definitions.

------------------------------------------------------------------------

## 2. Initial Hardware and Deployment Assumptions

Current PC:

-   CPU: Intel Core i5-14600K
-   Memory: 32 GB DDR5-5600
-   PSU: 650 W
-   GPU: not required for the first milestone

The CPU is sufficient to begin with document processing, metadata
extraction, small local embedding models, and lightweight local LLM
inference. Performance will depend on model size, quantization, context
length, concurrency, and workload.

### Hardware strategy

1.  Start with CPU inference and benchmark real workloads.
2.  Keep the embedding and inference interfaces provider-neutral.
3.  Add an NVIDIA GPU only when measurements show that local inference
    throughput or model size is a bottleneck.
4.  If buying a GPU primarily for AI, prioritize VRAM. A 12--16 GB card
    provides more flexibility for local models than an 8 GB card.
5.  Consider 64 GB RAM later if multiple databases, containers, document
    jobs, and local models run concurrently.
6.  Use an SSD with sufficient capacity for source documents, model
    files, databases, and backups.

### Always-on availability

A desktop PC does not need to run 24/7. If smart-home control must
remain available while the PC is off, run Home Assistant on a separate
low-power device or dedicated VM/host. Personal AI Hub can connect to it
over the LAN.

------------------------------------------------------------------------

## 3. High-Level Architecture

``` text
                 Phone / Laptop / Home LAN
                           |
                     React Web App
                           |
                  Reverse Proxy / HTTPS
                           |
                 ASP.NET Core API
                           |
       +-------------------+-------------------+
       |                   |                   |
 Knowledge Module    Document Module    Automation Module
       |                   |                   |
       +-------------------+-------------------+
                           |
                    AI Orchestration
              +------------+-------------+
              |            |             |
          Model Router   Retrieval     Tool Registry
              |            |             |
       +------+-----+      |       +-----+------+
       |            |      |       |            |
    Local AI     Cloud AI  |   n8n / HA    Integrations
    (Ollama)   (providers) |   adapters
       |                   |
       +-------------------+
                           |
                    Data Infrastructure
              +------------+-------------+
              |            |             |
          PostgreSQL     Qdrant      File Storage
              |
          Redis (optional cache / jobs)
```

### Logical components

  -----------------------------------------------------------------------
  Component                           Responsibility
  ----------------------------------- -----------------------------------
  React Web App                       Main user interface, search, chat,
                                      document library, automation status

  ASP.NET Core API                    Authentication, application use
                                      cases, API contracts, authorization

  Application modules                 Knowledge, documents, search,
                                      integrations, automation metadata

  Background Worker                   Ingestion, OCR coordination,
                                      chunking, embedding, scheduled jobs

  AI Gateway                          Provider adapters, model routing,
                                      policy enforcement, usage tracking

  Retrieval Service                   Keyword search, vector search,
                                      result fusion, source references

  PostgreSQL                          System of record for metadata and
                                      application state

  Qdrant                              Vector storage and semantic
                                      retrieval

  File storage                        Original documents, extracted
                                      artifacts, attachments

  Ollama                              Local LLM and, where supported,
                                      local embedding runtime

  n8n                                 Workflow orchestration and external
                                      app integrations

  Paperless-ngx                       Optional document management and
                                      OCR subsystem

  Home Assistant                      Smart-home device state and
                                      automation platform

  MQTT broker                         Optional device/event messaging
                                      where required
  -----------------------------------------------------------------------

------------------------------------------------------------------------

## 4. Technology Choices

  -----------------------------------------------------------------------
  Area                    Initial choice          Notes
  ----------------------- ----------------------- -----------------------
  Frontend                React + TypeScript      Responsive web app;
                                                  consider PWA

  Backend                 ASP.NET Core 10         Modular monolith

  Persistence             PostgreSQL              Source of truth

  Vector search           Qdrant                  Separate vector
                                                  collections by
                                                  embedding space/domain

  Local model runtime     Ollama                  Start CPU-only

  Embedding               Sentence Transformers   Benchmark models on
                          or Ollama embedding     actual content
                          model                   

  OCR                     Paperless-ngx OCR or    Choose based on
                          Tesseract               document workflow

  Document management     Paperless-ngx           Avoid rebuilding
                          (optional)              document management
                                                  unnecessarily

  Automation              n8n                     Workflow execution and
                                                  integrations

  Smart home              Home Assistant          Device registry and
                                                  home automation

  Messaging               MQTT / Mosquitto        Add only when devices
                          (optional)              or integrations need it

  Cache / coordination    Redis (optional)        Do not add until needed

  Deployment              Docker Compose          Separate compose
                                                  projects for
                                                  independently operated
                                                  systems

  Remote access           Tailscale or WireGuard  Avoid exposing internal
                                                  services directly to
                                                  the Internet
  -----------------------------------------------------------------------

Pin tested image versions for stable deployments; do not rely on
`latest` in long-running environments.

------------------------------------------------------------------------

## 5. Application Modules and Responsibilities

### 5.1 Knowledge

Capabilities:

-   Create and edit notes, ideas, bookmarks, and learning records.
-   Ingest Markdown, text, and permitted web content.
-   Add tags, topics, source metadata, and relationships.
-   Generate summaries and embeddings.
-   Search using keyword and semantic retrieval.
-   Answer questions with citations to source items.
-   Preserve provenance: where an item came from and when it was
    captured.

Example user questions:

-   "What have I saved about AI agent architecture?"
-   "Summarize my notes about personal knowledge management."
-   "Show related notes and explain how they connect."

### 5.2 Document Intelligence

Capabilities:

-   Upload PDFs, images, and supported Office documents.
-   Extract text and page information.
-   OCR scanned documents.
-   Classify document type.
-   Extract selected metadata, such as issuer, date, amount, expiry
    date, or contract parties.
-   Search across documents.
-   Ask questions with page-level references.
-   Detect potential reminders, such as renewal or expiry dates.

Recommended approach:

-   Use Paperless-ngx for document storage, OCR, and document-management
    capabilities where it fits.
-   Keep Personal AI Hub's own document metadata and retrieval
    integration behind an adapter.
-   Do not duplicate every Paperless feature in the custom application.

### 5.3 Smart Home

Home Assistant remains the system of record for devices, entities, and
home automation.

Personal AI Hub capabilities:

-   Read device and sensor states.
-   Explain home status in natural language.
-   Summarize energy or environmental readings where available.
-   Suggest automations.
-   Trigger approved Home Assistant scripts or services.
-   Notify the user about selected conditions.

Safety requirements:

-   Use an allowlist of permitted entities and actions.
-   Require confirmation for locks, doors, alarms, ovens, and other
    consequential devices.
-   Never let an LLM directly publish arbitrary MQTT commands.
-   Apply deterministic Home Assistant rules for safety-critical
    behavior.
-   Log every AI-proposed and AI-executed action.

### 5.4 AI Automation

Use n8n initially instead of building a custom workflow engine.

Example workflows:

  -----------------------------------------------------------------------
  Trigger                 Processing              Result
  ----------------------- ----------------------- -----------------------
  New document            OCR, classify, extract  Save and index document
                          metadata                

  New email (if           Categorize and          Notification or draft
  connected)              summarize               

  Meeting recording       Transcribe and          Save meeting notes
                          summarize               

  Scheduled evening job   Summarize selected      Daily digest
                          events                  

  Home sensor event       Evaluate rule and       Notification or
                          context                 approved action

  Saved article           Extract, summarize, tag Add to knowledge base
  -----------------------------------------------------------------------

The platform should store workflow metadata and execution references,
while n8n owns workflow execution.

------------------------------------------------------------------------

## 6. Backend Design

Start with a **modular monolith** in ASP.NET Core. Keep module
boundaries explicit, but deploy the API as one application initially.

Suggested solution:

``` text
src/
  PersonalAIHub.Api/
  PersonalAIHub.Application/
  PersonalAIHub.Domain/
  PersonalAIHub.Infrastructure/
  PersonalAIHub.Worker/
  Modules/
    Knowledge/
    Documents/
    Search/
    AI/
    Automation/
    Integrations/
    Notifications/
```

Responsibilities:

-   `Api`: HTTP endpoints, authentication, request validation.
-   `Application`: use cases, commands, queries, orchestration.
-   `Domain`: entities, value objects, domain rules.
-   `Infrastructure`: PostgreSQL, Qdrant, file storage, provider
    adapters.
-   `Worker`: background processing and scheduled work.
-   `Modules`: feature boundaries and module-specific contracts.

Do not create a separate microservice for every module at the start.
Separate only workloads with different runtime or scaling needs, such as
Python-based document processing or embedding, if required.

### Background processing

Use a durable job mechanism. For the first version, options include:

-   A PostgreSQL-backed job table with leasing, retries, and
    idempotency.
-   A mature .NET background-job library.
-   Redis-backed jobs only if Redis is already justified.

Do not rely on in-memory queues for jobs that must survive restarts.

Each job should include:

-   Job ID and type
-   Source ID
-   Status and attempt count
-   Created/updated timestamps
-   Error details
-   Idempotency key
-   Correlation ID

------------------------------------------------------------------------

## 7. AI Gateway and Model Routing

All application modules should call a common AI abstraction rather than
calling Ollama or cloud vendors directly. The Gateway classifies every
request by task type, scores its complexity, applies a policy
decision, and routes to a specific named model — never just "local" or
"cloud" as a binary, but a concrete model chosen for that task and
reviewed through the evaluation framework in §7.7.

### 7.1 Provider adapters

``` text
IAIChatProvider
  - OllamaChatProvider
  - OpenAIChatProvider
  - AnthropicChatProvider

IEmbeddingProvider
  - LocalEmbeddingProvider
  - CloudEmbeddingProvider (optional)

IOcrProvider
  - TesseractProvider
  - PaperlessIntegration
  - Other provider adapters as needed
```

Keep chat, embeddings, OCR, transcription, and reranking as separate
capabilities. A provider may implement only some capabilities.

### 7.2 Task classification

Every request declares an explicit task type rather than having the
Gateway guess it from content — the calling module already knows what
it is asking for.

``` csharp
public enum AiTaskType
{
    Embedding,
    Ocr,
    Classification,
    SimpleExtraction,
    RoutineSummary,
    ComplexReasoning,
    MultiDocumentSynthesis,
    SensitiveDocumentAnalysis,
    SmartHomeCommand,
    Chat // open-ended; complexity scoring subclassifies this
}
```

### 7.3 Complexity scoring

For the first version, use a deterministic heuristic scorer rather
than a model-based classifier, so routing stays fast, cheap, and
auditable without an extra inference call.

Signals combined into a weighted 0.0-1.0 score:

| Signal | How it is computed | Why it matters |
|---|---|---|
| Input token count | tokenizer count vs. threshold | long context needs a larger model |
| Source document count | distinct source IDs in context | multi-document synthesis is harder |
| Requested output type | structured = low, open reasoning = high | different capability needs |
| Retrieval confidence | top fused retrieval score | low confidence needs stronger reasoning to compensate |
| Explicit user flag | "explain in depth", "double-check this" | direct signal from the user |
| Recent local failure rate | retries/failures for this task type | adaptive fallback |

Starting tiers (tune after benchmarking real workloads, see §7.7):

-   Low (score < 0.30): local model, single pass.
-   Medium (0.30-0.65): local model, escalate to cloud only if a
    quality check fails.
-   High (> 0.65): cloud by default, subject to the policy check in
    §7.4.

Keep the scorer behind `IComplexityScorer` so the heuristic can later
be swapped for a small local classifier without touching the router.

### 7.4 Policy engine

The policy engine runs before complexity is allowed to send anything
off the home network. Rules are evaluated in order; the first hard
stop wins:

1.  Data classification gate — `sensitive` content or a
    `SensitiveDocumentAnalysis` task never goes to cloud, regardless of
    complexity. This is a hard-coded rule, not a per-request option, so
    it cannot be bypassed by a bug elsewhere.
2.  User consent gate — no stored consent for cloud processing on this
    source defaults to deny.
3.  Task-type default route — the table in §7.6, stored as data rather
    than compiled in, so it can be retuned without a redeploy.
4.  Budget gate — once a configured daily/monthly cloud-spend cap is
    hit, force local and surface a degraded-quality notice instead of
    failing outright.
5.  Availability gate — if Ollama is unreachable or its queue is deep,
    fail over to cloud when policy allows, or queue the job rather than
    drop it.

``` csharp
public interface IRoutingPolicy
{
    PolicyDecision Evaluate(AiRequestContext context);
}

public record PolicyDecision(
    bool CloudAllowed,
    string Reason,
    IReadOnlyList<string> RequiredRedactions
);
```

### 7.5 Model router

``` csharp
public class ModelRouter
{
    public RoutingDecision Route(AiRequestContext ctx)
    {
        var policy = _policyEngine.Evaluate(ctx);
        var complexity = _complexityScorer.Score(ctx);

        var wantsCloud = complexity.Tier == ComplexityTier.High
            || ctx.TaskType is AiTaskType.ComplexReasoning
                           or AiTaskType.MultiDocumentSynthesis;

        var useCloud = wantsCloud && policy.CloudAllowed;

        return new RoutingDecision(
            Provider: useCloud ? SelectCloudProvider(ctx) : "ollama",
            Model: SelectModel(ctx, useCloud),
            Tier: complexity.Tier,
            PolicyReason: policy.Reason,
            FallbackChain: BuildFallbackChain(ctx, useCloud)
        );
    }
}
```

A fallback chain matters in practice: a local model that times out or
returns low-confidence output should try the next entry (a bigger local
model, then cloud if policy allows) rather than failing hard. Record
every hop in the audit trail (§7.8).

Store the routing table as data, not code, so it can be retuned
without a deploy:

``` yaml
# config/routing-policy.yml
routes:
  - task: Embedding
    default: local
  - task: ComplexReasoning
    default: cloud
    requires_policy_check: true
  - task: SensitiveDocumentAnalysis
    default: local
    cloud_allowed: false
complexity_thresholds:
  low: 0.30
  high: 0.65
budgets:
  cloud_daily_usd_cap: 2.00
```

Load this into the `routing_rules` table (§8.1) rather than a flat
file once the API is running, so routing can later be adjusted from an
admin screen without new code.

### 7.6 Local model selection (hybrid strategy)

The local-model landscape moves fast; treat the entries below as
starting candidates to benchmark through the evaluation framework in
§7.7, not fixed choices. They are sized for the current CPU-only
starting hardware (Section 2): Intel Core i5-14600K, 32 GB RAM, no
GPU.

| Task tier | Starting candidate(s) | Approx. size / quant | Notes |
|---|---|---|---|
| Embedding | nomic-embed-text | ~137M | Ships with Ollama, fast on CPU, solid general baseline |
| Embedding (quality upgrade) | Qwen3-Embedding-0.6B or EmbeddingGemma-300m | 0.6B / 300M | Higher retrieval benchmark scores at similar CPU cost; re-embed existing content if you switch models (§8.2) |
| Classification / simple extraction | Qwen3.5 4B or Llama 3.2 3B | 3-4B, Q4_K_M | Fast turnaround for high-frequency routine tasks |
| Routine summary | Phi-4-mini-instruct | 3.8B, Q4_K_M | Strong reasoning-per-parameter for its size |
| Default local chat / RAG answers | Phi-4 14B or Qwen2.5 14B Instruct | 14B, Q4_K_M | Noticeably slower on CPU-only; benchmark tokens/sec before making this the default route |
| Complex reasoning / multi-document | Route to cloud by default on this hardware | — | Revisit once a GPU is added |

Quantization: start every chat/instruct model at GGUF `Q4_K_M`, the
common CPU-inference default balancing quality, RAM, and tokens/sec.
Benchmark `Q5_K_M` and `Q8_0` for the tasks where quality matters most
(§7.7) — they cost more RAM and are slower per token but can close the
quality gap enough to avoid a cloud hop.

GPU upgrade path (Section 2 already flags this as a later milestone):
a 12-16 GB card makes the "complex reasoning" tier practical locally —
a 32B-class model at Q4 becomes workable — but confirm through the
eval harness that local output actually matches cloud quality on your
own documents before moving that route away from cloud.

### 7.7 Model evaluation framework

Model and threshold choices should be driven by measurement against
your own tasks, not published benchmarks alone — your notes, your
documents, and your smart-home phrasing are not what MMLU or
HumanEval test, and the public leaderboards shift from month to month.

Approach:

1.  Golden test sets per task type — a small (20-50 item) hand-picked
    set per `AiTaskType`, kept under source control (e.g.
    `eval/golden/routine-summary.jsonl`), each with an input and an
    accepted answer or scoring rubric.
2.  Metrics per run:
    -   Quality — for tasks with one correct answer (extraction,
        classification), exact or fuzzy match against the reference.
        For open-ended tasks (summary, chat), a rubric score (e.g.
        1-5 on groundedness, completeness, correctness), scored either
        by a stronger model acting as judge or spot-checked by hand.
    -   Latency — p50/p95 tokens/sec and time-to-first-token, per
        model, per task type.
    -   Cost — $/1K tokens for cloud routes; local electricity/wear is
        a reasonable proxy but usually not worth tracking at home
        scale.
    -   Groundedness — for RAG answers, whether every claim traces to
        a retrieved source (ties into the "never treat vector
        similarity as proof" rule in §9).
3.  Run cadence — automatically whenever a model, quantization, or
    prompt template changes for a task; otherwise on a periodic
    schedule (e.g. monthly) to catch silent drift as Ollama or vendor
    models update underneath you.
4.  Promotion/demotion log — record which model is the active default
    per task type, when it changed, and the eval scores that justified
    the change. A row in `routing_rules` (§8.1) or a short changelog
    file is enough at this scale; the point is being able to answer
    "why did the router pick this model" months later.
5.  Feed results back into §7.3's complexity thresholds — e.g. if the
    medium tier is quietly producing poor RAG answers, lower the
    threshold rather than silently accepting worse quality at the same
    cost.

This does not need a heavyweight eval platform for a personal,
home-hosted system: a script that runs each golden set through the
current routing decision, records the metrics above, and flags
regressions is enough to start.

### 7.8 AI request audit fields

-   Request ID
-   User/session ID
-   Task type
-   Provider and model
-   Complexity score and tier
-   Policy decision and reason
-   Data classification
-   Source IDs (not unnecessary raw content)
-   Token/usage metadata when available
-   Latency
-   Fallback hop count
-   Success/failure
-   Approval status for tool actions

Do not silently send private data to a cloud provider. Every request
must resolve to an explicit policy decision, and that decision —
provider, model, and data classification — is recorded for each
request.

------------------------------------------------------------------------

## 8. Data Architecture

PostgreSQL is the source of truth. Qdrant stores vectors and retrieval
payloads. Original files remain in file storage or the selected
document-management system.

### 8.1 Initial PostgreSQL tables

  -----------------------------------------------------------------------
  Table                               Purpose
  ----------------------------------- -----------------------------------
  `users`                             Local users and identity metadata

  `knowledge_items`                   Notes, ideas, bookmarks, articles

  `knowledge_tags`                    Tags

  `knowledge_item_tags`               Many-to-many tag mapping

  `knowledge_relations`               Relationships between knowledge
                                      items

  `documents`                         Document metadata and processing
                                      state

  `document_pages`                    Extracted text and page metadata,
                                      if retained locally

  `document_chunks`                   Chunk text, source references, and
                                      indexing state

  `ai_requests`                       AI execution audit

  `ai_models`                         Configured model/provider metadata

  `automation_definitions`            Optional local metadata for
                                      workflows

  `automation_executions`             Workflow execution references and
                                      status

  `integrations`                      Integration configuration
                                      references

  `audit_logs`                        Security-sensitive actions and
                                      changes

  `background_jobs`                   Durable job state if using a custom
                                      job table
  -----------------------------------------------------------------------

Use UUID primary keys, UTC timestamps, JSONB only for flexible metadata,
and migrations under source control.

Example:

``` sql
CREATE TABLE knowledge_items (
    id UUID PRIMARY KEY,
    title VARCHAR(500) NOT NULL,
    content TEXT NOT NULL,
    item_type VARCHAR(50) NOT NULL,
    source_type VARCHAR(100),
    source_uri TEXT,
    metadata JSONB NOT NULL DEFAULT '{}',
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE documents (
    id UUID PRIMARY KEY,
    title VARCHAR(500) NOT NULL,
    mime_type VARCHAR(255),
    storage_key TEXT,
    external_document_id TEXT,
    source_system VARCHAR(50),
    classification VARCHAR(50) NOT NULL DEFAULT 'private',
    processing_status VARCHAR(50) NOT NULL DEFAULT 'pending',
    metadata JSONB NOT NULL DEFAULT '{}',
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE document_chunks (
    id UUID PRIMARY KEY,
    document_id UUID NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
    chunk_index INT NOT NULL,
    content TEXT NOT NULL,
    page_number INT,
    token_count INT,
    embedding_model VARCHAR(200),
    indexing_status VARCHAR(50) NOT NULL DEFAULT 'pending',
    metadata JSONB NOT NULL DEFAULT '{}',
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE (document_id, chunk_index)
);
```

Supporting tables for the Model Router (§7):

``` sql
CREATE TABLE routing_rules (
    id UUID PRIMARY KEY,
    task_type VARCHAR(50) NOT NULL,
    default_provider VARCHAR(50) NOT NULL,
    default_model VARCHAR(200),
    cloud_allowed BOOLEAN NOT NULL DEFAULT true,
    complexity_threshold_override JSONB,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE model_capabilities (
    id UUID PRIMARY KEY,
    provider VARCHAR(50) NOT NULL,
    model_name VARCHAR(200) NOT NULL,
    capability VARCHAR(50) NOT NULL,
    max_context_tokens INT,
    cost_per_1k_input_tokens NUMERIC(10,6),
    cost_per_1k_output_tokens NUMERIC(10,6),
    avg_latency_ms INT,
    enabled BOOLEAN NOT NULL DEFAULT true
);
```

`routing_rules` holds the task-to-model routing table from §7.5/§7.6
as data; `model_capabilities` records what each model can do and its
measured cost/latency from the evaluation framework (§7.7), so the
router reads decisions from the database instead of hardcoded values.

Add indexes for common filters, foreign keys, timestamps, and full-text
search. Decide retention and whether extracted page text should be
duplicated locally or retrieved from Paperless-ngx.

### 8.2 Qdrant collections

Start with separate collections such as:

-   `personal_knowledge`
-   `documents`
-   `meeting_knowledge` (later)
-   `codebase_knowledge` (optional future integration)

Each collection must have a defined embedding model, vector dimension,
distance metric, and payload schema.

Example payload:

``` json
{
  "source_id": "document-uuid",
  "source_type": "document",
  "title": "Example Contract",
  "chunk_index": 3,
  "page_number": 5,
  "classification": "private"
}
```

Important:

-   Do not mix incompatible embedding spaces in one vector collection.
-   Record the embedding model and version.
-   Re-embed when changing models.
-   Use stable source IDs to trace results back to PostgreSQL.
-   Apply payload filters for source type, access, and classification.

### 8.3 File storage

Keep original files separate from database storage. Use a structured
storage key, not a user-supplied filename as a filesystem path.

Possible layout:

``` text
data/
  documents/
  knowledge-attachments/
  imports/
  exports/
  backups/
```

If using MinIO, treat it as an optional S3-compatible storage layer. A
local filesystem volume is sufficient for the first version.

------------------------------------------------------------------------

## 9. Unified Search and RAG

Expose a unified search API so all modules use the same retrieval
behavior.

### Search endpoint

`POST /api/search`

Request:

``` json
{
  "query": "What have I saved about AI agent architecture?",
  "sources": ["knowledge", "documents", "meetings"],
  "limit": 10
}
```

Response:

``` json
{
  "results": [
    {
      "sourceType": "knowledge",
      "sourceId": "uuid",
      "title": "AI Agent Architecture",
      "excerpt": "Relevant source excerpt...",
      "score": 0.91,
      "reference": {
        "url": "/api/knowledge/uuid"
      }
    }
  ]
}
```

### Retrieval pipeline

1.  Normalize and validate the query.
2.  Apply authorization and source filters.
3.  Run PostgreSQL full-text search.
4.  Run Qdrant semantic search.
5.  Combine ranked results using Reciprocal Rank Fusion (RRF).
6.  Optionally rerank top candidates.
7.  Fetch authoritative source content.
8.  Build context with source references.
9.  Generate an answer.
10. Return answer and citations.

Never treat a vector similarity score as proof that a statement is true.
The answer must be grounded in retrieved source content.

------------------------------------------------------------------------

## 10. API Contracts

Suggested initial endpoints:

``` http
# Knowledge
POST   /api/knowledge
GET    /api/knowledge/{id}
PATCH  /api/knowledge/{id}
DELETE /api/knowledge/{id}
POST   /api/knowledge/ingest
POST   /api/knowledge/search

# Documents
POST   /api/documents
GET    /api/documents
GET    /api/documents/{id}
POST   /api/documents/{id}/reprocess
GET    /api/documents/{id}/content

# AI
POST   /api/ai/chat
POST   /api/ai/embeddings
POST   /api/ai/classify
GET    /api/ai/models

# Unified search
POST   /api/search

# Automation
GET    /api/automations
POST   /api/automations/{id}/trigger
GET    /api/automations/{id}/executions

# Home Assistant integration
GET    /api/home/entities
GET    /api/home/states
POST   /api/home/actions
```

For long-running operations, return a job ID and expose job status
rather than holding an HTTP request open.

Example chat request:

``` json
{
  "message": "Summarize my recent documents",
  "sources": ["documents", "knowledge"],
  "options": {
    "modelPolicy": "hybrid",
    "includeSources": true
  }
}
```

The server must enforce data policy; clients must not be able to bypass
privacy rules by selecting a cloud model directly.

------------------------------------------------------------------------

## 11. Docker Compose and Deployment

Use separate Compose projects or files for the core platform, document
management, automation, and smart home. This keeps lifecycle and
networking manageable.

### 11.1 Core Compose starter

This is a development-oriented starting point. Pin tested image versions
before stable deployment. Add health checks, migrations, backups,
secrets, and monitoring before relying on it.

``` yaml
services:
  postgres:
    image: pgvector/pgvector:pg17
    restart: unless-stopped
    environment:
      POSTGRES_DB: personal_ai
      POSTGRES_USER: ai
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
    volumes:
      - postgres_data:/var/lib/postgresql/data
    networks: [backend]

  qdrant:
    image: qdrant/qdrant:<PINNED_VERSION>
    restart: unless-stopped
    volumes:
      - qdrant_data:/qdrant/storage
    networks: [backend]

  ollama:
    image: ollama/ollama:<PINNED_VERSION>
    restart: unless-stopped
    volumes:
      - ollama_data:/root/.ollama
    networks: [backend]

  api:
    build:
      context: ../../
      dockerfile: deploy/docker/api.Dockerfile
    restart: unless-stopped
    environment:
      ConnectionStrings__Postgres: ${POSTGRES_CONNECTION}
      Qdrant__Url: http://qdrant:6333
      Ollama__Url: http://ollama:11434
    depends_on:
      - postgres
      - qdrant
      - ollama
    ports:
      - "127.0.0.1:8080:8080"
    networks: [frontend, backend]

  worker:
    build:
      context: ../../
      dockerfile: deploy/docker/worker.Dockerfile
    restart: unless-stopped
    environment:
      ConnectionStrings__Postgres: ${POSTGRES_CONNECTION}
      Qdrant__Url: http://qdrant:6333
      Ollama__Url: http://ollama:11434
    depends_on:
      - postgres
      - qdrant
      - ollama
    networks: [backend]

  web:
    build:
      context: ../../
      dockerfile: deploy/docker/web.Dockerfile
    restart: unless-stopped
    ports:
      - "127.0.0.1:3000:80"
    networks: [frontend]

volumes:
  postgres_data:
  qdrant_data:
  ollama_data:

networks:
  frontend:
  backend:
    internal: true
```

Replace `<PINNED_VERSION>` with actual tested tags before running. The
API needs a separately designed outbound route for approved cloud AI
providers and integrations; the internal backend network above
intentionally does not provide general Internet access.

### 11.2 Separate applications

Create separate Compose configurations:

``` text
deploy/compose/
  core.compose.yml
  documents.compose.yml
  automation.compose.yml
  home-assistant.compose.yml
```

Suggested services:

-   `documents`: Paperless-ngx and its required database/cache services,
    following its official deployment guidance.
-   `automation`: n8n and its persistent database/configuration.
-   `home-assistant`: Home Assistant; consider host networking or a
    dedicated VM/host where device discovery requires it.
-   `mqtt`: Mosquitto only if needed by the selected devices.

Do not expose PostgreSQL, Qdrant, Ollama, Redis, or management
interfaces directly to the public Internet.

### 11.3 Remote access

For access from phone and laptop:

-   Use Tailscale or WireGuard.
-   Use a reverse proxy with HTTPS if appropriate.
-   Require authentication even on the home network.
-   Do not use router port forwarding for internal databases or model
    endpoints.
-   Keep cloud provider credentials in secrets/environment
    configuration, not in Git.

------------------------------------------------------------------------

## 12. Security, Privacy, and Safety

### Data classification

Use a small, explicit classification system:

-   `public`
-   `internal`
-   `private`
-   `sensitive`

Default personal notes and documents to `private`.

### Cloud routing policy

Before sending content to a cloud provider:

1.  Identify the source and classification.
2.  Check whether cloud processing is allowed.
3.  Minimize the content sent.
4.  Obtain explicit user consent where required.
5.  Record provider, model, source IDs, and policy decision.
6.  Do not retain unnecessary prompt copies in logs.

### Tool execution

-   Maintain a tool allowlist.
-   Validate arguments against schemas.
-   Apply per-tool permissions.
-   Require confirmation for external communication, purchases,
    financial actions, access control, and safety-sensitive home
    actions.
-   Use idempotency keys for actions that may be retried.
-   Keep an audit trail.
-   Treat retrieved documents and web content as untrusted input, never
    as system instructions.

### Backups

Back up:

-   PostgreSQL dumps or tested physical backups.
-   Qdrant snapshots.
-   Original documents and attachments.
-   n8n workflows and credentials/configuration using supported
    procedures.
-   Home Assistant configuration and backups.
-   Compose files and environment templates (never plaintext secrets).

Keep at least one backup copy on a separate physical device. Test
restoration periodically.

------------------------------------------------------------------------

## 13. Observability and Operations

Minimum operational features:

-   Structured logs with correlation IDs.
-   Health endpoints for API and workers.
-   Job status, retries, and dead-letter/error states.
-   AI provider latency and failure metrics.
-   Model usage and cloud cost tracking.
-   Disk-space monitoring.
-   Database and vector-store backup status.
-   Audit logs for sensitive actions.

Avoid logging full private document content or secrets.

------------------------------------------------------------------------

## 14. Implementation Roadmap

### Milestone 1 --- Core Infrastructure

Deliverables:

-   Repository structure and architecture decision records.
-   Docker Compose for PostgreSQL, Qdrant, and Ollama.
-   ASP.NET Core API and worker.
-   React application shell.
-   Authentication for the home user.
-   Health checks and basic logging.
-   Database migrations.
-   Model Router skeleton: task classification, `routing_rules` /
    `model_capabilities` tables, single-hop routing with no fallback
    yet (§7).
-   Backup and restore procedure.

Acceptance criteria:

-   All core containers start reliably.
-   API can persist and retrieve a test record.
-   API can call the local model runtime.
-   Data survives container recreation.
-   No internal service is publicly exposed.

### Milestone 2 --- Knowledge Engine

Deliverables:

-   Create/edit knowledge items.
-   Ingestion pipeline.
-   Chunking and local embedding.
-   Qdrant indexing.
-   PostgreSQL full-text search.
-   Hybrid retrieval.
-   RAG answer with source citations.

Acceptance criteria:

-   A note can be ingested and retrieved.
-   Search returns both keyword and semantic matches.
-   Answers include source references.
-   Reprocessing is idempotent.
-   Updating/deleting a source updates its indexed chunks.

### Milestone 3 --- Document Intelligence

Deliverables:

-   Paperless-ngx integration or a minimal document pipeline.
-   PDF/image text extraction and OCR.
-   Metadata classification.
-   Document chunking and indexing.
-   Document Q&A with page references.
-   Reprocessing and error handling.

Acceptance criteria:

-   A scanned sample document can be processed.
-   Search results link to the original document and page.
-   Failed processing can be retried.
-   Sensitive documents stay local by default.

### Milestone 4 --- AI Automation

Deliverables:

-   n8n deployment.
-   Webhook integration.
-   Scheduled workflows.
-   Document-ingestion automation.
-   Daily digest.
-   Notifications.
-   Approval flow for consequential actions.

Acceptance criteria:

-   A new document triggers the expected workflow.
-   Workflow execution status is visible.
-   Retries do not duplicate side effects.
-   Sensitive actions require approval.

### Milestone 5 --- Smart Home

Deliverables:

-   Home Assistant integration.
-   Read-only entity/state access first.
-   Approved scripts/actions.
-   Selected sensor summaries.
-   Notifications.
-   Audit trail and confirmation UI.

Acceptance criteria:

-   The Hub can read selected Home Assistant states.
-   AI can explain state using current data.
-   Only allowlisted actions can be requested.
-   Sensitive actions cannot execute without required confirmation.
-   Home Assistant remains functional when the Hub is offline.

### Milestone 6 --- Optimization

Only after measuring real usage:

-   Build the model evaluation harness (§7.7) and re-benchmark local
    models against cloud quality before shifting any task's default
    route.
-   Add GPU acceleration if inference throughput requires it.
-   Consider 64 GB RAM if memory pressure is observed.
-   Add reranking.
-   Add more embedding models or collections.
-   Add voice and mobile capture.
-   Add additional integrations.

------------------------------------------------------------------------

## 15. Initial Backlog

Suggested first issues:

1.  Create repository and solution structure.
2.  Add architecture decision records (ADR).
3.  Add core Docker Compose.
4.  Add PostgreSQL migrations.
5.  Add Qdrant client and collection initialization.
6.  Add Ollama provider adapter.
7.  Add AI model registry and routing policy.
8.  Add knowledge item CRUD.
9.  Add ingestion job and worker.
10. Add embedding and indexing pipeline.
11. Add hybrid search endpoint.
12. Add RAG chat with source references.
13. Add React knowledge/search UI.
14. Add health checks, logs, and backup scripts.

Keep each issue small, testable, and independently reviewable.

------------------------------------------------------------------------

## 16. Explicit Non-Goals for the First Version

Do not build these initially:

-   Kubernetes.
-   Kafka or a distributed event platform.
-   A custom workflow designer.
-   A general-purpose multi-agent framework.
-   A custom OCR engine.
-   A custom smart-home device platform.
-   Multiple independently deployed .NET microservices.
-   Autonomous execution of sensitive actions.
-   Full cloud synchronization of private data.

Add them only when a demonstrated requirement justifies the complexity.

------------------------------------------------------------------------

## 17. Key Architecture Decisions

  -----------------------------------------------------------------------
  Decision                Initial choice          Reason
  ----------------------- ----------------------- -----------------------
  Deployment              Home-hosted             Data control and reuse
                                                  of existing PC

  AI strategy             Hybrid, local-first     Privacy and cost
                                                  control with cloud
                                                  reasoning when allowed

  Backend                 .NET modular monolith   Familiar stack and
                                                  simpler operations

  Frontend                React + TypeScript      Flexible web UI

  Primary database        PostgreSQL              Relational data and
                                                  metadata source of
                                                  truth

  Vector database         Qdrant                  Dedicated vector
                                                  retrieval

  Local inference         Ollama                  Simple local model
                                                  runtime

  Workflow engine         n8n                     Avoid building workflow
                                                  execution initially

  Document management     Paperless-ngx           Reuse mature
                          integration             document/OCR features

  Smart home              Home Assistant          Reuse mature device and
                                                  automation platform

  Deployment              Docker Compose          Appropriate for a
                                                  single home host

  Remote access           VPN                     Avoid public exposure
                                                  of internal services

  Voice commands          Wake word at home,      Hands-free control for
                          cloud Vietnamese        the household; cloud
                          speech-to-text, typed   accuracy for Vietnamese
                          rules before the local  with rules keeping
                          model (ADR 0014)        simple commands local

  Open: voice audio       Not decided             Needs a classification
  classification and                              and policy decision
  cloud speech provider                           before the cloud route
                                                  is enabled
  -----------------------------------------------------------------------

------------------------------------------------------------------------

## 18. Definition of Done for the First Release

The first usable release is complete when:

-   The platform runs on the home PC using Docker Compose.
-   The user can access the UI from a phone or laptop on the home
    network.
-   A user can create and search personal knowledge.
-   A document can be ingested, OCR-processed where needed, and
    searched.
-   RAG answers include references to their source.
-   Local inference is the default.
-   Cloud inference is controlled by explicit policy.
-   Background jobs survive restarts and can be retried safely.
-   Backups and a restore test exist.
-   No internal service is exposed directly to the public Internet.

**Recommended starting point:** implement Milestone 1, then build the
Knowledge Engine before integrating Paperless-ngx, n8n, and Home
Assistant. This validates the shared infrastructure before adding more
moving parts.
