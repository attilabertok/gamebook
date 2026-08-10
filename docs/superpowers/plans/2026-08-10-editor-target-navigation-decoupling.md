# Editor Target Navigation Decoupling Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Remove Avalonia and navigation-service dependencies from `EntryEditorViewModel` while preserving target-open behavior.

**Architecture:** The ViewModel emits a UI-neutral `EntryId` intent for choice and preview targets. `MainWindow` receives it and uses its existing dirty-guarded navigation path.

**Tech Stack:** .NET 10, Avalonia, xUnit v3.

---

## Chunk 1: Target Navigation Boundary

### Task 1: Move target navigation to MainWindow

**Files:**
- Modify: `src/Gamebook.Editor/ViewModels/EntryEditorViewModel.cs`
- Modify: `src/Gamebook.Editor/MainWindow.axaml.cs`
- Modify: `src/tests/Gamebook.Desktop.Tests/Editor/ChoiceEditingTests.cs`
- Modify: `docs/backlog.md`

- [ ] **Step 1: Write failing intent and handler tests**

Test that selecting an existing choice/preview target emits its `EntryId`
without requiring an Avalonia `Window` or `EditorNavigationService` in the
ViewModel. Test that `MainWindow` handles the intent through the existing
dirty-guarded navigation path.

- [ ] **Step 2: Run focused tests**

Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~ChoiceEditingTests`

Expected: failure because the UI-neutral target-open intent does not exist.

- [ ] **Step 3: Implement the narrow boundary**

Remove `Avalonia.Controls` and `EditorNavigationService` dependencies plus
`OpenTargetAsync`/`OpenPreviewChoiceAsync` from `EntryEditorViewModel`. Add a
UI-neutral event or callback carrying `EntryId`, invoked only when a choice or
preview choice has a target. Subscribe in `MainWindow` and route the target
through its current guarded navigation method. Preserve no-target behavior.

- [ ] **Step 4: Run focused and Desktop tests**

```powershell
dotnet test Gamebook.slnx --filter FullyQualifiedName~ChoiceEditingTests
dotnet test src\tests\Gamebook.Desktop.Tests\Gamebook.Desktop.Tests.csproj --no-restore
```

Expected: focused and Desktop tests pass.

- [ ] **Step 5: Remove the completed backlog item and commit**

Remove the target-navigation decoupling item from `docs/backlog.md`.

```powershell
git add src\Gamebook.Editor src\tests\Gamebook.Desktop.Tests docs\backlog.md
git commit -m "refactor: decouple editor target navigation"
```
