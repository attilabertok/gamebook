# Gamebook Editor Authoring Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the editor application for creating, linking, validating, and safely maintaining entries in the shared gamebook SQLite database.

**Architecture:** Mutable Avalonia draft ViewModels convert to UI-independent Application commands. `EditorAuthoringService` owns save, delete, placeholder, and validation orchestration over `IGamebookStore` and `IGamebookStartEntryStore`; Infrastructure alone maps those contracts to EF Core. The editor owns dialogs and dirty navigation but no DbContext or EF entities.

**Tech Stack:** .NET 10, Avalonia, EF Core SQLite, Central Package Management, immutable Domain records, xUnit v3.

---

## File Structure

| Path | Responsibility |
| --- | --- |
| `src/Gamebook.Application/Authoring/SaveEntryCommand.cs` | UI-independent entry text/choice input. |
| `src/Gamebook.Application/Authoring/EntryDraftParser.cs` | Pure prose paragraph parsing and formatting. |
| `src/Gamebook.Application/Authoring/EntryValidation.cs` | Pure entry-draft construction and validation. |
| `src/Gamebook.Application/Authoring/EditorAuthoringService.cs` | Save/delete/placeholder/whole-gamebook orchestration. |
| `src/Gamebook.Application/Authoring/IGamebookStore.cs` | Specific authoring persistence boundary. |
| `src/Gamebook.Application/Authoring/GamebookValidation.cs` | Pure, cycle-safe graph analysis. |
| `src/Gamebook.Infrastructure/Persistence/EfGamebookStore.cs` | Short-lived EF Core transactional store implementation. |
| `src/Gamebook.Editor/ViewModels/` | Mutable drafts, tree selection, choice editing, history, and validation presentation. |
| `src/Gamebook.Editor/Services/` | Avalonia dialog and dirty-navigation coordination. |
| `src/Gamebook.Editor/Views/` | Editor form, picker, confirmation, validation, and reference dialogs. |
| `tests/Gamebook.Application.Tests/Authoring/` | Pure logic and fake-store orchestration tests. |
| `tests/Gamebook.Infrastructure.Tests/Authoring/` | Real isolated SQLite store integration tests. |
| `tests/Gamebook.Desktop.Tests/Editor/` | UI-independent editor ViewModel and dialog-coordination tests. |

## Chunk 1: Application Authoring Model and Orchestration

### Task 1: Add a shared successful-void result value

**Files:**
- Create: `src/Gamebook.Domain/Unit.cs`
- Test: `tests/Gamebook.Domain.Tests/UnitTests.cs`

- [ ] **Step 1: Write a failing `Unit` value test**

  Assert independently obtained `Unit.Value` instances compare equal and have
  a stable hash code.

- [ ] **Step 2: Run the test to verify failure**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~UnitTests`

  Expected: failure because `Unit` does not exist.

- [ ] **Step 3: Implement `Unit`**

  Add a small immutable Domain value representing a successful operation with
  no payload, for use in `Result<Unit, TError>`.

- [ ] **Step 4: Run the test and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Domain tests\Gamebook.Domain.Tests
  git commit -m "feat: add unit result value"
  ```

### Task 2: Add paragraph conversion and immutable draft construction

**Files:**
- Create: `src/Gamebook.Application/Authoring/SaveEntryCommand.cs`
- Create: `src/Gamebook.Application/Authoring/EntryDraftParser.cs`
- Create: `src/Gamebook.Application/Authoring/EntryValidation.cs`
- Create: `src/Gamebook.Application/Authoring/EditorError.cs`
- Test: `tests/Gamebook.Application.Tests/Authoring/EntryDraftParserTests.cs`
- Test: `tests/Gamebook.Application.Tests/Authoring/EntryValidationTests.cs`

- [ ] **Step 1: Write failing parser and construction tests**

  Test empty input, one paragraph, repeated blank separators, CRLF/LF,
  Unicode, leading/trailing separators, stable formatting, blank metadata,
  blank choice text, missing target, zero choices, self-target, and preserved
  choice order.

