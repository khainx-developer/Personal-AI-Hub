---
name: add-ingestion-job
description: Add a durable, idempotent ingestion or processing job (notes, documents, OCR, chunking, embedding, indexing, scheduled work). Use when work must survive restarts and be safe to retry.
---

# Add an ingestion or processing job

Jobs run in the Worker host. They are stored in the PostgreSQL job table, not in memory.

1. Define the job type, its source ID and its idempotency key. The key is deterministic (for example source ID + content hash + step), so a retry maps to the same work.
2. Enqueue through the Application layer. Store: job ID, type, source ID, status, attempt count, timestamps, error details, idempotency key and correlation ID.
3. Lease a job before running it; release or fail it with the error recorded. Cap attempts and use backoff. Dead-letter jobs that exceed the cap so they stay visible.
4. Write results with upserts keyed by the deterministic ID. Replace the derived chunks and embeddings of a changed source; delete them when the source is deleted.
5. Keep facts separate from generated output. Extracted text and metadata carry the source reference (file, page, capture time). Summaries and classifications are stored as labelled, regenerable records.
6. Do not call a cloud model from a job until the policy check for the source classification passes (see the `add-ai-provider` skill).
7. Expose status (queued, running, succeeded, failed, retrying) through the API so failures are visible, not silent.
8. Tests: run the job twice and assert identical rows; change the source and assert the old chunks are replaced; simulate a crash mid-run and assert the retry completes without duplicates.
