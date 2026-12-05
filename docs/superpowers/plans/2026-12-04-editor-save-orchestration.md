# Editor Save Orchestration Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Separate save operation coordination from window focus behavior while preserving the existing editor workflow.

**Architecture:** One coordinator per window owns its save gate and executes a supplied save-and-follow-up callback under the existing editing lock, window lifetime and operation guard. The window retains the follow-up, including new-entry and focus decisions.

**Tech Stack:** .NET 10, Avalonia 12, xUnit v3, FluentAssertions, Avalonia.Headless.

**Design:** [GBT-009 design](../specs/2026-12-04-editor-save-orchestration-design.md) · [Task](../../tasks/GBT-009.md)

---

## Chunk 1: Characterize and extract

**Files:**
- Create: `src\Gamebook.Editor\Workspace\EditorSaveCoordinator.cs`.
- Modify: `src\Gamebook.Editor\Workspace\MainWindow.axaml.cs`.
- Test: `src\tests\Gamebook.Desktop.Tests.Component\Editor\Workspace\EditorLayoutTests.cs`, `EditorSessionStatusTests.cs`, `EditorWindowOperationLifetimeTests.cs`; add `EditorSaveWorkflowTests.cs` in the same folder if needed.
- Test: `src\tests\Gamebook.Desktop.Tests.Acceptance\Editor\Navigation\EditorNavigationTests.cs`.
- Update: `docs\feature-ledger.md` and this plan's verification record.

### Task 1: Baseline the actual window

- [x] Set GBT-009 to **In progress** in the ledger and update its review date. Preserve unrelated work. This slice needs no feature flag because it changes structure only.
- [x] Before extraction, add headless window tests using the existing `EditorLayoutTests` window setup and `FakeGamebookStore.DelaySave`, `WaitForDelayedSaveToStartAsync` and `ReleaseDelayedSave`. Drive the actual `SaveEntryButton`, `SaveAndNewEntryButton` and Ctrl+S entry points; use dispatcher/render ticks for posted focus work, never sleeps.
- [x] Cover successful save-and-new (one saved entry, fresh draft, code focus), validation/save failure (dirty draft and first error focus), and a delayed save (editing disabled until completion, second save action rejected while locked, no overlapping persistence). Assert lock release after success, failure and shutdown cancellation.
- [x] Add a controlled fake save that signals when entered, deliberately remains blocked after observing cancellation, and completes only when explicitly released. Trigger shutdown while save-and-new is blocked; assert shutdown remains pending, then release the save and characterize the existing post-save follow-up and eventual lock release. The other fake operations in that path must also permit completion after cancellation. Do not insert a new cancellation check or use timing sleeps.
- [x] Construct the window with `UiOperationGuard` using a recording `ILoggerFactory` (see `OperationLoggingTests` and its `RunnerLogProvider` pattern). Drive the real save action and assert the emitted `UiOperationRunner` event has `OperationName` equal to `SaveEntryAsync`. This assertion must pass before and after extraction.
- [x] Keep `EditorSessionStatusTests` for status and stale saves and `EditorNavigationTests` for guarded navigation. Run:

  ```powershell
  dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~EditorSaveWorkflowTests|FullyQualifiedName~EditorSessionStatusTests|FullyQualifiedName~EditorWindowOperationLifetimeTests|FullyQualifiedName~EditorLayoutTests" --nologo
  dotnet test src\tests\Gamebook.Desktop.Tests.Acceptance\Gamebook.Desktop.Tests.Acceptance.csproj --filter "FullyQualifiedName~EditorNavigationTests" --nologo
  ```

  Expected: existing behavior and characterization pass before extraction. Investigate failures rather than redefining behavior.

### Task 2: Move the operation boundary