- [ ] **Step 2: Run the tests to verify failure**

  Run: `dotnet test Gamebook.slnx --filter "FullyQualifiedName~EntryDraftParserTests|FullyQualifiedName~EntryValidationTests"`

  Expected: failure because authoring types do not exist.

- [ ] **Step 3: Implement pure parsing and validation**

  Implement `ParseParagraphs` and `FormatParagraphs` using normalized line
  endings and one-or-more whitespace-only blank lines as separators. Define a
  choice command DTO with nullable target. Construct immutable `Entry` only
  from a valid command. Zero paragraphs is valid for placeholders; self-links
  and cycles are not rejected.

- [ ] **Step 4: Run focused tests**

  Run the Step 2 command.

  Expected: pass.

- [ ] **Step 5: Commit**

  ```powershell
  git add src\Gamebook.Application tests\Gamebook.Application.Tests
  git commit -m "feat: add editor draft parsing and validation"
  ```

### Task 3: Define authoring contracts and pure graph validation

**Files:**
- Create: `src/Gamebook.Application/Authoring/IGamebookStore.cs`
- Create: `src/Gamebook.Application/Authoring/EntryReference.cs`
- Create: `src/Gamebook.Application/Authoring/GamebookValidation.cs`
- Create: `src/Gamebook.Application/Authoring/ValidationIssue.cs`
- Test: `tests/Gamebook.Application.Tests/Authoring/GamebookValidationTests.cs`

- [ ] **Step 1: Write failing graph-analysis tests**

  Cover all reachable entries, unreachable and disconnected entries, cycles,
  self-cycles, endings, empty placeholders, no inbound references excluding
  the configured start, invalid choice data, and broken targets.

- [ ] **Step 2: Run graph tests**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~GamebookValidationTests`

  Expected: failure because the contracts and graph analyzer are absent.

- [ ] **Step 3: Implement contract and pure analyzer**

  Define narrow methods for entry IDs, entries, atomic create-if-absent,
  target-validating save, conditional delete that reads the configured start
  inside its transaction, and all-entry graph loading. Define structured issue
  severity/code/message/optional `EntryId`. Implement iterative reachability
  that handles cycles without mutation.

- [ ] **Step 4: Run graph tests and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Application tests\Gamebook.Application.Tests
  git commit -m "feat: add gamebook graph validation"
  ```

### Task 4: Add authoring use-case orchestration

**Files:**
- Create: `src/Gamebook.Application/Authoring/EditorAuthoringService.cs`
- Test: `tests/Gamebook.Application.Tests/Authoring/EditorAuthoringServiceTests.cs`

- [ ] **Step 1: Write failing fake-store orchestration tests**

  Cover successful save through the store's atomic target-validating save,
  invalid draft avoiding persistence, missing-target save failure returned by
  the final save operation, creating a valid persisted empty placeholder via
  create-if-absent, placeholder collision preserving an existing entry,
  conditional delete failures for inbound references and a configured start
  detected by the store at atomic delete time, deleting an unreferenced
  non-start entry, validation using the persisted start, and validation
  requesting/persisting a start when none exists. Also assert start-store
  `ReaderError` failures are mapped to the corresponding authoring error value
  rather than leaking a reader error during validation.

- [ ] **Step 2: Run service tests**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~EditorAuthoringServiceTests`

  Expected: failure because the service is absent.

- [ ] **Step 3: Implement `EditorAuthoringService`**

  Depend only on `IGamebookStore`, `IGamebookStartEntryStore`, and Domain
  types. Map start-store `ReaderError` values to authoring `EditorError`
  values at this Application boundary. Validate and save commands through the
  store's atomic target-validating save; create placeholders through
  create-if-absent so existing entries survive collisions; invoke conditional
  atomic store delete without preloading configured start so the store can
  return `EntryIsConfiguredStart` from the same transactional delete check;
  and require an explicit selected start to persist before graph validation
  when configuration is empty.

- [ ] **Step 4: Run service tests and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Application tests\Gamebook.Application.Tests
  git commit -m "feat: add editor authoring use cases"
  ```

