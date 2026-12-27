---
name: ef-migration
description: Change the PostgreSQL schema via EF Core entities and migrations. Use when adding tables, columns, indexes, or full-text search and job-table columns.
---

# Schema change

1. Change the entity in Domain and its `IEntityTypeConfiguration<T>` in Infrastructure.
2. Every knowledge or document record carries its source reference (source type, source ID, origin path or URL, capture time), a data classification (`public`, `internal`, `private`, `sensitive`), and a created/updated timestamp. Index the columns you filter on.
3. Store facts and generated output in separate tables or with an explicit `Origin` column. Never overwrite a source with a generated value.
4. Generate: `dotnet ef migrations add <Name> -p src/PersonalAIHub.Infrastructure -s src/PersonalAIHub.Api` (or the design-time factory, if the solution adds one).
5. Read the generated SQL. Check indexes (GIN for `tsvector` full-text search), nullability, and cascade rules. Never edit a migration that has been applied anywhere; add a new one.
6. Use deterministic keys and `ON CONFLICT` upserts so ingestion stays idempotent.
7. Apply the migration to a real PostgreSQL in an integration test, and check that the model has no pending changes.
8. Do not drop or rename columns that hold knowledge without a data-preserving step and an ADR. Update the backup and restore procedure if a new table or store is added.
