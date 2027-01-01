# YifyFileDownloader — Development roadmap

Updated: 2027-01-02. Work one task at a time. The numbering order is the preferred implementation order; only the current sequential task is in scope. The initial branch setup was deliberately completed ahead of documentation. Check off a task when its acceptance conditions are met; record tests and known limitations, and continue autonomously unless material user input is required.

## Phase 1 — Foundations

- [x] 1.1 Static technical review of backend develop and frontend main (runtime/build/database not tested).
- [x] 1.2 Create requirements, architecture, roadmap and repository instructions; commit docs to feature in both repositories. (Status is effective once the docs commits are verified.)
- [x] 1.3 Establish three branches per repository; feature based on develop (UI develop created from main).
- [x] 1.4 Upgrade backend to .NET 10 LTS and align EF Core, tooling and compatible infrastructure dependencies, including AutoMapper 17.0.0 with user-provided Community license (source changes and Windows CI restore/build/tests verified; local SDK and actual license validation still unavailable).
- [x] 1.5 Establish automated test baseline (unit, SQLite integration and API smoke tests implemented; local .NET SDK unavailable; automated build/test workflow configured, Windows CI run 53185907357 passed after aligning Newtonsoft.Json 13.0.4: 20 passed, 3 intentionally skipped, 67 build warnings, 0 errors).
- [x] 1.6 Refactor repositories/services and context/transaction lifetimes; address query defects without changing agreed behavior. Windows CI run 53186489962 passed: 27 passed, 2 intentionally skipped, 63 warnings, 0 errors; interactive WinForms verification remains for phase 5. Mapping correctness remains in task 2.1.
- [x] 1.7 Finalize existing metadata schema, identities, audit fields, logical deletion semantics and indexes. CI run 53187759943 passed (31 passed, 2 skipped, 63 warnings, 0 errors). Dedicated settings/job/lock storage is deferred to the relevant contract tasks rather than speculative schema; no unique business identifiers.
- [x] 1.8 Implement and test EF Core migrations on a copy; preserve data and rollback/backup guidance (CI 53188577298 passed, including both migration tests: 33 passed, 2 skipped, 63 warnings, 0 errors).
- [x] 1.9 Standardize infrastructure/configuration bootstrap and API contracts, errors, local exposure, validation and date/pagination handling (CI 53189202995 passed: 53 passed, 1 intentionally skipped, 62 warnings, 0 errors).

## Phase 2 — Data APIs

- [x] 2.1 Movie retrieval, detail, filtering, sorting and stable pagination with count (CI 53189900536 passed all 63 tests, zero skipped, 60 warnings, zero errors).
- [x] 2.2 Movie creation and modification (CI 53190427407 passed all 68 tests; 60 warnings, 0 errors).
- [x] 2.3 Movie activation/deactivation, soft deletion with child handling and restoration (CI 53190925550 passed all 72 tests, 61 warnings, 0 errors).
- [x] 2.4 Torrent metadata retrieval, create/update, activation/deactivation, soft deletion and restoration (CI 53191481180 passed all 77 tests, 61 warnings, 0 errors).
- [x] 2.5 Bulk operations and outcome contract (CI 53192275886 passed all 82 tests; 61 warnings, 0 errors).
- [x] 2.6 CSV/XML/JSON exports (CI 53193133714 passed all 86 tests; 61 warnings, 0 errors).
- [x] 2.7 Duplicate review APIs (manual review and soft deletion; not automatic collection-time deduplication; CI 53193889843 passed all 92 tests, 61 warnings, 0 errors).

## Phase 3 — Shared services and configuration

