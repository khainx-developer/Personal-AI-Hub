# Backup and restore

Procedure for the core stores of the Compose stack in `deploy/compose/core.compose.yml`. It uses only `pg_dump`, `pg_restore`, Qdrant's built-in snapshot API and plain `tar.gz` archives. No new tool or container image is needed. The scripts run in Windows PowerShell 5.1 or later on the Docker host.

## What is backed up

| Store | Method | Required |
|---|---|---|
| PostgreSQL (`postgres_data`) | `pg_dump -Fc` inside the live `postgres` container | Yes |
| Original document files | `tar.gz` of the documents folder (`DOCUMENTS_DIR`) | Yes |
| Qdrant (`qdrant_data`) | Snapshot API, one snapshot per collection | Optional |
| Ollama (`ollama_data`) | **Skipped.** Models are re-downloadable. The pinned model names are recorded in `deploy/backup/models.txt` | No |

Qdrant is optional because it holds only derived vectors that can be rebuilt from PostgreSQL and the documents. A snapshot saves the re-embedding time.

Pinned images (from `deploy/compose/core.compose.yml`, also written into each `manifest.json`):

- `pgvector/pgvector:pg17`
- `qdrant/qdrant:v1.21.0`
- `ollama/ollama:0.40.26`

Pinned models: `deploy/backup/models.txt` holds one name per line (`#` lines are comments). It reads `# none pulled yet` until Milestone 2 pins models. Update it whenever a model is pulled.

The backup also keeps a canary row: it creates the table `backup_probe` and upserts the row `probe-001`. This is the "known test record" the restore check looks for. It is the only data the scripts write to the live database.

## Where backups go

Backups are written to a folder on the host, outside the repository: `%USERPROFILE%\PersonalAIHub-backups` by default, or the folder given with `-BackupRoot`. The script refuses a folder inside the repo working tree.

The documents folder is `DOCUMENTS_DIR` (environment variable or `-DocumentsDir`), default `%USERPROFILE%\PersonalAIHub-data\documents`. The backup fails with a clear message if it does not exist. There is no document ingestion yet, so create an empty folder for now.

Each run writes one set, `<BackupRoot>\<yyyyMMdd-HHmmss>\`:

```
postgres.dump              pg_dump -Fc output
documents.tar.gz           archive of DOCUMENTS_DIR
rowcounts.json             row count per table, used by the restore check
files.json                 file count and SHA-256 per document file
qdrant\<collection>.snapshot   only with -IncludeQdrant
manifest.json              image tags, model names, artifact checksums, Qdrant point counts, test record
```

## Run a backup

The core stack must be running (`docker compose -f deploy/compose/core.compose.yml up -d postgres qdrant`), with `deploy/compose/.env` present.

```
powershell -File deploy/backup/backup.ps1                    # PostgreSQL + documents
powershell -File deploy/backup/backup.ps1 -IncludeQdrant     # also Qdrant snapshots
```

It prints the set path and exits 0 on success, non-zero on failure (a failed run removes its partial set). Row counts are taken before and after the dump; if they differ, writes happened during the backup and the run fails. Stop writers and run it again.

Scheduling is out of scope. Run it by hand or from your own scheduler.

## Retention

7 daily and 4 weekly sets. After each successful run: sort sets newest first, keep the newest 7, then from the rest keep the newest set of each of the next 4 distinct ISO weeks, and delete every other set. Dates come from the folder name, not from file times. Folders whose names are not a set timestamp are never touched.

## Restore check

```
powershell -File deploy/backup/restore-check.ps1                      # newest set
powershell -File deploy/backup/restore-check.ps1 -BackupSet <path>    # a specific set
powershell -File deploy/backup/restore-check.ps1 -SkipQdrant
```

The check starts scratch containers from the pinned images on a throwaway internal network. They have no named volume, no published port and no connection to the live stack. The live containers and `postgres_data` are not touched. Scratch containers, network and temp folders are removed afterwards, also on failure.

| Condition | PASS when | FAIL when |
|---|---|---|
| `postgres-rowcounts` | every table's row count in the restored database equals `rowcounts.json` | any count differs, a table is missing or extra, or `pg_restore` fails |
| `postgres-testrecord` | `backup_probe` row `probe-001` (from the manifest) is returned by a query on the restored database | the row is not found |
| `qdrant-pointcount` | each collection in the manifest exists in the scratch Qdrant with the same point count | a collection is missing or the count differs |
| `files-count-checksums` | the extracted archive has the same file count and SHA-256 per file as `files.json` | any count, checksum, missing or extra file differs |

`qdrant-pointcount` is `SKIPPED` (not failed) when the set has no Qdrant snapshot or `-SkipQdrant` is given. The script prints one `PASS`, `FAIL` or `SKIPPED` line per condition, prints the names of failed conditions, and exits non-zero if any condition failed.

Run the check after every backup you rely on, and after changing the images.

## Restore for real

Restore into a stopped or empty stack. Do these steps by hand; the scripts never overwrite live data.

1. **PostgreSQL.** Start only `postgres`, create a fresh database, then restore:
   ```
   docker compose -f deploy/compose/core.compose.yml up -d postgres
   docker compose -f deploy/compose/core.compose.yml cp <set>\postgres.dump postgres:/tmp/postgres.dump
   docker compose -f deploy/compose/core.compose.yml exec postgres sh -c 'createdb -U $POSTGRES_USER restored && pg_restore -U $POSTGRES_USER -d restored --no-owner /tmp/postgres.dump'
   ```
   Then point the apps at `restored`, or drop the empty original database and rename. Remove `/tmp/postgres.dump` afterwards.
2. **Documents.** Extract into an empty folder and point `DOCUMENTS_DIR` at it: `tar -xzf <set>\documents.tar.gz -C <empty folder>` (use the Windows `tar.exe`).
3. **Qdrant (optional).** Copy each snapshot into the container's `/qdrant/snapshots` folder (`docker compose cp`), then call `PUT /collections/<name>/snapshots/recover` with body `{"location":"file:///qdrant/snapshots/<file>"}`. The Qdrant image has no curl or wget; use bash `/dev/tcp` as the healthcheck does, or the helper `Invoke-QdrantHttp` in `deploy/backup/lib.ps1`. If you skip this, rebuild the collections from PostgreSQL and the documents.
4. **Ollama.** `ollama pull <name>` for each name in `deploy/backup/models.txt`.

## Limits and warnings

- **A backup on the same disk as the live data does not protect against disk failure.** Copy sets to another disk or machine yourself. Off-host copies are out of scope for this item.
- Backup sets are **unencrypted copies of private data**. Keep the folder access-restricted. Choosing an encryption method is a decision for the owner and is out of scope here.
- Out of scope: scheduling, off-host copies, encryption tooling, the Ollama volume, and stores not in the core stack (Home Assistant, n8n, Paperless-ngx).
- Every new store needs a backup and restore step here (AGENTS.md rule 12). Add it when the store is added.
- Logs and console output pass through `Write-SafeLog`, which redacts the value of `POSTGRES_PASSWORD`. The scripts never print it and never put it on a command line; `pg_dump` runs inside the container over its local socket.
