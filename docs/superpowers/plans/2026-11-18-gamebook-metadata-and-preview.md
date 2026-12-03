# Gamebook Metadata and Preview Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Store editable book metadata in each database and let readers and authors inspect it before opening a selected book.

**Architecture:** Add a single metadata record via an EF Core migration, with authoring operations in Application and SQLite implementation in Infrastructure. Keep the actual database schema version derived from EF migration history, not an independently editable metadata field. Read preview data through a separate read-only, non-migrating service; keep the existing Avalonia file picker and present an application-owned preview after file selection and before opening.

**Tech Stack:** .NET 10, EF Core/SQLite, Avalonia 12, xUnit v3, FluentAssertions, Avalonia.Headless.

---

## Design and assumptions

**Fields:** Start with optional title, author, revision and description. Title, author and description are plain text; revision is an author-managed short text label such as `1`, `1.2` or `draft-3`. It does not increment automatically. Empty fields display as “Not specified”; never invent an author or version. Do not introduce dates, IDs, images or automatic revision counters without a concrete use case.

**Schema version:** Display the latest applied known EF migration identifier as the database schema version; if history is missing, malformed, newer, or not a recognized prefix, show an appropriate unknown/incompatible status. This is diagnostic information, not the book revision. Do not add a separately writable schema-version column or use metadata to determine migration eligibility.

