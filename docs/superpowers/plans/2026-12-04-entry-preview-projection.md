# Entry Preview Projection Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Extract the editor's preview transformation without changing preview or draft behavior.

**Architecture:** An internal static projection receives the current prose, ordered choice drafts and non-null palette and returns the same `EntryPreview`. Character loading and failure translation remain in the view model and happen before reading the draft.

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

- [ ] Set GBT-010 to **In progress** in the ledger and update its review date. No flag is needed for an internal behavior-preserving extraction.
- [ ] Extend `DeleteAndPreviewTests` before extraction. With unsaved prose `[Ann]: Hello` and `[Unknown]: Hi`, an explicit palette containing Ann, and two choices in a known order (one without a target), assert exact `Paragraphs`, `Choices`, nested `Lines` speaker/text/color values and `Palette`. Assert unknown speaker color is null, default/null palette is `CharacterPalette.Empty`, empty prose has no paragraphs or lines, and the draft remains dirty.
- [ ] Add a deterministic delayed character-load test for `CreatePreviewAsync`: begin loading, change prose and choices while blocked, release the load, and assert the resulting preview reflects the later draft and loaded palette. Add an expected `LoadCharacters` failure test asserting the same exception/error behavior as today. Extend the fake with `TaskCompletionSource` controls and a configurable load result only if necessary; never use timing sleeps.
- [ ] Run:

  ```powershell
  dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~DeleteAndPreviewTests|FullyQualifiedName~EntryEditorViewModelTests|FullyQualifiedName~ChoiceEditingTests" --nologo
  dotnet test src\tests\Gamebook.Desktop.Tests.Unit\Gamebook.Desktop.Tests.Unit.csproj --filter "FullyQualifiedName~EntryEditorViewModelTests" --nologo
  ```

  Expected: characterization and existing stale-load/save and dirty-state tests pass before extraction.

### Task 2: Extract projection

- [ ] Add an internal static `EntryPreviewProjection.Create` taking `string prose`, `IEnumerable<ChoiceDraftViewModel> choices` and `CharacterPalette palette`. Move the current paragraph parsing, ordered `PreviewChoice` mapping, speaker line/color mapping and palette assignment into it unchanged.
- [ ] Replace only `CreatePreview`'s transformation body with the projection call after `palette ??= CharacterPalette.Empty`. Keep `CreatePreviewAsync` loading characters first and calling `CreatePreview` afterward; do not capture prose or choices before its await. Do not alter draft events, load versions or error translation.
- [ ] Rerun both commands from Task 1. Expected: all pass without changes to the assertions.

### Task 3: Verify and record

- [ ] Run `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`. Record actual results, test counts and SDK version below.
- [ ] Mark GBT-010 **Complete** only after all acceptance checks pass; update the ledger date and link this record. If blocked, record the reason instead. Commit only this focused slice and its evidence if authorized, with the Copilot co-author trailer.

## Verification record

Not implemented or verified.
