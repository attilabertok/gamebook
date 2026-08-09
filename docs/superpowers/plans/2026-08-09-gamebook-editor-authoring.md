# Gamebook Editor Authoring Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add an Avalonia authoring application over the shared gamebook domain and SQLite database.

**Architecture:** The editor owns mutable ViewModel drafts but delegates parsing, validation, and persistence to Application use cases. Infrastructure implements a gamebook-specific transactional store using the existing EF model; the editor never accesses a `DbContext`.

**Tech Stack:** .NET 10, Avalonia, EF Core SQLite, immutable shared domain, xUnit v3.

---

## File Structure

| Path | Responsibility |
| --- | --- |
| `src/Gamebook.Application/Authoring/**` | Commands, parser, structured validation, graph analysis, errors, and store contract. |
| `src/Gamebook.Infrastructure/Persistence/EfGamebookStore.cs` | Transactional EF implementation of editor operations. |
| `src/Gamebook.Editor/ViewModels/**` | Mutable entry/choice drafts, editor navigation, and result presentation. |
| `src/Gamebook.Editor/Views/**` | Tree, editor form, dialogs, target picker, and validation result views. |
| `tests/Gamebook.Application.Tests/Authoring/**` | Parser, validation, graph, and orchestration tests using fakes. |
| `tests/Gamebook.Infrastructure.Tests/Authoring/**` | Real SQLite authoring integration tests. |
| `tests/Gamebook.Desktop.Tests/Editor/**` | Editor ViewModel behavior tests. |

## Chunk 1: Authoring Application Model

### Task 1: Implement paragraph conversion and draft construction

**Files:**
- Create: `src/Gamebook.Application/Authoring/SaveEntryCommand.cs`
- Create: `src/Gamebook.Application/Authoring/EntryDraftParser.cs`
- Create: `src/Gamebook.Application/Authoring/EntryValidation.cs`
- Create: `src/Gamebook.Application/Authoring/EditorError.cs`
- Test: `tests/Gamebook.Application.Tests/Authoring/EntryDraftParserTests.cs`
- Test: `tests/Gamebook.Application.Tests/Authoring/EntryValidationTests.cs`

- [ ] **Step 1: Write failing parser tests**

  Cover empty input, single/multiple paragraphs, repeated blank separators, LF/CRLF, Unicode, leading/trailing blank lines, and formatting round trips.

- [ ] **Step 2: Run the parser tests**

  Run: `dotnet test tests\Gamebook.Application.Tests --filter FullyQualifiedName~EntryDraftParserTests`

  Expected: fail because the parser is absent.

- [ ] **Step 3: Implement pure parser/formatter and draft validation**

  Normalize line endings, split on one-or-more blank lines, preserve meaningful whitespace, and emit no empty paragraphs. Validate IDs, choice text/target, and choice order; allow zero paragraphs, self-links, and cycles.

- [ ] **Step 4: Run parser and validation tests**

  Run: `dotnet test tests\Gamebook.Application.Tests --filter "FullyQualifiedName~EntryDraftParserTests|FullyQualifiedName~EntryValidationTests"`

  Expected: pass.

- [ ] **Step 5: Commit**

  ```powershell
  git add src\Gamebook.Application tests\Gamebook.Application.Tests
  git commit -m "feat: add editor draft parsing and validation"
  ```

### Task 2: Define authoring store and graph validation

**Files:**
- Create: `src/Gamebook.Application/Authoring/IGamebookStore.cs`
- Create: `src/Gamebook.Application/Authoring/GamebookValidation.cs`
- Create: `src/Gamebook.Application/Authoring/ValidationIssue.cs`
- Test: `tests/Gamebook.Application.Tests/Authoring/GamebookValidationTests.cs`

- [ ] **Step 1: Write failing graph-validation tests**

  Cover reachable content, unreachable/disconnected entries, cycles, self-cycles, endings, empty placeholders, no inbound references excluding configured start, and malformed/broken targets.

- [ ] **Step 2: Run graph tests**

  Run: `dotnet test tests\Gamebook.Application.Tests --filter FullyQualifiedName~GamebookValidationTests`

  Expected: fail because graph validation is absent.

- [ ] **Step 3: Implement the narrow store contract and pure traversal**

  Define load IDs/entries, save, delete, existence, inbound-reference, and graph-load operations. Return structured issue severity/code/message/optional entry. Traverse iteratively and never reject valid cycles.

- [ ] **Step 4: Run graph tests and commit**

  Run: `dotnet test tests\Gamebook.Application.Tests --filter FullyQualifiedName~GamebookValidationTests`

  Expected: pass.

  ```powershell
  git add src\Gamebook.Application tests\Gamebook.Application.Tests
  git commit -m "feat: add gamebook graph validation"
  ```

## Chunk 2: EF Authoring Persistence

