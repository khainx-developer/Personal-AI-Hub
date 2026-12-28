# Backup and restore

Stub. The full procedure belongs to the "Backup and restore procedure" item in [plan.md](plan.md) and will extend this file.

## PostgreSQL tables

Every table lives in the PostgreSQL database, so a full `pg_dump` backup covers it and a restore brings it back.

| Table | Content | Notes |
|---|---|---|
| `routing_rules` | One row per task type naming the provider and model | Editable data, retuned without a deploy. No production rows are seeded. Restore it with the rest of the dump, then re-check that each rule's model still has a `model_capabilities` row |
| `model_capabilities` | What each provider and model can do | Same dump and restore path |
