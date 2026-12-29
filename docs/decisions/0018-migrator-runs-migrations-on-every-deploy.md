# 0018: Migrator runs migrations on every deploy

Status: Accepted

## Context

The Model Router migration `AddModelRouterTables` was generated but held back: it was to be applied by hand from a migration bundle, as a separate step, after repository-owner approval of each migration (open question Q7 of the requirement). Neither the API nor the Worker migrates at startup.

## Decision

- A separate console project, `PersonalAIHub.Migrator`, applies all pending `AppDbContext` migrations with `Database.Migrate()` and exits. Exit code 0 on success, non-zero on any failure.
- It runs on every deploy, before the API and Worker start. In Docker Compose it is the `migrator` service, and the API and Worker depend on it with `condition: service_completed_successfully`.
- It reads the connection string only from `ConnectionStrings__Postgres` and never logs it.
- The owner removed the per-migration approval gate. The approval gate of open question Q7 is superseded by this ADR.
- A database backup before deploy stays required. Rollback is restoring that backup, not editing a migration.
- The bundle script `scripts/build-migrations-bundle.ps1` stays as an optional tool and is not part of the deploy.

## Consequences

- A migration reaches the database as soon as it is deployed, so review happens in the pull request, not at deploy time.
- The API and Worker never run migrations, so only one process changes the schema.
- A failed migration stops the dependent services from starting.
