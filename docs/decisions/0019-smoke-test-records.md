# 0019. Smoke test records

Status: Accepted

## Context

The Milestone 1 acceptance check "API persists and retrieves a test record" needs a route that writes a row to PostgreSQL and reads it back. No domain entity exists yet that could serve.

## Decision

- `POST /api/smoke/test-records` stores one record and `GET /api/smoke/test-records/{id}` reads it back. Both routes sit behind the admin session (ADR 0016) and are permanent.
- The record holds an id, a text of 1 to 200 characters and a UTC creation time. The rule lives in the `TestRecord` domain type; the endpoint only maps results to status codes (201, 400, 200, 404).
- The `test_records` table, created by the `AddTestRecords` migration, is scaffolding with no domain meaning. It is never read by another feature.
- The table is in the same PostgreSQL database, so the existing `pg_dump` covers it. No extra backup step is needed.
- Tests and docs use placeholder text only; no real content is stored.

## Consequences

- Every migration must update the tests that list tables and count migrations.
- The backup tests build their schema from the generated migration SQL, piped into the throwaway container, so `test_records` is part of the restore check.