### Task 3: Implement and test transactional authoring store

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/EfGamebookStore.cs`
- Test: `tests/Gamebook.Infrastructure.Tests/Authoring/EfGamebookStoreTests.cs`

- [ ] **Step 1: Write failing real-SQLite integration tests**

  Cover create/update prose, paragraph and choice order, Unicode, placeholder creation, target foreign keys, inbound lookup, unreferenced delete, configured-start delete blocking, and rollback when child persistence fails.

- [ ] **Step 2: Run integration tests**

  Run: `dotnet test tests\Gamebook.Infrastructure.Tests --filter FullyQualifiedName~EfGamebookStoreTests`

  Expected: fail because the store is absent.

- [ ] **Step 3: Implement `EfGamebookStore`**

  Use `IDbContextFactory`, no-tracking reads, explicit mapping, and one transaction per save. Replace child rows only inside the transaction. Translate expected EF/provider failures to `EditorError`; do not expose EF entities or `IQueryable`.

- [ ] **Step 4: Run integration tests and commit**

  Run: `dotnet test tests\Gamebook.Infrastructure.Tests --filter FullyQualifiedName~EfGamebookStoreTests`

  Expected: pass.

  ```powershell
  git add src\Gamebook.Infrastructure tests\Gamebook.Infrastructure.Tests
  git commit -m "feat: add transactional editor persistence"
  ```

## Chunk 3: Editor Shell and Authoring Workflows

### Task 4: Implement tree, entry drafts, save, and dirty navigation

**Files:**
- Create: `src/Gamebook.Editor/ViewModels/MainWindowViewModel.cs`
- Create: `src/Gamebook.Editor/ViewModels/EntryEditorViewModel.cs`
- Create: `src/Gamebook.Editor/Services/DialogService.cs`
- Create: `src/Gamebook.Editor/Services/EditorNavigationService.cs`
- Create: `src/Gamebook.Editor/Views/EntryEditorView.axaml`
- Modify: `src/Gamebook.Editor/MainWindow.axaml`
- Modify: `src/Gamebook.Editor/App.axaml.cs`
- Test: `tests/Gamebook.Desktop.Tests/Editor/EntryEditorViewModelTests.cs`

- [ ] **Step 1: Write failing ViewModel tests**

  Cover loading/formatting entries, new unsaved drafts, immutable existing IDs, save success/failure, tree refresh retaining selection, and Save/Discard/Cancel navigation.

- [ ] **Step 2: Run editor ViewModel tests**

  Run: `dotnet test tests\Gamebook.Desktop.Tests --filter FullyQualifiedName~EntryEditorViewModelTests`

  Expected: fail because the editor ViewModels are absent.

- [ ] **Step 3: Implement editor composition and basic shell**

  Register the same executable-directory SQLite path and `EfGamebookStore`, migrate/seed safely, then bind an Act/Chapter/Scene/Entry tree, metadata draft fields, multiline text box, Save/New, and dirty guard. Existing IDs remain read-only.

- [ ] **Step 4: Run ViewModel tests and commit**

  Run: `dotnet test tests\Gamebook.Desktop.Tests --filter FullyQualifiedName~EntryEditorViewModelTests`

  Expected: pass.

  ```powershell
  git add src\Gamebook.Editor tests\Gamebook.Desktop.Tests
  git commit -m "feat: add basic gamebook editor"
  ```

### Task 5: Implement choices, target picker, delete, preview, and validation

**Files:**
- Create: `src/Gamebook.Editor/ViewModels/ChoiceDraftViewModel.cs`
- Create: `src/Gamebook.Editor/ViewModels/TargetPickerViewModel.cs`
- Create: `src/Gamebook.Editor/ViewModels/ValidationResultsViewModel.cs`
- Create: `src/Gamebook.Editor/Views/TargetPickerDialog.axaml`
- Create: `src/Gamebook.Editor/Views/ValidationResultsView.axaml`
- Create: `src/Gamebook.Editor/Views/ConfirmationDialog.axaml`
- Test: `tests/Gamebook.Desktop.Tests/Editor/ChoiceAndNavigationTests.cs`

- [ ] **Step 1: Write failing workflow tests**

  Cover add/remove/reorder choices, case-insensitive target search, placeholder creation, open target with dirty guard, editor Back/Forward branch clearing, preview draft rendering, delete inbound-reference display/open, and validation-result navigation.

- [ ] **Step 2: Run workflow tests**

  Run: `dotnet test tests\Gamebook.Desktop.Tests --filter FullyQualifiedName~ChoiceAndNavigationTests`

  Expected: fail because choice/navigation workflows are absent.

- [ ] **Step 3: Implement the workflows**

  Add mutable choice drafts, searchable picker, immediate valid placeholder save, Move Up/Down, preview, editor history, inbound-reference dialog, and structured validation list. Mark empty tree entries unobtrusively. Use the existing dirty guard for every navigation.

- [ ] **Step 4: Run all tests, update README, and commit**

  Run:
  ```powershell
  dotnet test Gamebook.sln
  dotnet build Gamebook.sln
  ```

  Update `README.md` with editor launch instructions and paragraph/choice-to-SQLite mapping.

  ```powershell
  git add src\Gamebook.Editor tests README.md
  git commit -m "feat: complete gamebook authoring workflows"
  ```
