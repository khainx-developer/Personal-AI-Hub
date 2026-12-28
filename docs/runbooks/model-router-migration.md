# Runbook: apply the Model Router migration

Migration `AddModelRouterTables` creates `routing_rules` and `model_capabilities` (see [ADR 0017](../decisions/0017-model-router-table-shape.md)). It is generated but **not applied**. Apply it only through the steps below, as a separate deploy step.

## Prerequisites

- Repository-owner approval for `AddModelRouterTables` is recorded (for example on the pull request). Do not continue without it.
- `dotnet-ef` is available. It is pinned in the local tool manifest `dotnet-tools.json` at the repo root. Restore it with:

  ```powershell
  dotnet tool restore
  ```

## REQUIRED: take a database backup first

Take a PostgreSQL backup of the target database **before** running the bundle. Do not run the bundle without a backup you have checked is readable. The procedure is in [backup.md](../backup.md). The full backup and restore procedure is built by task_1afc84e8 (the "Backup and restore procedure" item in [plan.md](../plan.md)); until it lands, a full `pg_dump` of the database is the minimum.

## Build the bundle

From the repo root on the Windows build machine. This does not connect to a database:

```powershell
.\scripts\build-migrations-bundle.ps1
```

The bundle is written to `artifacts/migrations/efbundle.exe`. `artifacts/` is ignored by git.

## Run the bundle

Run it as its own step, after the backup, against the target database. The connection string comes from the environment variable `ConnectionStrings__Postgres` (the same setting the app reads as `ConnectionStrings:Postgres`). Never write its value in a file, a command history you share, or a ticket.

```powershell
# ConnectionStrings__Postgres is already set in this shell from your secret store,
# for example: Host=<DB_HOST>;Port=5432;Database=<DB_NAME>;Username=<DB_USER>;Password=<DB_PASSWORD>
.\artifacts\migrations\efbundle.exe --connection $env:ConnectionStrings__Postgres
```

## Verify

```powershell
psql "host=<DB_HOST> dbname=<DB_NAME> user=<DB_USER>" -c "\dt routing_rules" -c "\dt model_capabilities" -c "\d routing_rules"
```

Expect both tables, and in `\d routing_rules` the unique index `ux_routing_rules_task_type` on `task_type`. `ux_model_capabilities_provider_model_capability` is the unique index on `model_capabilities`.

## Rollback

Restore the backup taken above (see [backup.md](../backup.md)). Do not hand-edit the migration, and do not edit it after it has been applied anywhere.

## Notes

- App startup does not migrate. Neither the API nor the Worker calls `Migrate`.
- Do not add a Compose migrator service. The bundle is the only supported way to apply this migration.
