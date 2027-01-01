# Database migrations and backup

The API and Windows Forms application share one SQLite database. Migrations must be performed deliberately against a verified path with both hosts stopped. Do not run migrations automatically on application startup or point verification at existing user data.

## Metadata lifecycle migration

`20270102000000_MetadataLifecycle` upgrades the existing `20231102161733_Initial` schema. It preserves internal IDs and foreign keys, external identifiers (including duplicates), existing timestamps/activation/deletion state, raw API responses and instance logs. It adds non-unique lookup/lifecycle indexes, a restrictive parent foreign key, and a `DELETED_BY_MOVIE` provenance flag defaulting to false on legacy records. Legacy deletion provenance is unknown: do not guess or automatically restore old deleted records.

## Shared settings migration

`20270102010000_ApplicationSettings` adds a versioned singleton settings table; existing metadata is unchanged. The row is optional until an explicit settings save. No endpoint or machine-specific directory is imported automatically. A downgrade removes persisted settings, so retain a verified backup or export the configuration before any deliberate downgrade. Isolated tests exercise fresh migration, upgrade from legacy, downgrade/re-upgrade, and settings persistence.

## Execution checkpoint migration

`20270102020000_CollectionExecution` adds durable execution records and page checkpoints, without changing existing metadata or legacy instance logs. Downgrading removes execution history and resume checkpoints; keep a verified backup before downgrading. The local exclusive sidecar lock is not a schema object; never delete or replace it while a host is running.

## Shared path configuration

Set `YIFY_DB_PATH` to the verified absolute SQLite path in both application environments to use exactly the same file. If unset, each host can use an explicit connection string; otherwise both use the per-user local application data directory under `YifyFileDownloader/ytsdb.db`. Runtime uses ReadWrite mode and will not create a missing file. To initialize a new installation, deliberately migrate an explicit new file before starting either host. The previously bundled database is not copied to build output. Do not move or overwrite an existing database blindly.

## Safe upgrade procedure

1. Stop both application hosts; locate and verify the shared DB file. Confirm its migration history before applying anything. If the history is empty or unexpected, stop and investigate rather than marking migrations applied or resetting the database.
2. Make a consistent SQLite backup with the SQLite backup API or CLI `.backup`. Do not copy an open SQLite file while ignoring WAL contents. Keep the backup separately and verify it can be opened.
3. Create a separate working copy of the backup. Verify that its absolute path is **not** the live database path. Run the migration against this copy first, verify counts and relationships, inspect the schema and check `PRAGMA integrity_check` and `PRAGMA foreign_key_check`.
4. Only after successful verification, repeat the upgrade deliberately on the live path while the hosts remain stopped. Keep the pre-upgrade backup and verify the upgraded database before restarting a host.

From the backend repository's `YifyApi` directory after restore/build, the local EF tool can explicitly target the isolated working copy:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef database update 20270102020000_CollectionExecution --project ../YifyCommon --startup-project . --connection "Data Source=C:\path\to\isolated-working-copy.sqlite;Foreign Keys=True"
```

Replace the illustrative path with the verified absolute path. Local bootstrap/logging settings must be valid for the EF design-time host; the connection override targets the specified database. Do not run the command unchanged. Do not copy a repository-provided database over an existing database.

## Rollback

The migration includes a down migration for testing; downgrading **discards the new torrent cascade-provenance flag**, so it is not a lossless rollback after new lifecycle operations. Prefer stopping both hosts and restoring the verified pre-upgrade backup when an upgrade fails. This also discards changes made since the backup; retain the failed/upgraded database for diagnosis and reconciliation instead of overwriting it blindly. Never downgrade or restore a live database without an explicit local decision.

Automated integration tests create a synthetic legacy database, back it up to an isolated temporary copy, migrate the copy, check IDs, duplicate identifiers, relationships and audit values, downgrade and re-upgrade the copy, and confirm that the source remains unchanged. They do not read or migrate the user's database.
