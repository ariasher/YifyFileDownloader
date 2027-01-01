# YifyFileDownloader — Architecture

Status: target architecture proposal based on the 2027-01-02 review and agreed scope. Only the baseline described below exists today; target modules are not yet implemented.

## 1. Current baseline

Backend reviewed at develop commit `340e5ae0d80a552449e67afa61103230189d741a`; frontend at original main commit `b7fcab71a43b9877501d5235562e0e214118a6f5`.

| Project | Current responsibility |
| --- | --- |
| YifyCommon | Entities, SQLite DbContext, EF repositories/services and migrations |
| YifyApi | ASP.NET Core controllers, DTOs, AutoMapper, validation, read-only movie endpoints |
| YifyFileDownloader | Windows Forms UI, external metadata client, collection loop and persistence |
| YifyTests | xUnit project with placeholder test |
| YifyFileDownloaderUI | Angular 20 standalone starter application in separate repository |

Backend targets .NET 8 and EF Core 9.0.5, with Serilog, AutoMapper, Swashbuckle and API versioning dependencies. Current database tables: API, MOVIE_DETAILS, TORRENT_DETAILS and INSTANCE_LOGS. Initial migration dated 2023-11-02. Existing movie/torrent relationship is one-to-many. Current UI contains no implemented feature screens.

### Review findings to address

- TLS certificate callback accepts any certificate and explicitly enables legacy protocols; make bypass configurable per accepted risk.
- Hard deletion is implemented in sync and async repositories despite existing logical deletion fields; migration has cascade hard-delete behavior.
- Form lifetime DbContext and background tasks risk concurrent access; button is re-enabled before final log save. Run loop and business logic live in the form; no cancellation, reliable end-of-results or durable recovery.
- Repository/service transaction ownership and repetitive query overloads need simplification. Read-only queries track entities unnecessarily in many paths; pagination offset can overflow and nonunique sorting is not stable.
- Explicit MId-to-MovieId DTO mapping missing; malformed string.Format placeholders in filter validation; request defaults not initialized; unexpected exceptions reported as HTTP 400. List response lacks total count; substring-based filters need review.
- Absolute developer-machine paths, split configuration, inconsistent logging and committed database copied to output on build. Do not overwrite existing data.
- Movie/torrent business identifiers are not reliably unique; duplicate review is an intentional human task, not a collection-time uniqueness constraint.
- No meaningful automated tests or CI workflow found during static review. Runtime behavior, live SQLite records, package vulnerabilities and build were not validated.

## Upgrade checkpoint — task 1.4 (2027-01-02)

The backend feature branch now targets .NET 10: net10.0 for API, common and tests; net10.0-windows for WinForms. Root global.json selects a stable SDK in the .NET 10 line. EF Core runtime, SQLite and retained SQL Server provider, PMC tools, API design-time package, and local dotnet-ef are aligned to 10.0.16. Microsoft.Extensions.Hosting is 10.0.16, Serilog.Extensions.Logging 10.0.0, Swashbuckle and annotations 10.3.1, Microsoft.NET.Test.Sdk 18.0.1. The legacy API-versioning package is replaced by Asp.Versioning.Mvc 10.2.1; register MVC integration and combine existing header and URL segment readers so existing versioned routes are supported. No database migration, logging behavior, business logic, frontend or schema changes are part of this upgrade.

Verification: project/manifest configuration statically checked; NuGet package metadata reviewed, but restore, compilation, unit tests and route smoke tests could not run because the execution environment lacks dotnet. Verify in task 1.5 using .NET 10 before functional refactoring. On Windows: `dotnet restore YifyFileDownloader.sln`, `dotnet build YifyFileDownloader.sln --no-restore`, `dotnet test YifyTests/YifyTests.csproj --no-build`, and `dotnet tool restore --tool-manifest YifyApi/.config/dotnet-tools.json`. Run API smoke tests using an isolated database. On non-Windows, Windows targeting may require `-p:EnableWindowsTargeting=true`; actual WinForms execution still requires Windows. Do not apply migrations to live data for verification.

