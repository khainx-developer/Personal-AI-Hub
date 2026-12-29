# Runbook: deploy the Model Router migration

Migration `AddModelRouterTables` creates `routing_rules` and `model_capabilities` (see [ADR 0017](../decisions/0017-model-router-table-shape.md)). The migrator applies it automatically on deploy ([ADR 0018](../decisions/0018-migrator-runs-migrations-on-every-deploy.md)). No per-migration approval step and no manual command is needed.

## REQUIRED: take a database backup first

Take a PostgreSQL backup of the target database **before** every deploy. Do not deploy without a backup you have checked is readable. The procedure is in [backup.md](../backup.md). The full backup and restore procedure is built by task_1afc84e8 (the "Backup and restore procedure" item in [plan.md](../plan.md)); until it lands, a full `pg_dump` of the database is the minimum.

## Deploy

The `migrator` service in `deploy/compose/core.compose.yml` runs first on every deploy, before the API and Worker start. It applies all pending `AppDbContext` migrations with `Database.Migrate()` and exits.

```powershell
docker compose -f deploy/compose/core.compose.yml up -d --build
```

- The connection string is read only from the environment variable `ConnectionStrings__Postgres`, which Compose sets from `POSTGRES_CONNECTION_STRING` in `deploy/compose/.env`. That file is never committed. Never write its value in a ticket or a shared command history.
- Exit code 0 means the schema is current. Any failure exits non-zero and logs only the error type and message, never the connection string.
- The API and Worker services depend on the migrator with `condition: service_completed_successfully`, so a failed migration stops them from starting. (They are not Compose services yet; add that `depends_on` rule when they are.)
- An up-to-date database is a no-op that still exits 0.

Check the result:

```powershell
docker compose -f deploy/compose/core.compose.yml logs migrator
```

## Verify

```powershell
psql "host=<DB_HOST> dbname=<DB_NAME> user=<DB_USER>" -c "\dt routing_rules" -c "\dt model_capabilities" -c "\d routing_rules"
```

Expect both tables, and in `\d routing_rules` the unique index `ux_routing_rules_task_type` on `task_type`. `ux_model_capabilities_provider_model_capability` is the unique index on `model_capabilities`.

## Rollback

Rollback is restoring the backup taken above (see [backup.md](../backup.md)). Do not edit a migration, and never edit one after it has been applied anywhere. A schema fix is a new migration.

## Optional: migration bundle

`scripts/build-migrations-bundle.ps1` builds a standalone EF bundle at `artifacts/migrations/efbundle.exe`. It is optional and not part of the deploy. Use it only to inspect or run migrations by hand outside Compose, and only after the backup above. `artifacts/` is ignored by git.