**Native file dialog:** `AvaloniaDatabaseFilePicker` currently calls `IStorageProvider.OpenFilePickerAsync` and receives the selected file only after the dialog closes. Avalonia's documented storage-provider API does not expose a selection-change callback or custom preview pane. Windows' native `IFileDialogCustomize` offers platform-specific controls, but that is not an Avalonia cross-platform preview API; it would need interop, lifecycle/accessibility work and verification. Sources: [Avalonia storage provider](https://docs.avaloniaui.net/docs/services/storage/storage-provider), [Windows common item dialog](https://learn.microsoft.com/en-us/windows/win32/shell/common-file-dialog).

**Alternatives:** (1) Recommended: keep the familiar native file dialog, then show an in-app metadata preview with Open and Cancel; portable and read-only, but not live while browsing. (2) Replace it with a custom browser to preview as selection changes; live preview but considerably more filesystem and accessibility behavior to own. (3) Implement a Windows-specific native customization; potentially closer to the request but requires a separate Windows interop feasibility spike, and other platforms still need a fallback. Do not claim a native embedded preview unless it is actually proven on the supported Avalonia version.

**Interaction:** After selecting a local file, preview its metadata and schema status in both reader and editor. Open continues through the normal upgrade, validation and activation workflow; Cancel returns to the current session without modifying the selected database. Preview failures must never bypass normal validation: show a clear unavailable/error message and disable Open for an unreadable or incompatible file; an older recognized book without metadata displays unspecified fields and can proceed to the upgrade flow. An editor's existing unsaved-changes guard must still run before changing or upgrading a candidate.

**Safety:** Preview is advisory and must not create, migrate, seed, modify or repair a file. Open SQLite in read-only/no-create mode; handle WAL and lock errors without silently ignoring committed data. A file can change after preview: reclassify and validate it on Open; never treat a stale preview as authorization to upgrade. Handle cancellation, large/malformed values, inaccessible/non-SQLite files, and unknown/newer schemas without crashing or leaving the user without the existing session.

**Dependency:** Coordinate with `docs\superpowers\plans\2026-11-18-automatic-book-schema-upgrades.md`. Implement the shared migration/backup open path first or integrate these changes as a dependent slice. Updating schema expectations and historical fingerprints is mandatory: a metadata migration must not cause valid older books to be rejected, and creating a book must use the latest migration. Preview never triggers an upgrade.

Register `BOOK_METADATA` with the first metadata UI. Use the process snapshot for editor actions and the post-selection preview in both apps. When disabled, opening a book follows the existing workflow. Verify required validation, backups and migrations in both flag states. [Feature flag guidance](../../../README.md#feature-flags)

## Chunk 1: Schema and metadata operations

### Task 1: Characterize existing configuration and migration paths

**Read:** `src\Gamebook.Infrastructure\Persistence\Entities\GamebookConfigurationEntity.cs`, `Configuration\GamebookConfigurationEntityConfiguration.cs`, `GamebookDbContext.cs`, `GamebookDatabaseCreator.cs`, `SampleDataSeeder.cs`, validator partials and migrations; `src\Gamebook.Application\Authoring\IGamebookStore.cs` and `EditorAuthoringService.cs`.

- [ ] Trace singleton configuration creation, start-entry updates, migrations and validation, and determine whether an additive singleton metadata table is preferable to expanding the existing configuration. Prefer a separate singleton table so metadata editing cannot overwrite start-entry configuration; verify against existing code and migration constraints.
- [ ] Run baseline tests for `GamebookDatabaseCreatorTests`, `GamebookDatabaseValidatorTests` and `EfGamebookStoreTests`; record existing failures and SDK version.
- [ ] Establish reasonable bounded field lengths using existing domain and editor conventions; enforce the same limits in domain/application and database configuration. Choose and document exact limits before coding, with no silent truncation.

### Task 2: Define metadata and persist it

**Create:** `src\Gamebook.Domain\GamebookMetadata.cs`, infrastructure metadata entity/configuration and a migration in `src\Gamebook.Infrastructure\Persistence\Migrations\`; relevant tests in the existing Domain, Application and Infrastructure test projects.
**Modify:** `src\Gamebook.Infrastructure\Persistence\GamebookDbContext.cs`, `src\Gamebook.Application\Authoring\IGamebookStore.cs`, `EditorAuthoringService.cs`, `src\Gamebook.Infrastructure\Persistence\EfGamebookStore.cs`, database creator/seeder where necessary, and both test fake stores.

- [ ] Write failing tests for optional Unicode fields, empty-to-unspecified behavior, length rejection, round-trip edits, creating a new book with empty metadata, preserving existing start-entry configuration, and saving metadata without modifying entries or revision implicitly.
- [ ] Run targeted new tests; verify the missing metadata behavior fails.
- [ ] Add a validated metadata value object and explicit load/save contracts following existing `Result<T, EditorError>` patterns. Save all fields atomically; preserve current start entry and other data. Reject invalid values with actionable errors, rather than silently truncating.
- [ ] Add a singleton metadata table with bounded nullable text columns and an EF migration. Use the existing singleton conventions. Generate the migration and inspect `Up`, `Down`, designer and snapshot:

```powershell
dotnet ef migrations add AddGamebookMetadata --project .\src\Gamebook.Infrastructure\Gamebook.Infrastructure.csproj --startup-project .\src\Gamebook.Desktop\Gamebook.Desktop.csproj --output-dir Persistence\Migrations
```

- [ ] Test upgrading a real earlier migration with representative entries, characters and configured start entry; metadata is unspecified and all existing data remains unchanged. Update current schema validation and historical upgrade fingerprints. Verify new-book creation and sample seeding do not invent author metadata.
- [ ] Run focused Domain, Application and Infrastructure tests; existing store fakes and callers must still compile.

## Chunk 2: Authoring UI

### Task 3: Edit book metadata in the editor

**Modify:** `src\Gamebook.Editor\MainWindow.axaml`, its view model and composition; create a focused metadata editor view/view model under `src\Gamebook.Editor\Views\` and `ViewModels\` if consistent with current structure.
**Tests:** `src\tests\Gamebook.Desktop.Tests\Editor\` existing view-model and Avalonia.Headless patterns.

- [ ] Write failing tests for loading, editing, validation, explicit save, reload, database failure, busy state, and save/discard/cancel when unsaved metadata exists. Verify switching books never carries one book's fields into another.
- [ ] Run targeted tests to verify red, then implement an accessible Book Properties view reachable from the editor, showing title, author, revision and description. Use the shared view-model base if applicable. Integrate with the existing draft-confirmation and operation-lifetime mechanisms; do not introduce a competing unsaved-changes authority.
- [ ] Run focused editor tests plus existing session-switch and unsaved-workflow tests. A failed save must retain the user's draft and expose an actionable error.

## Chunk 3: Read-only preview and opening

### Task 4: Read metadata and schema status without mutation

**Create:** an infrastructure read-only preview service under `src\Gamebook.Infrastructure\Persistence\`, with narrowly scoped result types.
**Test:** `src\tests\Gamebook.Infrastructure.Tests\Persistence\` using real SQLite fixtures.

- [ ] Write failing tests for current, older-without-metadata and newer schemas; missing or malformed history; missing metadata table or row; null and oversized/corrupt values; non-SQLite and nonexistent paths; lock/access errors; and cancellation. Verify this service neither invokes migrations/seeding nor creates a missing database.
- [ ] Exercise WAL-backed files with committed, uncheckpointed metadata and a concurrent writer. Read a consistent SQLite snapshot or return a clear unavailable result; do not use immutable mode or copy only the main file in a way that ignores WAL. Confirm no writes to the database/history and no creation of a new database; note any SQLite sidecar behavior explicitly.
- [ ] Implement a `Mode=ReadOnly` SQLite query path with no EF initialization. Read only the fields supported by a recognized schema, obtain schema status from migration history, and expose text as data rather than markup. Bound data read/display and return explicit unavailable/incompatible results. Reader/editor opening must perform fresh upgrade and validation after the preview.
- [ ] Run the focused Infrastructure preview tests and existing schema validation tests.

### Task 5: Show the selected book's metadata before opening

**Modify:** `src\Gamebook.Desktop\ReaderDatabaseSelectionWorkflow.cs`, `src\Gamebook.Editor\EditorDatabaseSelectionWorkflow.cs`, relevant composition and existing dialog abstractions.
**Create:** shared preview dialog/view model in `src\Gamebook.UI\` following existing dialog patterns.
**Tests:** `src\tests\Gamebook.Desktop.Tests\DatabaseSelectionWorkflowTests.cs` and relevant headless dialog tests.

- [ ] Write failing tests for both apps: picker cancel has no effect; valid selected file shows title/author/revision/schema/description; missing metadata shows “Not specified”; Cancel retains the active session; Open invokes fresh preparation and activates only after it succeeds; invalid/newer/unreadable file shows an explanation and cannot bypass validation. Confirm current-session and editor unsaved-work behavior.
- [ ] Implement the portable post-selection preview with Open/Cancel, keyboard operation and accessible labels. Display schema version separately from author-managed revision. Avoid changing the file during preview. Handle a file changing or disappearing after preview by rerunning existing opening checks.
- [ ] Run the workflow and dialog tests, including integration with real older/current databases and the automatic-upgrade backup path.

## Chunk 4: Documentation and verification

### Task 6: Explain metadata and verify end to end

**Modify:** `README.md`; update `.github\copilot-instructions.md` only where architecture guidance needs it.

- [ ] Document editing fields, revision semantics, schema version, pre-open preview, and older books with missing metadata. Describe the preview honestly as a separate dialog after selection, not an embedded native pane.
- [ ] Run `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`; record actual results, warnings and SDK version.
- [ ] Manually test create/edit/save/reopen, both apps' preview and Cancel/Open, old-book preview then backup/upgrade, unknown/newer file, and editor unsaved changes. Record any unavailable manual checks rather than claiming them.
- [ ] Preserve pre-existing worktree changes. Do not commit unrelated work or make commits unless explicitly requested.
