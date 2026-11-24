# Automatic Book Schema Upgrades Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Automatically upgrade recognized older Gamebook databases when opened in either the reader or editor, without silently risking the only copy of a book.

**Architecture:** Add one shared infrastructure preparation operation for an existing book: classify it read-only, back up a supported older database, apply its pending EF Core migrations, and validate the resulting database for the requesting consumer before activation. Keep session switching and UI-specific error presentation in their current layers. Reuse this operation for existing default books at startup; preserve the separate new-database creation and reader sample-seeding paths.

**Tech Stack:** .NET 10, EF Core/SQLite, `Microsoft.Data.Sqlite`, Avalonia, xUnit v3, FluentAssertions.

---

## Design and scope

**Assumptions:** Both applications upgrade automatically without a confirmation dialog. Before the first write, create a durable, collision-safe backup alongside the database; retain it after success or failure, and report its path on failure. Current-schema books do not get a backup. A failure to create a backup stops the upgrade. These defaults are deliberately conservative because opening a book now changes its file.

**Approaches considered:** (1) **Recommended:** validate known history, create a SQLite-aware backup, then migrate in place; preserves existing path and leverages EF migrations. (2) Migrate a copy and replace the original: attractive isolation, but safe atomic replacement and concurrent SQLite users/WAL require substantially more coordination. (3) Run `MigrateAsync` immediately: simplest, but unsafe for unrelated, unrecognized, newer or partially corrupted databases and offers no recovery copy.

**Eligibility:** Only an existing SQLite file with a nonempty `__EFMigrationsHistory` whose migration IDs form an exact, ordered, gap-free prefix of this application's known migrations is eligible. A missing history, unknown/newer ID, out-of-order or gapped history, unreadable file, or unrecognized historical schema is rejected without writes. Do not initialize a blank or unrelated existing SQLite database as a book. For historical schemas, validate the actual schema against an independently generated expected schema for the last applied known migration, not merely its claimed history; use EF-generated test fixtures/schema fingerprints and validate relevant tables, columns, keys, constraints, indexes and triggers, while permitting explicitly documented benign SQLite metadata. Current-schema validation retains its existing schema and reader-data checks. Investigate existing historical differences before deciding the exact fingerprint representation.

**Concurrency and backup:** Use SQLite's online backup API on a read/write-existing connection, not `File.Copy`, so committed WAL content is included. Reserve a unique backup filename without overwriting anything, and verify a usable completed backup before migration. Coordinate snapshot and migration against other writers: fail safely if exclusive ownership cannot be established; do not assume the online backup alone prevents another writer changing the source between snapshot and migration. Decide the concrete SQLite/EF locking protocol by proving it with concurrent-connection tests; do not use a wrapper transaction if EF's migrations or SQLite rebuild operations cannot run within it. If no reliable protocol exists, stop and surface the limitation rather than claim safe concurrent upgrades.

**Failure semantics:** Never automatically overwrite the original with a backup after a failure: EF/SQLite migrations may have partially committed, another process may hold the file, and restoring a live SQLite database can destroy work. Stop activation, keep the backup, report the original path, backup path and actionable error. If a failure happens before migration begins, the original must remain unchanged. Preserve cancellation; once a migration has started, surface cancellation with the backup path and do not claim the original is unchanged. For migration failure, distinguish a retained backup from a fully restored original.

**Session semantics:** On a switch failure, leave the current reader/editor session, its window and unsaved editor work intact. Respect the existing editor unsaved-work confirmation before any destination write; selecting the currently open book must not upgrade a file actively used by the same session. Successful preparation and validation must finish before promoting a new session. Never seed sample data into a user-selected book.

## Chunk 1: Inventory and characterization

### Task 1: Capture existing open and startup behavior

**Read:** `src\Gamebook.Infrastructure\Persistence\GamebookDatabaseValidator.cs`, its sibling partials and result/error types; `DatabaseInitializer.cs`; `GamebookDatabaseCreator.cs`; `src\Gamebook.Desktop\ReaderDatabaseSelectionWorkflow.cs`, `DesktopComposition.cs`; `src\Gamebook.Editor\EditorDatabaseSelectionWorkflow.cs`, `EditorComposition.cs`; `src\Gamebook.Application\SessionRootSwitchCoordinator.cs`; relevant workflow callers.

**Tests:** `src\tests\Gamebook.Infrastructure.Tests\Persistence\GamebookDatabaseValidatorTests.cs`, `src\tests\Gamebook.Desktop.Tests\DatabaseSelectionWorkflowTests.cs`, `src\tests\Gamebook.Infrastructure.Tests\SqliteTestDatabase.cs`.