- [x] 3.1 Shared settings persistence, validation and per-execution snapshots (CI 53194852567 passed all 102 tests; 62 warnings, 0 errors, including migration and concurrent edits).
- [x] 3.2 Configuration management APIs (CI 53195468570 passed all 105 tests; 62 warnings, 0 errors).
- [x] 3.3 Configurable file-only Serilog logging; retention and paths (CI 53196265271 passed all 108 tests; 62 warnings, 0 errors).
- [x] 3.4 Extract collection orchestration and external client from WinForms; configurable certificate validation, no automatic retry upon external API failure (CI 53197329145 passed all 118 tests; 42 warnings, 0 errors).
- [x] 3.5 Establish external metadata mapping and execution boundary rules; preserve duplicates for manual review and never silently truncate data (CI 53198139200 passed all 123 tests; 42 warnings, 0 errors).
- [x] 3.6 Cross-process execution lock shared by WinForms and Quartz (CI 53198837202 passed all 127 tests; 42 warnings, 0 errors, including Windows child-process crash recovery).
- [ ] 3.7 Cancellation and checkpoint management; define pause/resume and recovery semantics.

## Phase 4 — Background jobs

- [ ] 4.1 Quartz integration and lifecycle/persistence decisions.
- [ ] 4.2 Recurring collection job and scheduling configuration.
- [ ] 4.3 One-time job with custom criteria.
- [ ] 4.4 Job start/stop/pause/resume APIs.
- [ ] 4.5 Current job status and basic execution history APIs.
- [ ] 4.6 Raw API response cleanup job.
- [ ] 4.7 SQLite maintenance.

## Phase 5 — Windows Forms

- [ ] 5.1 Integrate common processing services and progress/cancellation.
- [ ] 5.2 Configuration screen.
- [ ] 5.3 Integrate shared configurable file logging.
- [ ] 5.4 Validate standalone functionality.
- [ ] 5.5 Verify cross-process concurrency protection.

## Phase 6 — Angular UI (separate repository)

- [ ] 6.1 Framework/toolchain upgrade and project baseline.
- [ ] 6.2 Component library selection; document compatible choice under delegated feature-branch authority.
- [ ] 6.3 Application layout, navigation and themes.
- [ ] 6.4 Reusable components including searchable dropdowns.
- [ ] 6.5 Typed API integration, errors, loading and empty states.
- [ ] 6.6 Movie management screens.
- [ ] 6.7 Torrent metadata management screens.
- [ ] 6.8 Bulk operations and exports.
- [ ] 6.9 Background job dashboard and controls.
- [ ] 6.10 One-time job criteria/configuration screen.
- [ ] 6.11 Application and logging settings.
- [ ] 6.12 Execution history.
- [ ] 6.13 Manual duplicate review and soft deletion screens.

## Phase 7 — Release preparation

- [ ] 7.1 End-to-end integration and regression tests (including WinForms on Windows).
- [ ] 7.2 Security review including dependency checks, loopback configuration and explicit TLS bypass setting.
- [ ] 7.3 Performance/SQLite optimization and execution coordination testing.
- [ ] 7.4 Final documentation and setup/upgrade/backup instructions; create/update root README.md for both repositories after implementation, and update or link the existing nested backend README as appropriate.
- [ ] 7.5 Release readiness summary; user reviews and manually merges. No assistant merges.

## Progress and task checklist

Current task: **3.7 — Cancellation and durable execution checkpoints**. Task 3.6 verified in [CI 53198837202](https://github.com/ariasher/YifyFileDownloader/actions/runs/53198837202) (127 passed). Task 3.7 source/migration/tests pending CI: durable execution record with immutable settings, atomic page counters/next-page checkpoint, cooperative pause/resume/stop, exclusive lock through finalization and explicit interrupted-run recovery.

For each task:
1. Read current feature HEAD and applicable instructions; review scope and resolve and document in-scope design decisions; request only necessary missing external inputs.
2. Implement a minimal, coherent change plus relevant automated tests.
3. Run available checks and inspect the diff. If a check is unavailable, disclose it; never mark it passed.
4. Update requirements/architecture only if agreed, and update roadmap state.
5. Commit only to feature; report repository, commit, changed files, tests, risks and next task. Advance to the next task unless material user input or verification is blocking progress.

See [REQUIREMENTS.md](REQUIREMENTS.md), [ARCHITECTURE.md](ARCHITECTURE.md), [AGENTS.md](AGENTS.md).