- [x] Give the coordinator one `SemaphoreSlim`, the existing `IWindowOperationLifetime` and `UiOperationGuard`, and a method taking the existing editor, an editability predicate and an async save-and-follow-up callback. Preserve this exact ordering: check `CanEditEntry`; `DisableEditing`; `TrackAsync`; wait on the gate with the tracked token; `RunAsync` around the callback; release the gate in `finally` only if acquired; dispose the editing lock. Catch `OperationCanceledException` only when shutdown was requested.
- [x] Pass `operationName: "SaveEntryAsync"` explicitly to `UiOperationGuard.RunAsync`: its current `CallerMemberName` is observable in logging. Preserve the existing cancellation token flow and keep the callback inside the gate and guard.
- [x] Initialize one coordinator per functional window and replace the old `saveGate`/body with a call. Keep `viewModel.SaveAsync`, `viewModel.NewEntry`, `EntryEditor.FocusEntryCode` and `EntryEditor.FocusFirstError` in the window callback. Keep all existing button and shortcut routes and the designer constructor functional; do not touch delete, navigation or book switching.
- [x] Rerun both commands from Task 1. Expected: all pass with no altered focus, error, shutdown or draft behavior.

### Task 3: Verify and record

- [x] Run `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`. Record command results, test counts and SDK version below. If a check cannot run, record the blocker rather than marking complete.
- [x] Mark GBT-009 **Complete** only after its acceptance checks pass; update the ledger review date and link this verification record. Commit only this focused slice and its evidence if authorized; include the repository's Copilot co-author trailer.

## Verification record

Verified 2026-12-05 with .NET SDK 11.0.100.

| Check | Result |
| --- | --- |
| Component characterization filter, before extraction | Passed: 37, failed: 0. This includes the six new actual-window workflow characterizations and the 31 pre-existing filtered cases. |
| Acceptance navigation filter, before extraction | Passed: 19, failed: 0. |
| Component characterization filter, after extraction | Passed: 37, failed: 0. |
| Acceptance navigation filter, after extraction | Passed: 19, failed: 0. |
| `dotnet build Gamebook.slnx --nologo` | Succeeded: 0 warnings, 0 errors. |
| `dotnet test Gamebook.slnx --nologo` | Passed: 963, failed: 0, skipped: 0 across all solution test projects. |

Focused commands (run before and after extraction):

```powershell
dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~EditorSaveWorkflowTests|FullyQualifiedName~EditorSessionStatusTests|FullyQualifiedName~EditorWindowOperationLifetimeTests|FullyQualifiedName~EditorLayoutTests" --nologo
dotnet test src\tests\Gamebook.Desktop.Tests.Acceptance\Gamebook.Desktop.Tests.Acceptance.csproj --filter "FullyQualifiedName~EditorNavigationTests" --nologo
```

Actual-window tests drive both save buttons and Ctrl+S, assert saved/fresh-draft state and posted focus, dirty-draft error focus on validation and persistence failure, lock release, edit disablement and rejection of concurrent save actions, and shutdown waiting for a cancellation-resistant save before the existing save-and-new follow-up completes. The operation log retains `OperationName=SaveEntryAsync`.

### Cancellation review follow-up

Verified 2026-12-05 with .NET SDK 11.0.100. A separate actual-window save-and-new test waits for the delayed save to throw `OperationCanceledException` on shutdown, then confirms the editing lock is released, the original dirty draft remains, and no new-entry or code-focus follow-up occurs. The fake signals cancellation from its exception handler, not merely from token cancellation.

| Check | Result |
| --- | --- |
| New cancellation test against the original pre-extraction `MainWindow.axaml.cs` | Passed: 1, failed: 0. The current window source was restored immediately afterward. |
| Component characterization filter above, current implementation | Passed: 38, failed: 0. |
| Acceptance navigation filter above, current implementation | Passed: 19, failed: 0. |
| `dotnet build Gamebook.slnx --nologo` | Succeeded: 0 warnings, 0 errors. |
| `dotnet test Gamebook.slnx --nologo` | Passed: 964, failed: 0, skipped: 0 across all solution test projects. |

Cancellation-test cleanup follow-up: the save-start, cancellation, shutdown and
editing-lock waits are bounded to 10 seconds, and `finally` releases the fake
save before harness shutdown. Temporarily making the cancellable fake ignore
its token produced the expected `TimeoutException` and the test process exited
without hanging; the fake was restored. The component characterization filter
then passed: 38, failed: 0.
