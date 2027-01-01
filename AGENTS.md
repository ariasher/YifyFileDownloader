# Repository development instructions

Applies to the entire YifyFileDownloader backend repository. This is the canonical shared project documentation home. The Angular repository has its own AGENTS.md pointing here.

## Before work

- Read REQUIREMENTS.md, ARCHITECTURE.md and ROADMAP.md from the current feature branch. Use them as the scope baseline; user-approved new decisions supersede older text and should be recorded.
- Work autonomously through the roadmap, one task at a time, in the agreed order. The user delegated design and implementation choices exclusively on feature on 2027-01-02; choose reasonable defaults for in-scope decisions and record them. Ask only for missing external inputs/access or changes that exceed the agreed scope. Do not speculate on later tasks.
- Check repository/branch state and relevant existing code before edits. Preserve unrelated changes and existing public contracts unless an approved task changes them.

## Branch and commit policy

- Exactly three intended branches for each repo: master (backend) or main (UI) is release; develop is integration; feature is the working branch derived from develop.
- Write and commit only to feature. Never commit to, force-push, alter history on, or merge into develop/master/main. User manually reviews and merges feature to develop and develop to release. Do not create additional branches or PRs unless explicitly requested.
- Make focused descriptive commits; verify the target branch and current HEAD before write. Never overwrite unexpected concurrent changes. Keep source, test and documentation changes relevant to the approved task.
- The frontend repo is separate: ariasher/YifyFileDownloaderUI. Do not put Angular source in this repository.

## Engineering rules

- Keep existing project boundaries: YifyCommon, YifyApi, YifyFileDownloader (WinForms), YifyTests. Use dependency injection and shared business logic; avoid redundant logic in controllers/forms and unnecessary abstractions/frameworks.
- One SQLite DB shared by both hosts. Use short-lived EF contexts per operation/job, async and cancellation where appropriate, no-tracking reads as appropriate and explicit transaction ownership. Never reuse a DbContext concurrently.
- Never automatically deduplicate or merge metadata during collection. Duplicate candidate discovery is for manual review; use soft deletion of selected records. Do not add unique constraints to business identifiers that are allowed to repeat.
- Soft delete movie/torrent records, cascade logical movie deletion to associated torrents, and apply the agreed restoration policy. Preserve prior committed records on stop/failure. Failed external API requests terminate executions; no automatic retry.
- Configuration changes take effect next execution. File-based logs only; no console logging. Configurable TLS certificate validation bypass is an accepted local-use option, not a hardcoded unconditional bypass. Do not expose unauthenticated local APIs to the network. Avoid legacy TLS overrides.
- Do not commit live databases, logs, secrets, machine-specific configuration, IDE outputs or build artifacts. Never reset or overwrite the user's DB. Test schema migration on isolated copies before production use.
- Prefer clear, readable C#; use consistent naming, typed contracts, validated requests, deterministic pagination, UTC timestamps, and structured logging; avoid silent truncation and blanket exception swallowing.

## Verification and handoff

- Add/update tests with each relevant feature. Use isolated SQLite fixtures and mocked/simulated external responses, not live user data or live external calls.
- Run restore/build/tests when supported. Windows Forms runtime verification requires a suitable Windows environment; do not report a test as passed if it did not run. Report exact blockers.
- Review staged diff (or equivalent change set), test outcomes, known limitations, and verify the commit on feature.
- Update ROADMAP.md for completed tasks; revise REQUIREMENTS.md/ARCHITECTURE.md when approved decisions change the baseline. Keep shared documents in this repository and avoid duplicate authoritative copies.
- At each checkpoint, record what changed, commit links, tests run and results/not run, unresolved decisions and next single task. Continue autonomously unless blocked on necessary external input or access; never merge on the user's behalf.