AutoMapper follow-up (task 1.4): retain AutoMapper; user obtained a Bundle Community license. Upgrade to [17.0.0](https://www.nuget.org/packages/AutoMapper/17.0.0), which targets .NET 10, and use the required DI configuration callback. [License auto-discovery](https://docs.automapper.io/en/latest/License-configuration.html) reads `AUTOMAPPER_LICENSE_KEY` (or `LUCKYPENNY_LICENSE_KEY` for the bundle). Set the environment variable on the user's device from the private license file; never commit the license key, license file, secrets or real configuration values. Renew/refresh the key annually while eligible. The token's presence/shape was checked only; signature/entitlement and runtime validation remain unverified. Verify mapping configuration and API smoke tests in task 1.5; address existing mapping correctness in task 2.1. Other existing packages remain until their relevant tasks; this was not a complete dependency audit.

## Test baseline — task 1.5

YifyTests references YifyApi and YifyCommon and uses xUnit, EF with in-memory SQLite, and ASP.NET Core WebApplicationFactory. Unit tests cover pagination bounds, filter normalization and mapping; SQLite tests cover repository commit, movie/torrent relation, active filtering and permitted duplicate external IDs; HTTP smoke tests cover the existing versioned GET, basic/filtered lists and invalid pagination. Test fixtures use synthetic metadata and no external API calls. The HTTP fixture sets a unique temporary SQLite and log directory before startup, checks the effective DB path before creating the fixture schema and restores environment settings after teardown. A nonparallel test collection prevents concurrent process-level setting changes. No real license key or live database is required, and no live migration is executed. Three skipped regression tests track known filter, external ID mapping and pagination overflow defects; enable at their linked roadmap tasks. The Windows-only feature CI workflow uses read-only repository permissions, restores tools and dependencies, builds the solution and runs tests without secrets or deployment. Local compilation is still blocked by missing SDK, but Windows CI run 53185907357 passed restore, tool restore, build and tests (20 passed, 3 skipped; 67 build warnings, 0 errors) after updating direct Newtonsoft.Json references to 13.0.4. Actual license validation remains a local-user operation.

## Repository refactor — task 1.6 (verified)

The API retains request-scoped contexts; WinForms uses a context factory and disposes a fresh context for last-run lookup, raw response storage, each movie-page save and final run log. The UI prevents starting overlapping runs while final log persistence is outstanding. Repository writes stage changes in one scoped context; commit uses EF's SaveChanges transaction, so multiple repositories can stage atomic changes without nested transaction ownership. Commit clears tracked state after saving; rollback discards the scope's pending tracked changes; callers providing an explicit transaction own its commit/rollback. Read queries are no-tracking. Existing public query overloads delegate to common ordering/paging logic; primary-key tie-breakers stabilize sorting and overflowing page offsets return no results. Metadata cache is no longer process-wide mutable state. Existing collection stopping/filtering rules, hard-delete behavior, timestamp semantics and string truncation remain pending their dedicated tasks; this refactor does not change schema or API contracts. Windows CI run 53186489962 passed restore, tool restore, solution build (63 warnings, zero errors) and tests (27 passed, two skipped). Interactive form behavior is not verified by the automated workflow.

## Schema preparation — task 1.7 (verified)

Preserve existing internal IDs, external business identifiers, audit columns and legacy values. Add non-unique IMDB/hash and lifecycle read indexes; retain existing indexes until measured optimization. Active-only repository queries exclude both inactive and deleted records; all-record queries include records for explicit administration. The EF model prohibits cascading physical deletes (restrictive FK) and rejects tracked movie/torrent hard deletes in SaveChanges. This guard is not a substitute for lifecycle services or authorization; avoid raw SQL/ExecuteDelete for metadata. Actual SQLite schema changes are deferred to the tested migration in task 1.8. Separate settings/job/lock storage will be finalized when those contracts are established rather than creating speculative tables. Existing local timestamps are not reinterpreted as UTC. Under the user's delegated design authority, choose independent deletion and activation state: DeletedAt indicates deletion, and IsActive is retained while deleted. On movie soft deletion, mark every previously undeleted torrent with DeletedAt and DeletedByMovie=true, leaving previously deleted torrents unchanged. Restore only cascade-deleted torrents on movie restoration, clearing both deletion fields and preserving IsActive; never restore a torrent while its parent is deleted. A new non-null DeletedByMovie flag defaults false (including legacy rows), with a check constraint requiring DeletedAt when true. Changes are transactional, using a single UTC timestamp. Service/API implementation follows tasks 2.3–2.4. Windows CI run 53187266624 passed restore, build (63 warnings, 0 errors) and tests (30 passed, 2 skipped); provenance follow-up CI run 53187759943 passed (31 passed, 2 skipped, 63 warnings, 0 errors). The new tests use isolated SQLite and verify the EF guard, restrictive FK, non-unique identifiers and active-only query behavior.

## Migration — task 1.8 (verified)

Migration `20270102000000_MetadataLifecycle` updates the existing SQLite schema and model snapshot, preserves legacy records, and adds the newly approved lifecycle constraints/indexes/flag. Automated tests exercise fresh installation, model snapshot consistency, upgrading a temporary SQLite backup copy, preserving duplicate metadata and audit values, enforced restrictive FK, downgrade/re-upgrade and source isolation. Down migration removes provenance, so restoring a verified backup is preferred for production recovery. CI run 53188577298 passed both migration tests (33 passed, 2 skipped, 63 warnings, 0 errors). No actual user database has been accessed. See [MIGRATIONS.md](MIGRATIONS.md) for safe upgrade/backup precautions.

## Bootstrap and API conventions — task 1.9 (verified)

Both hosts resolve the same SQLite file using `YIFY_DB_PATH` (absolute path) first, explicit host connection string second, and per-user local application data `YifyFileDownloader/ytsdb.db` last. Runtime uses SQLite ReadWrite mode with foreign keys enabled, never creates or replaces a file; migrations are deliberate separate operations. The old committed database is no longer copied to build output and is not accessed or modified; users must verify their configured path. New database files and local settings are ignored. The API defaults to loopback HTTP on 127.0.0.1:5219, rejects non-loopback URL configuration/Kestrel endpoint overrides and blocks remote IPs; development HTTPS remains optional. File logging only, with host-specific default log paths; full persisted logging configuration follows task 3.3. Preserve existing versioned routes and status/message/data response envelope. Omitted pagination defaults to page 1, limit 10 (maximum 100); validation/model-binding failures return 400 with errors, unexpected server failures return generic 500. Full movie filters, total counts and explicit DTO mapping follow task 2.1. Historical timestamps are not changed; use UTC for new audit fields. CI run 53189202995 passed (53 passed, one skipped, 62 warnings, zero errors).

## Movie reads — task 2.1 (verified)

Existing `GET /api/v1/Data/Movies` and `Movies/Filtered` routes retain the `status/message/data` array envelope and add a separate `pagination` object containing page, limit, totalCount and totalPages (count after scope/filters but before paging). Empty/out-of-range pages return an empty array and the filtered total. Counts and page reads are sequential on the request context; concurrent changes may affect consistency across requests. Order is deterministic with ID as final tie-breaker. Scope defaults to Active (undeleted and active); Inactive, Deleted and All support administration. Language uses exact case-insensitive code matching; genres match complete CSV tokens (OR within a filter, AND across filters). Text matching uses SQLite's existing ASCII-oriented case conversion; full Unicode case folding is not claimed. Movies expose internal ID separately from external movieId, lifecycle fields, long title and URL. `GET /api/v1/Data/Movies/{id}` resolves the internal ID and returns the movie with its visible torrents; non-Active administrative scopes include all child states. Invalid ID/scope returns 400 and missing/out-of-scope movie returns 404. Audit dates use ISO round-trip string format; legacy unspecified timestamps are not relabeled UTC. Cancellation passes from HTTP to EF read queries. AutoMapper remains the mapping mechanism. CI run 53189900536 passed all 63 tests (60 warnings, zero errors, zero skipped).

## Movie writes — task 2.2 (verified)

`POST /api/v1/Data/Movies` creates a movie (201 and detail Location); `PUT /api/v1/Data/Movies/{id}` replaces editable metadata (200; 404 missing; 409 deleted). Both use shared validation, explicit field assignment, and cancellation-aware EF saves. Input includes external movieId, HTTP(S) URL, required title/English title/long title and IMDb code, release year 1900 to current year, rating 0–10, runtime 0–500, recognized language code and optional comma-separated recognized genres. Enforce existing column lengths, trim text and canonicalize language/genre values. No uniqueness checks or automatic merges; repeated business identifiers are permitted. Internal ID, timestamps, lifecycle and child relationships are server-managed. New rows start active with UTC creation/update timestamps; update preserves CreatedAt, activation, deletion and torrents and updates UpdatedAt. Deleted movies require restoration before editing; inactive undeleted movies may be edited. Local editing uses last-write-wins with no concurrency token yet. CI run 53190427407 passed all 68 tests (60 warnings, zero errors). Actual lifecycle transitions follow task 2.3.

## Movie lifecycle — task 2.3 (verified)

`PUT /api/v1/Data/Movies/{id}/activation` accepts a required boolean isActive; `DELETE /api/v1/Data/Movies/{id}` logically deletes the movie; `POST /api/v1/Data/Movies/{id}/restore` restores it. Return 200 with current parent metadata, 404 for missing, 400 for invalid input, 409 for activation while deleted. All transitions are idempotent; no-op calls do not change timestamps. Activation affects the parent only and is separate from deletion; the normal active detail view already excludes deleted/inactive children. The common lifecycle transition applies a single UTC timestamp, retains activation, cascades only to previously undeleted torrents, and restores only cascade-marked torrents. Independently deleted or unknown legacy-provenance records are not restored. The service owns an explicit SQLite transaction over one aggregate; all changes save together and roll back if persistence fails. Bulk operations can reuse the transition logic later. CI run 53190925550 passed all 72 tests (61 warnings, zero errors), including transactional failure rollback.

## Torrent metadata — task 2.4 (verified)

`/api/v1/Data/Torrents` provides GET list/detail, POST create, PUT metadata edit, PUT activation, DELETE soft-delete and POST restore. All IDs used in routes and the creation body movieId refer to internal database keys; no reparenting through edit. List uses the common paginated envelope with optional internal movieId, exact case-insensitive hash/quality/type filters, sort (Id, CreatedAt, Hash, Quality, Type, MovieId), order and scope. Active visibility requires active undeleted torrent and active undeleted parent; Inactive shows inactive undeleted torrents with an undeleted parent; Deleted and All are administrative scopes. Parent inactivity hides normal active reads but preserves child state. Creation/edit validate existing URL/hash/quality/type limits; URLs must be absolute HTTP(S) metadata links without credentials, and duplicate hashes remain permitted. Parent existence/deletion is checked inside a SQLite transaction for all writes; inactive undeleted parent is allowed, deleted parent blocks modifications/restoration, and a deleted child requires restoration before editing/activation. Independent deletion sets DeletedByMovie false and preserves activation. Movie cascade and child restoration reuse common lifecycle semantics. No file download or remote requests are added. CI run 53191481180 passed all 77 tests (61 warnings, zero errors).

## Bulk lifecycle — task 2.5 (verification pending)

`POST /api/v1/Data/Movies/Bulk` and `Torrents/Bulk` accept a required action (Activate, Deactivate, SoftDelete, Restore) and 1–100 explicit positive distinct internal IDs. No implicit selection of all matching records. Reuse common lifecycle transitions and one UTC timestamp within a single SQLite transaction. Domain conflict or missing ID rejects the entire batch with HTTP 409, committed=false and ordered outcomes (Conflict, NotFound, NotApplied, Unchanged); no partial changes. On successful commit return HTTP 200, committed=true, ordered Applied/Unchanged outcomes and changedCount. Repeated actions are idempotent; invalid request returns 400. Unexpected persistence failures roll back all changes and use the generic server error envelope. Movie cascade follows the same provenance rule; torrent operations are blocked while the parent is deleted. Restore is also supported for symmetry with individual operations. UI should confirm destructive bulk actions and submit only IDs selected by the user.

## 2. Target component architecture

```mermaid
flowchart TD
    UI[Angular UI] --> API[YifyApi]
    WF[Windows Forms] --> COMMON[YifyCommon shared services]
    API --> COMMON
    API --> JOB[Quartz scheduler / hosted jobs]
    JOB --> COMMON
    COMMON --> DATA[EF Core repositories / operation-scoped context]
    DATA --> DB[(Single SQLite database)]
    COMMON --> LOG[Configurable file logs]
```

- **YifyCommon:** domain/data models, validation shared by hosts where useful, metadata operations, configuration service, collection orchestration, external client abstraction, execution coordination/history, repositories and migrations. Keep core processing independent of WinForms and HTTP.
- **YifyApi:** versioned HTTP contracts, application orchestration, input validation, exception mapping and Quartz hosting/integration. Controllers should remain thin. Angular never connects directly to SQLite.
- **WinForms:** presentation, configuration, start/stop and progress; does not own business logic or an indefinitely lived DbContext.
- **Angular:** typed API client, reusable components, feature screens; independent build and deployment.
- **Tests:** isolated SQLite integration tests and unit tests, API and UI tests where appropriate. External calls are mocked or simulated.
- Prefer a modular monolith and the existing solution structure. Do not introduce CQRS, microservices or another database without a justified, approved decision.

## 3. Persistence and execution design

Keep internal primary keys and foreign keys distinct from external movie IDs and torrent hashes. The current four tables are retained via migrations; propose settings, job execution/checkpoint and lock/coordination storage as needed during schema design (not an approved physical schema). Keep movie/torrent metadata soft-deletable; movie deletion propagates to children transactionally. Prevent inadvertent hard deletion. Keep deletion distinct from activation and restore only cascade-deleted children, as defined in the schema preparation checkpoint.

Use short-lived EF Core contexts for independent units of work, read-only no-tracking queries where appropriate, async/cancellation-aware operations and clear commit/rollback boundaries. Preserve all committed records if stopped or failed. Do not share a DbContext across threads. A single DB path must be resolved by both hosts; database initialization and migrations have one deliberate owner, avoiding concurrent migration execution. Back up data before applying migration; test upgrading a copy, not a live DB. Reassess indexes from query plans.

Duplicate review is a separate read/query and manual soft-delete workflow. Collection must not automatically deduplicate, merge or reject repeated business identifiers. Review candidate criteria with the user; do not make business identifiers unique prematurely.

## 4. Job and configuration architecture

Quartz triggers recurring and one-time runs through common execution services. WinForms invokes the same service independently. At execution start, snapshot validated settings; edits apply to subsequent runs. Define one process-safe exclusive execution ownership strategy and recover leases/locks on stale owners. Quartz-only locking is not sufficient to coordinate with standalone WinForms. Define state transitions, pause/resume behavior, cancellation boundaries, checkpoint schema and shutdown/recovery in the corresponding tasks. A failed external request stops the run without automatic retry; commit/history reflect actual outcome. Cancellation retains previously committed records.

Configuration must separate bootstrap settings (e.g. database path used to find SQLite) from settings stored in SQLite. Avoid secrets in the repository. Use consistent Serilog file configuration, with no console sink, configurable rolling/retention and distinct run-history rows. Bypass of outbound certificate validation must be configurable and explicitly enabled; document its risk and safe default proposal. Prefer platform-managed TLS protocols. Only local API exposure is in scope; review binding and Angular CORS, and require a fresh security decision before network exposure.

## 5. API and frontend contracts

Preserve existing routes until compatibility/migration is agreed; fix query correctness first. Use typed responses and stable, bounded pagination with total count. Prefer explicit projection/mapping, consistent validation and meaningful HTTP status codes. Use standard timestamps on the wire. Define write DTOs and state transitions before exposing mutations. Bulk actions, exports, duplicate review, configuration, execution state and jobs get independently testable API slices.

UI scaffolding remains in YifyFileDownloaderUI. Implement layout/routing, a typed API client, shared search/dropdown controls, accessible interactions and error/loading/empty states. Build data management then job/settings screens against agreed contracts. Do not move Angular into the backend repository.

## 6. Upgrade and baseline verification

Align .NET 10, EF Core and tooling after validating compatibility, including API versioning, Swagger/OpenAPI and AutoMapper licensing/compatibility. Audit dependencies before removals (SQL Server provider may be redundant). Determine Angular target compatible with Node/TypeScript/tooling. Do not claim current versions or vulnerability status until verified. Run build/tests before and after refactors where the environment permits; explicitly note Windows-only validation gaps.

See [REQUIREMENTS.md](REQUIREMENTS.md) and [ROADMAP.md](ROADMAP.md).


### Metadata exports (task 2.6)

POST /api/v1/Data/Movies/Export and /api/v1/Data/Torrents/Export accept JSON format (Csv, Xml, Json), scope (default Active), optional distinct positive internal IDs (1–1000 when supplied), and the same filters and ordering as the corresponding list APIs. Movie criteria are nested in filter; torrent criteria are top-level. Omitting IDs exports all matching records without pagination; supplied IDs intersect scope/filters and every selected record must be present, otherwise HTTP 409 and no file. A single bounded read takes at most 10001 rows, returning HTTP 400 instead of truncating above 10000. Separate flat movie/torrent datasets expose exactly the corresponding list DTO fields, not nested children or binary data. Sort semantics match lists; empty results produce valid empty datasets. Download filenames are movies- or torrents- followed by UTC yyyyMMddTHHmmssZ and the extension. UTF-8 JSON preserves types and nulls; XML uses a resource root with record elements and null="true" for nulls; unrepresentable XML characters return 422 rather than corrupting data. CSV uses fixed camel-case headers, quoted cells, escaped quotes and CRLF; null and empty values are both empty cells, and formula-like text is prefixed with an apostrophe for spreadsheet safety. JSON is the lossless choice for text values. Output is buffered in memory within the row cap (not a full DB backup); no files are written to the host. 