## Chunk 2: EF Core Authoring Store

### Task 5: Implement transactional `IGamebookStore`

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/EfGamebookStore.cs`
- Test: `tests/Gamebook.Infrastructure.Tests/Authoring/EfGamebookStoreTests.cs`

- [ ] **Step 1: Write failing real-SQLite integration tests**

  Cover create, update prose, Unicode, ordered paragraphs/choices, all-entry
  and ID loading, collision-safe placeholder creation, atomic target-validating
  save that returns `EntryDoesNotExist`, conditional delete outcomes for
  inbound references and configured start based on `GamebookConfiguration`
  read inside the delete transaction, deletion of an unreferenced entry,
  transaction rollback on an invalid child write, and expected provider-error
  translation.

- [ ] **Step 2: Run store tests**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~EfGamebookStoreTests`

  Expected: failure because the store is absent.

- [ ] **Step 3: Implement transactional mapping**

  Use `IDbContextFactory<GamebookDbContext>` for every operation and
  `AsNoTracking()` for reads. Explicitly map entities to immutable entries.
  Implement create-if-absent, target-validating save, and conditional delete
  so each final business condition is enforced inside one transaction; read
  `GamebookConfiguration` in that delete transaction before removing an entry
  so configured-start protection is authoritative; replace child rows only
  inside that transaction. Return authoring error values rather than EF types
  or `IQueryable`.

- [ ] **Step 4: Run store tests and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Infrastructure tests\Gamebook.Infrastructure.Tests
  git commit -m "feat: add transactional editor persistence"
  ```

## Chunk 3: Basic Editor Shell and Dirty Navigation

### Task 6: Compose the editor and render editable entry drafts

**Files:**
- Create: `src/Gamebook.Editor/ViewModels/MainWindowViewModel.cs`
- Create: `src/Gamebook.Editor/ViewModels/EntryEditorViewModel.cs`
- Create: `src/Gamebook.Editor/EditorComposition.cs`
- Create: `src/Gamebook.Editor/Services/DialogService.cs`
- Create: `src/Gamebook.Editor/Services/EditorNavigationService.cs`
- Create: `src/Gamebook.Editor/Views/EntryEditorView.axaml`
- Create: `src/Gamebook.Editor/Views/EntryEditorView.axaml.cs`
- Modify: `src/Gamebook.Editor/App.axaml.cs`
- Modify: `src/Gamebook.Editor/MainWindow.axaml`
- Modify: `src/Gamebook.Editor/MainWindow.axaml.cs`
- Modify: `tests/Gamebook.Desktop.Tests/Gamebook.Desktop.Tests.csproj`
- Test: `tests/Gamebook.Desktop.Tests/Editor/EntryEditorViewModelTests.cs`
- Test: `tests/Gamebook.Desktop.Tests/Editor/EditorStartupCompositionTests.cs`

- [ ] **Step 1: Write failing ViewModel and composition tests**

  Cover executable-relative database composition, editor service registration,
  initialization/seeding startup, startup-error surfacing, entry-tree grouping,
  entry-load formatting, empty placeholder indication, new unsaved drafts,
  existing identity read-only behavior, save success/failure, and refresh
  retaining selected entry where present.

- [ ] **Step 2: Run editor-shell tests**

  Run: `dotnet test Gamebook.slnx --filter "FullyQualifiedName~EntryEditorViewModelTests|FullyQualifiedName~EditorStartupCompositionTests"`

  Expected: failure because editor shell types are absent.

- [ ] **Step 3: Implement composition and editable shell**

  Add `Gamebook.Editor` as a test-project reference. Use the same
  `AppContext.BaseDirectory\data\gamebook.db` convention and
  initialization/seeding behavior as the reader. Register
  `EfGamebookStore`, `EfGamebookStartEntryStore`, and
  `EditorAuthoringService`; never retain a DbContext in a ViewModel. Render
  Act/Chapter/Scene/Entry hierarchy, read-only existing IDs, editable new IDs,
  multiline wrapped prose, New, and Save.

- [ ] **Step 4: Run tests and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Editor tests\Gamebook.Desktop.Tests
  git commit -m "feat: add basic gamebook editor"
  ```

