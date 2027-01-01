# YifyFileDownloader — Requirements

Status: agreed scope baseline, 2027-01-02. Implementation details marked TBD are not approved specifications. This document is the single requirements source for both repositories.

## 1. Product scope

A personal, local-device movie and torrent metadata management application. Preserve the existing standalone Windows Forms workflow, add ASP.NET Core APIs and scheduled/background execution, and build a separate Angular UI. The application manages metadata and execution history; downloading or distributing media files is outside this release's documented scope.

- Backend: [YifyFileDownloader](https://github.com/ariasher/YifyFileDownloader).
- Frontend: [YifyFileDownloaderUI](https://github.com/ariasher/YifyFileDownloaderUI).
- One shared SQLite database, not separate databases per host.
- Upgrade backend to .NET 10 LTS; align EF Core and dependencies. Upgrade Angular and tooling after checking compatibility. No fixed target Angular version has been agreed.
- Operate locally on the user's device. Wider/network exposure is out of scope unless explicitly reviewed and approved.

## 2. Functional requirements

| ID | Requirement | Acceptance |
| --- | --- | --- |
| FR-01 | List movies with search, filtering, sorting and pagination. | Existing filter capabilities (title, rating, year, runtime, language, genre) are preserved and corrected; return total count and stable pagination. |
| FR-02 | Movie CRUD and details. | Create, retrieve and modify metadata with validation; expose individual movie details and related metadata. |
| FR-03 | Soft deletion and activation. | Movie and torrent records use soft deletion, activation/deactivation and restoration. Movie deletion soft-deletes its associated torrents. Never silently hard-delete user metadata. Restoring a movie automatically restores only torrents deleted as part of that movie's cascade, preserving their pre-deletion activation state; independently deleted torrents stay deleted. A deleted child cannot be restored while its parent is deleted. |
| FR-04 | Torrent metadata CRUD. | Create, read, update, soft-delete, activate/deactivate and restore associated metadata without breaking foreign keys. |
| FR-05 | Bulk operations. | Bulk activate, deactivate and soft-delete; define selection scope, outcome reporting and atomicity before implementation. |
| FR-06 | Exports. | CSV, XML and JSON; final columns, selection/filter scope and file naming are agreed in the export task. |
| FR-07 | Manual duplicate management. | APIs and Angular UI identify potential duplicate movies/torrents for human review and manual soft deletion. Do not automatically detect, reconcile, merge, remove or reject duplicate business identifiers in collection. Do not impose new unique constraints on business fields where duplicates must be permitted. Primary keys and referential integrity remain mandatory. Candidate matching: positive external movie ID or normalized IMDb code, and normalized torrent hash; exact separate review groups, including inactive undeleted records by default and optional deleted audit scope. |
| FR-08 | Configuration management. | Shared configuration accessible to WinForms and API/UI; modifications apply to the next execution, not a job already in progress. Validate settings before storing or starting a run. |
| FR-09 | Shared metadata collection. | Preserve standalone WinForms operation and make common execution services available to Quartz. No duplication of collection/business logic across hosts. |
| FR-10 | Recurring jobs. | Quartz supports configured recurring collection jobs. Exact schedules/timezone, misfire policy and persistence strategy TBD. |
| FR-11 | One-time jobs. | Start a one-time collection with custom criteria using the API/UI. Exact criteria and defaults TBD; isolated run settings must not overwrite recurring configuration. |
| FR-12 | Job controls. | API/UI support start, stop, pause and resume. A stop retains previously committed records. Define pause/resume semantics and checkpoint/restart behavior before coding. |
| FR-13 | Failure handling. | Failed external API request terminates that execution; no automatic retry. Record outcome; retain previous commits. |
| FR-14 | Execution history. | Capture basic run time and status; expose history and current execution state to the UI. Distinguish a successful no-change run from an error. |
| FR-15 | Cross-process coordination. | Prevent conflicting collection executions when WinForms and Quartz share SQLite. Release or recover stale ownership safely. This is execution coordination, not duplicate-data filtering. |
| FR-16 | Raw API response cleanup. | Support periodic retention-based cleanup of stored raw responses without deleting movie/torrent metadata. Retention and cadence TBD. |
| FR-17 | Database maintenance. | Provide safe SQLite maintenance; define trigger, cadence and allowed operations before implementation. |
| FR-18 | Windows Forms. | Remain standalone, add a configuration section, reuse shared services and logging, report progress/errors, and support agreed cancellation behavior. |
| FR-19 | Angular UI. | Implement layout/navigation, movie and torrent metadata screens, duplicate review, bulk actions, exports, job dashboard/configuration/history and application settings. Searchable dropdowns required. Component library/theme and detailed page designs TBD. |

## 3. Non-functional requirements

- File-based configurable Serilog logging shared conceptually across hosts. Console logging is not required and should not be enabled. Logs and job history are separate; configure paths, levels, rolling and retention. Avoid logging secrets.
- Retain AutoMapper with the user's Bundle Community license; configure via a local environment variable (`AUTOMAPPER_LICENSE_KEY`), never commit the key or license file. Maintain eligibility and renew as needed.
- Local deployment: retain the option of bypassing outbound certificate validation as explicitly accepted for local use. Make it a deliberate configurable setting rather than an unconditional callback; normal certificate validation is the proposed default for new configurations. Do not interpret local execution as protection against outbound interception.
- Use environment-appropriate paths; never store a live production SQLite DB, log files, credentials or machine-specific secrets in Git. Preserve existing data on migration; do not reset or replace a user's DB.
- Short-lived EF Core contexts scoped per operation or job (implementation decision delegated to the assistant); do not share contexts across concurrent operations.
- Use safe, bounded pagination, consistent error responses, explicit DTO mapping, correct filter validation, cancellation propagation and transactional writes as appropriate.
- Prefer UTC for persisted audit/run timestamps and standard API date formats. Keep local time presentation to the UI.
- Automated tests required for each relevant task, including validation, CRUD, soft delete/cascade, manual duplicate management, config snapshots, job lifecycle, concurrency and migrations. Test using isolated SQLite fixtures, not the user's data or live external services.
- Retain existing solution/projects and avoid unrelated rewrites. No unnecessary architectural frameworks.

## 4. Decisions still to make (at the relevant task)

The product scope is agreed; these details intentionally remain open: complete field/validation contract, duplicate candidate grouping, export scope/columns and bulk failure semantics, exact recurring schedules and one-time criteria, pause/resume and restart checkpoint semantics, job persistence/lock recovery, raw-response and log retention, SQLite maintenance policy, Angular toolkit/themes, and local deployment/access configuration. The user delegated implementation choices on feature (2027-01-02); select reasonable defaults for each relevant task and document them. Ask only when necessary external inputs or access are unavailable, or when a decision would exceed the agreed project scope.

See [ARCHITECTURE.md](ARCHITECTURE.md), [ROADMAP.md](ROADMAP.md) and [AGENTS.md](AGENTS.md).
