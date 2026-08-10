# Modal Dialog Lifecycle Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give Reader and Editor the same safe dialog-cancellation lifecycle.

**Architecture:** Move the common await/cancellation state machine to a shared
UI helper. Reader adopts Editor's completion semantics: cancellation requests
UI-thread closure but does not complete tracked work until the dialog closes.

**Tech Stack:** .NET 10, Avalonia, xUnit v3.

---

## Chunk 1: Shared Modal Lifecycle

### Task 1: Extract and adopt safe modal cancellation

**Files:**
- Create: `src/Gamebook.Desktop.Shared/ModalDialogOperation.cs`
- Create: `src/Gamebook.Desktop.Shared/Gamebook.Desktop.Shared.csproj`
- Modify: `Gamebook.slnx`
- Modify: `src/Gamebook.Desktop/Gamebook.Desktop.csproj`
- Modify: `src/Gamebook.Editor/Gamebook.Editor.csproj`
- Modify: `src/Gamebook.Desktop/DialogWindowHost.cs`
- Modify: `src/Gamebook.Editor/ModalDialogOperation.cs`
- Modify: `src/tests/Gamebook.Desktop.Tests/Gamebook.Desktop.Tests.csproj`
- Modify: `src/tests/Gamebook.Desktop.Tests/DialogWindowHostTests.cs`
- Modify: `src/tests/Gamebook.Desktop.Tests/Editor/EditorWindowOperationLifetimeTests.cs`

- [ ] **Step 1: Write failing shared-helper tests**

Cover cancellation requesting close without completing until the dialog task
completes, normal result propagation, faults, and user cancellation. Add a
Reader shutdown test proving shutdown remains pending until queued UI closure
executes.

- [ ] **Step 2: Run focused tests**

Run:
`dotnet test Gamebook.slnx --filter "FullyQualifiedName~DialogWindowHostTests|FullyQualifiedName~EditorWindowOperationLifetimeTests"`

Expected: failure because Reader still completes cancellation immediately and
the shared helper does not exist.

- [ ] **Step 3: Create the shared UI helper**

Create a minimal Avalonia-free shared project containing the generic dialog
task state machine. It accepts a dialog task, a UI-thread close callback, and
a cancellation token; it completes only from the dialog task continuation.
Preserve normal result, fault, and user-cancel semantics.

- [ ] **Step 4: Adopt the helper in Reader and Editor**

Replace Reader's duplicated state machine and immediate-cancellation path with
the shared helper. Replace Editor's local `ModalDialogOperation` implementation
with the shared helper. Keep UI-thread dispatch in each application-specific
caller; do not move dialogs or application-specific result handling.

- [ ] **Step 5: Run focused and full tests**

```powershell
dotnet test Gamebook.slnx --filter "FullyQualifiedName~DialogWindowHostTests|FullyQualifiedName~EditorWindowOperationLifetimeTests"
dotnet test Gamebook.slnx --no-build
```

Expected: all dialog lifecycle and full solution tests pass.

- [ ] **Step 6: Commit**

```powershell
git add Gamebook.slnx src\Gamebook.Desktop.Shared src\Gamebook.Desktop src\Gamebook.Editor src\tests\Gamebook.Desktop.Tests
git commit -m "refactor: unify modal dialog lifecycle"
```