### Task 7: Implement dirty-state decision and entry navigation

**Files:**
- Modify: `src/Gamebook.Editor/ViewModels/EntryEditorViewModel.cs`
- Modify: `src/Gamebook.Editor/Services/DialogService.cs`
- Modify: `src/Gamebook.Editor/Services/EditorNavigationService.cs`
- Modify: `src/Gamebook.Editor/MainWindow.axaml.cs`
- Test: `tests/Gamebook.Desktop.Tests/Editor/EditorNavigationTests.cs`

- [ ] **Step 1: Write failing dirty-navigation tests**

  Test Save/Discard/Cancel when changing tree selection, New, reload, and
  closing; Save must navigate only after success and Cancel must retain the
  draft. Test editor Back/Forward and branch-after-Back clearing Forward.

- [ ] **Step 2: Run navigation tests**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~EditorNavigationTests`

  Expected: failure because dirty-navigation orchestration is incomplete.

- [ ] **Step 3: Implement draft snapshots and guarded navigation**

  Compare drafts against loaded/saved snapshots to expose `IsDirty`. Route
  all entry-changing actions through one decision service. Keep lightweight
  editor history distinct from reader story history.

- [ ] **Step 4: Run tests and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Editor tests\Gamebook.Desktop.Tests
  git commit -m "feat: guard editor navigation with dirty state"
  ```

## Chunk 4: Choices, Delete, Preview, and Validation

### Task 8: Implement choice drafts and target selection

**Files:**
- Create: `src/Gamebook.Editor/ViewModels/ChoiceDraftViewModel.cs`
- Create: `src/Gamebook.Editor/ViewModels/TargetPickerViewModel.cs`
- Create: `src/Gamebook.Editor/Views/TargetPickerDialog.axaml`
- Create: `src/Gamebook.Editor/Views/TargetPickerDialog.axaml.cs`
- Modify: `src/Gamebook.Editor/ViewModels/EntryEditorViewModel.cs`
- Modify: `src/Gamebook.Editor/Views/EntryEditorView.axaml`
- Test: `tests/Gamebook.Desktop.Tests/Editor/ChoiceEditingTests.cs`

- [ ] **Step 1: Write failing choice-editing tests**

  Cover add/remove, Move Up/Down, draft ordering, case-insensitive composite
  target search, selecting target, open target through dirty guard, and
  immediate creation of a valid missing-target placeholder.

- [ ] **Step 2: Run choice tests**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~ChoiceEditingTests`

  Expected: failure because choice workflows are absent.

- [ ] **Step 3: Implement choice workflow**

  Add mutable choice rows, target dialog filtering across all ID components,
  order controls, Open Target, and missing-target placeholder creation through
  `EditorAuthoringService`. Visually distinguish empty tree entries.

- [ ] **Step 4: Run tests and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Editor tests\Gamebook.Desktop.Tests
  git commit -m "feat: add editor choice workflows"
  ```

### Task 9: Implement safe deletion and preview