- [x] Trace startup, opening and switching for both applications, including the order of draft confirmation, validation, candidate initialization, old-root disposal and promotion. Identify same-file behavior and the startup path for missing versus existing default databases.
- [x] Run baseline tests:

```powershell
dotnet test src\tests\Gamebook.Infrastructure.Tests --filter "FullyQualifiedName~GamebookDatabaseValidatorTests" --nologo
dotnet test src\tests\Gamebook.Desktop.Tests --filter "FullyQualifiedName~DatabaseSelectionWorkflowTests" --nologo
```

Expected: selected existing tests pass. Record baseline failures and do not attribute them to the feature.
- [x] Inspect each migration in `src\Gamebook.Infrastructure\Persistence\Migrations\` and establish which earlier prefixes can be generated and validated reliably. Verify existing use of SQLite connection modes, lock timeout and startup seeding. Do not treat migration history alone as proof that a database is valid.

## Chunk 2: Safe preparation in infrastructure

### Task 2: Classify supported historical databases without writes

**Modify:** `src\Gamebook.Infrastructure\Persistence\GamebookDatabaseValidator.cs` and its result/error types as appropriate.
**Test:** `src\tests\Gamebook.Infrastructure.Tests\Persistence\GamebookDatabaseValidatorTests.cs`.

- [x] Add failing tests using actual EF migrations targeted to each supported older migration. Include a current valid book, every supported older prefix, unknown/newer migration ID, missing history, history with a gap, unrelated SQLite database, non-SQLite file, missing path and tampered historical schema. Snapshot source bytes or query schema/history before and after each rejected case; do not use the current schema fingerprint to validate an older schema.
- [x] Run the validator test filter above and confirm the new supported-older classification fails for the expected reason.
- [x] Implement a read-only classification that returns current, eligible older with applied/pending migration IDs, or the existing explicit invalid result. Compare applied IDs against the ordered local migration sequence as an exact prefix. Verify the schema appropriate to that prefix before reporting eligible; ensure the current validator and reader-specific data validation remain available after migration. Keep classification separate from mutation so unsafe inputs cannot trigger EF's database creation.
- [x] Rerun the filter; all cases must pass, with no writes to rejected or current databases.

### Task 3: Back up and upgrade a recognized old book

**Create:** `src\Gamebook.Infrastructure\Persistence\GamebookDatabaseUpgradeService.cs` and focused result/error types only if existing result types are insufficient.
**Test:** `src\tests\Gamebook.Infrastructure.Tests\Persistence\GamebookDatabaseUpgradeServiceTests.cs`.

- [x] Add failing tests: create books at each supported migration using EF's `IMigrator.MigrateAsync(targetMigration)`, insert representative entries/choices/start configuration and characters when supported, open through the service, and verify latest history, preserved data, and a readable pre-upgrade backup. Compare the backup's schema, history and data to the original before migration.
- [x] Add tests for a WAL-mode database with committed uncheckpointed content, backup filename collisions (never overwrite), backup creation failure/read-only directory, current book (no backup/no mutation), invalid or newer book (no backup/no mutation), and cancellation before migration. Include injected migration failure after backup and verify a usable backup remains and the returned error names both paths.
- [x] Add two-connection tests covering a competing writer before/during the snapshot-to-migration boundary and concurrent upgrade attempts. The result must either serialize safely or fail with a recoverable error; it must not activate a stale/partially upgraded candidate or lose committed data.
- [x] Run `dotnet test src\tests\Gamebook.Infrastructure.Tests --filter "FullyQualifiedName~GamebookDatabaseUpgradeServiceTests" --nologo`; confirm the new behavior is absent before implementation.
- [x] Implement the service using the classifier, SQLite backup API, a proven locking/coordination strategy, and EF's `MigrateAsync`. Run the full current-schema and consumer validation after migration. Ensure new/unknown migration IDs introduced between classification and migration are rejected, and dispose all connections/locks on every path. Make backup path and migration/validation failure available to the caller. Never delete or overwrite an existing backup.
- [x] Rerun the focused test class. Inspect the migration history and source/backup separately after failure; do not infer atomic rollback from a thrown exception.

## Chunk 3: Integrate reader and editor

### Task 4: Prepare selected books before session activation

**Modify:** `src\Gamebook.Desktop\ReaderDatabaseSelectionWorkflow.cs`, `src\Gamebook.Editor\EditorDatabaseSelectionWorkflow.cs`, their composition/consumer call sites and DI registration.
**Test:** `src\tests\Gamebook.Desktop.Tests\DatabaseSelectionWorkflowTests.cs` and existing session-switch/editor workflow tests.

- [x] Write failing tests for both apps: selecting a valid old book performs backup and upgrade before activating it; the reader checks readable data after migration; failure, cancellation, a newer schema and backup failure do not promote the candidate or destroy the active session. In the editor, rejected unsaved-changes confirmation performs no destination writes, and successful acceptance preserves existing save/discard behavior. Cover selecting the already-open path and error presentation with backup path.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests --filter "FullyQualifiedName~DatabaseSelectionWorkflowTests" --nologo`; verify expected failures.
- [x] Replace the existing validate-only step with shared prepare-and-validate at the correct point in each workflow. Preserve file picker cancellation, error mapping, cancellation and window/session lifetimes. Do not route a selected database through the sample seeder or database creator.
- [x] Rerun the workflow tests and relevant existing editor unsaved-changes/session-switch tests. Include a real SQLite integration test through each application workflow, not only injected mocks.

