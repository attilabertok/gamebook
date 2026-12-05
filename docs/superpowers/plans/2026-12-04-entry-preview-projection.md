# Entry Preview Projection Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Extract the editor's preview transformation without changing preview or draft behavior.

**Architecture:** An internal static projection receives resolved paragraph texts, ordered choice drafts and a non-null palette and returns the same `EntryPreview`. Character loading and failure translation remain in the view model and happen before reading the draft.

**GBT-004 adaptation:** The view model must retain its existing decision between
saved paragraph boundaries and parsing edited prose. Passing resolved paragraphs
instead of raw prose preserves malformed multiline alias source context in clean
previews and when saving, without changing edited-draft behavior.

**Tech Stack:** .NET 10, xUnit v3, FluentAssertions, Avalonia editor view models.

**Design:** [GBT-010 design](../specs/2026-12-04-entry-preview-projection-design.md) · [Task](../../tasks/GBT-010.md)

---

## Chunk 1: Characterize and extract

**Files:**
- Create: `src\Gamebook.Editor\Preview\EntryPreviewProjection.cs`.
- Modify: `src\Gamebook.Editor\Entries\EntryEditorViewModel.cs`.
- Test: `src\tests\Gamebook.Desktop.Tests.Component\Editor\Entries\DeleteAndPreviewTests.cs`, `EntryEditorViewModelTests.cs`; `src\tests\Gamebook.Desktop.Testing.Common\Editor\FakeGamebookStore.cs` only if a controlled character-load seam is needed.
- Update: `docs\feature-ledger.md` and this plan's verification record.

### Task 1: Capture the current public behavior

- [x] Set GBT-010 to **In progress** in the ledger and update its review date. No flag is needed for an internal behavior-preserving extraction.
- [x] Extend `DeleteAndPreviewTests` before extraction. With unsaved prose `[Ann]: Hello` and `[Unknown]: Hi`, an explicit palette containing Ann, and two choices in a known order (one without a target), assert exact `Paragraphs`, `Choices`, nested `Lines` speaker/text/color values and `Palette`. Assert unknown speaker color is null, default/null palette is `CharacterPalette.Empty`, empty prose has no paragraphs or lines, and the draft remains dirty.
- [x] Add a deterministic delayed character-load test for `CreatePreviewAsync`: begin loading, change prose and choices while blocked, release the load, and assert the resulting preview reflects the later draft and loaded palette. Add an expected `LoadCharacters` failure test asserting the same exception/error behavior as today. Extend the fake with `TaskCompletionSource` controls and a configurable load result only if necessary; never use timing sleeps.
- [x] Run:

  ```powershell
  dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~DeleteAndPreviewTests|FullyQualifiedName~EntryEditorViewModelTests|FullyQualifiedName~ChoiceEditingTests" --nologo
  dotnet test src\tests\Gamebook.Desktop.Tests.Unit\Gamebook.Desktop.Tests.Unit.csproj --filter "FullyQualifiedName~EntryEditorViewModelTests" --nologo
  ```

  Expected: characterization and existing stale-load/save and dirty-state tests pass before extraction.

### Task 2: Extract projection

- [x] Add an internal static `EntryPreviewProjection.Create` taking resolved paragraph texts, `IEnumerable<ChoiceDraftViewModel> choices` and `CharacterPalette palette`. Move the ordered `PreviewChoice` mapping, speaker line/color mapping and palette assignment into it unchanged; retain paragraph resolution in the view model.
- [x] Replace only `CreatePreview`'s transformation body with the projection call after `palette ??= CharacterPalette.Empty`. Keep `CreatePreviewAsync` loading characters first and calling `CreatePreview` afterward; do not capture prose or choices before its await. Do not alter draft events, load versions or error translation.
- [x] Rerun both commands from Task 1. Expected: all pass without changes to the assertions.

### Task 3: Verify and record

- [x] Run `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`. Record actual results, test counts and SDK version below.
- [x] Mark GBT-010 **Complete** only after all acceptance checks pass; update the ledger date and link this record. If blocked, record the reason instead. Commit only this focused slice and its evidence if authorized, with the Copilot co-author trailer.

## Verification record

2026-12-05, Windows, .NET SDK 11.0.100:

- Task 1 component filter: **29 passed** both before and after extraction.
- Task 1 unit filter: **1 passed** both before and after extraction.
- `dotnet test src\tests\Gamebook.Desktop.Tests.Acceptance\Gamebook.Desktop.Tests.Acceptance.csproj --filter "FullyQualifiedName~Draft_preview|FullyQualifiedName~Actual_draft_preview|FullyQualifiedName~Aliases_work_in_reader_preview" --nologo`: **9 passed**.
- `dotnet test src\tests\Gamebook.Desktop.Tests.Acceptance\Gamebook.Desktop.Tests.Acceptance.csproj --filter "FullyQualifiedName=Gamebook.Desktop.Tests.Acceptance.Choices.ChoiceMentionTests.Choice_only_save_and_reload_preserve_preview_paragraph_and_reference_semantics" --nologo`: **1 passed**; verifies saved malformed multiline alias preview, choice-only save and reload.
- `dotnet build Gamebook.slnx --nologo`: succeeded, **0 warnings, 0 errors**.
- First `dotnet test Gamebook.slnx --nologo`: **946 passed, 2 failed**; reader and editor startup lifetime tests timed out waiting for event 1001 while another independent solution test run was active. Cause not established. The isolated `StartupLifetimeProcessTests` filter subsequently passed **4 of 4**.
- Repeated `dotnet test Gamebook.slnx --nologo`: **948 passed, 0 failed, 0 skipped** (Domain unit 106, Application component 28, Application unit 46, Infrastructure unit 12, Infrastructure component 160, Desktop unit 48, Desktop component 403, Desktop acceptance 145).

### Startup lifetime test timeout (hypothesis, fix and uncertainty)

- Observed: `StartupLifetimeProcessTests` timed out waiting for event 1001 in three full-suite runs (GBT-004, GBT-010 twice) and passed in isolation and on rerun.
- Hypothesis (suggestive, not proven): host startup (database creation, migration, JIT) is CPU-bound and the test waited a fixed 30 s. Measured on an idle 8-core machine, startup took about 5 s. In earlier exploratory runs with synthetic busy-loop load (since discouraged on this shared machine and not repeated), startup took 19-25 s and the four tests failed at 36-38 s. This shows the 30 s wait is sensitive to load; it does not prove that load caused the original failures. No shared-resource contention was found.
- A first fix that judged progress by child CPU time was rejected in review: CPU time is quantized, misses I/O-bound or idle-loop stalls, and a spinning child never fails.
- Current fix: the child protocol is explicit. The host writes `close-processed` after the main window's close request is handled; the test requires it before it accepts the exit and the zero exit code. `HostPhaseWaiter` applies wall-clock deadlines (startup 90 s, marker-driven phases 30 s) inside a 3-minute budget per test, fails immediately with the exit code if the host exits early, and rechecks the condition after observing an exit. The parent passes `marker-timeout=240` so the child outlasts the parent and the parent reports the failure. Assertions are unchanged.
- Second review round: deadlines are absolute, so a state reached after the phase or test deadline fails instead of passing late, and fixed pauses (`PauseAsync`) and the end of each test count against the same budget. The host runs a watchdog thread that exits with code 3 after `marker-timeout`, bounding every child wait (including the disposal gates) so an orphaned host cannot outlive a dead runner; normal teardown is unchanged.
- Deterministic tests (`HostPhaseWaiterTests`, 8): early exit, state reached just before exit, stalled phase, exhausted budget, late success after the phase deadline, late success in a later phase, a pause longer than the budget, which is cut short at the budget and fails promptly, and a pause equal to a fractional-millisecond budget (50 repetitions), which must fail even when `Task.Delay` wakes early; a pause that reaches the budget now throws without comparing clocks. A host spinning forever without reaching the state is the same as the stalled case because no activity is inspected. `An_abandoned_host_exits_through_its_watchdog` starts a host with a 3 s limit, never releases it and expects exit code 3 without requiring any startup marker.
- Verification (no synthetic load): focused `StartupLifetimeProcessTests` (5) + `HostPhaseWaiterTests` (8) **13 passed**; `dotnet test Gamebook.slnx --no-build` **957 passed, 0 failed** (Desktop acceptance 154, Desktop component 403, Infrastructure component 160, Domain 106, Desktop unit 48, Application unit 46, Application component 28, Infrastructure unit 12).
- Remaining uncertainty: the original failure was never reproduced without synthetic load, so the root cause stays a hypothesis. If it recurs, the failure message now names the phase and reports an early exit code or the deadline that was exceeded. The 90 s startup deadline is a judgement, not a measured bound.