**Files:**
- Create: `src/Gamebook.Editor/Views/ConfirmationDialog.axaml`
- Create: `src/Gamebook.Editor/Views/ConfirmationDialog.axaml.cs`
- Create: `src/Gamebook.Editor/Views/InboundReferencesDialog.axaml`
- Create: `src/Gamebook.Editor/Views/InboundReferencesDialog.axaml.cs`
- Modify: `src/Gamebook.Editor/ViewModels/EntryEditorViewModel.cs`
- Modify: `src/Gamebook.Editor/Services/DialogService.cs`
- Modify: `src/Gamebook.Editor/MainWindow.axaml`
- Test: `tests/Gamebook.Desktop.Tests/Editor/DeleteAndPreviewTests.cs`

- [ ] **Step 1: Write failing delete and preview tests**

  Test unreferenced deletion, inbound-reference blocking that displays each
  source entry and its choice text, opening a reference, start-entry deletion
  blocking, preview rendering current unsaved paragraphs and choices, and
  preview-choice navigation through the dirty guard.

- [ ] **Step 2: Run delete/preview tests**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~DeleteAndPreviewTests`

  Expected: failure because those workflows are absent.

- [ ] **Step 3: Implement delete and preview workflow**

  Use `EditorAuthoringService` delete results to display references; never
  remove inbound choices. Show unsaved preview without a reader session and
  use normal guarded editor navigation for preview choices. Add Delete and
  Preview toolbar actions in `MainWindow.axaml`.

- [ ] **Step 4: Run tests and commit**

  Run the Step 2 command.

  Expected: pass.

  ```powershell
  git add src\Gamebook.Editor tests\Gamebook.Desktop.Tests
  git commit -m "feat: add editor deletion and preview"
  ```

### Task 10: Implement whole-gamebook validation and complete delivery

**Files:**
- Create: `src/Gamebook.Editor/ViewModels/ValidationResultsViewModel.cs`
- Create: `src/Gamebook.Editor/Views/ValidationResultsView.axaml`
- Create: `src/Gamebook.Editor/Views/ValidationResultsView.axaml.cs`
- Modify: `src/Gamebook.Editor/ViewModels/MainWindowViewModel.cs`
- Modify: `src/Gamebook.Editor/Services/DialogService.cs`
- Modify: `src/Gamebook.Editor/MainWindow.axaml`
- Modify: `README.md`
- Test: `tests\Gamebook.Desktop.Tests\Editor\ValidationResultsViewModelTests.cs`

- [ ] **Step 1: Write failing validation-presentation tests**

  Test validation requests a selected/persisted start when missing, displays
  severity/code/message/entry, and opens the related entry through the dirty
  guard.

- [ ] **Step 2: Run validation tests**

  Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~ValidationResultsViewModelTests`

  Expected: failure because result presentation is absent.

- [ ] **Step 3: Implement results UI and start selection**

  Present structured graph issues without mutation. If no start is configured,
  request it through the existing searchable entry-selection pattern and
  persist it before analysis. Support result Open/double-click through guarded
  navigation. Add the Validate Gamebook toolbar action in `MainWindow.axaml`.

- [ ] **Step 4: Update documentation and run full validation**

  Document editor run instructions plus prose/choice storage mapping in
  `README.md`. Run:
  ```powershell
  dotnet restore Gamebook.slnx
  dotnet build Gamebook.slnx --no-restore
  dotnet test Gamebook.slnx --no-build
  $process = Start-Process '.\src\Gamebook.Editor\bin\Debug\net10.0\Gamebook.Editor.exe' -PassThru
  Start-Sleep -Seconds 8
  if ($process.HasExited) { throw 'Editor exited during startup.' }
  Stop-Process -Id $process.Id
  ```

  For the editor run, perform a bounded manual smoke check: confirm the editor
  opens without a startup error, the seeded Act/Chapter/Scene/Entry tree is
  populated, select entry `1`, confirm its ordered prose and choices render,
  then close it through the window UI. If it is still running after eight
  seconds, stop the specific `$process.Id`. Record only behavior actually
  observed.

- [ ] **Step 5: Commit**

  ```powershell
  git add src\Gamebook.Editor tests README.md
  git commit -m "feat: complete gamebook authoring workflows"
  ```