### Task 5: Cover default startup without changing creation or seeding

**Modify:** `src\Gamebook.Desktop\DesktopComposition.cs`, `src\Gamebook.Editor\EditorComposition.cs`, and startup coordinators as required.
**Test:** existing `src\tests\Gamebook.Desktop.Tests\DesktopStartupCompositionTests.cs`, editor startup tests and infrastructure tests.

- [x] Write failing tests showing an **existing older** default database uses the same backup/upgrade path, and a failure displays a startup error without seeding or silently replacing the database.
- [x] Add/retain cases for a **missing** default database: reader creation and sample seed behavior and editor creation behavior remain unchanged; an existing current database does not produce a backup. Verify no seeder is run for a selected/opened user book.
- [x] Replace direct migration of existing defaults with the shared preparation operation; only the explicitly new-database path may initialize an absent database. Preserve startup failure and cleanup behavior.
- [x] Run startup, selection and infrastructure upgrade tests together and verify the pre-existing startup and switch tests remain green.

## Chunk 4: Documentation and final verification

### Task 6: Explain upgrades and recovery

**Modify:** `README.md`; update `.github\copilot-instructions.md` only if its database-opening guidance would otherwise be misleading.

- [x] Document automatic upgrades in both apps, the backup location/naming and retention, what happens when an upgrade fails, and that newer/unrecognized/foreign databases are rejected. Give recovery instructions that require closing both apps before manually restoring a backup; do not promise downgrade compatibility or transparent restoration.
- [x] Run:

```powershell
dotnet build Gamebook.slnx --nologo
dotnet test Gamebook.slnx --nologo
```

Expected: build succeeds and all tests pass. Record SDK version and existing warnings separately. If only a preview SDK is available, state that .NET 10 SDK validation remains outstanding.
- [x] Manually exercise an old book in both apps, confirming backup content, successful open, preserved data and error presentation for an unwritable backup destination. Open a current book and a newer-schema book. Record actual results; do not claim manual coverage if the GUI cannot be exercised.
- [x] Review the final diff for unrelated work. Do not commit existing user changes; create commits only if explicitly requested.

## Verification record

- Generated each of the three historical schemas with its actual EF migration target. The classifier suite passed 47 cases, including rejected histories and altered schemas.
- Tested exclusive ownership in rollback-journal and WAL modes. A competing writer could write again after the owning connection closed. The backup contained a committed entry present only in the WAL.
- All 27 upgrade-service tests passed after the backup publication fixes. Tests covered existing backup names and sidecars, a Windows rename blocked by an open handle, cancellation, and failure after a committed migration write. Compiled-code inspection confirmed a write-through move without replacement. Physical power loss was outside the test coverage.
- Both apps passed their native Windows Open checks on disposable books. The historical book opened with its prose and choice intact. The current book opened without a backup. A newer book and a historical book in a folder denying backup creation each showed an error and left the current window and passage open. Independent SQLite checks confirmed that each recovery copy retained the historical schema and story, and that both rejected files matched their original bytes. All 20 UI checkpoints passed. Peak process memory was 194 MB for the reader and 199 MB for the editor.
- The native runs preceded one final file-identity change for Windows directories that allow case-sensitive names. A focused test verified that alternate spellings go through physical file identification. The full suite included this change.
- On 2026-11-24, `dotnet build Gamebook.slnx --no-restore` succeeded. The analyzer build reported 16 existing warnings and zero errors. The installed SDK was `11.0.100-rc.3.26522.148`. The apps and tests targeted .NET 10 and ran on the .NET 10 runtime. Validation using the .NET 10 SDK remains outstanding.
- `pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1 -Target Gamebook.slnx` passed all 690 tests with zero skips under the 180-second and 512 MB per-process limits. The totals were 74 domain, 60 application, 147 infrastructure and 409 desktop tests.
