# Keep Add Choice Visible Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Keep Add choice reachable beside the Choices heading while a long choice list scrolls independently, and reveal and focus newly appended choices.

**Architecture:** Keep the existing stacked editor workflow. During rollout select between the legacy layout and an adaptive, bounded upper-form/choice-list layout from a process-scoped feature snapshot; use the existing choice drafts and handlers in both. The footer remains owned by `MainWindow`; bring-into-view and focus are view concerns and must not affect saved data.

**Tech Stack:** .NET 10, Avalonia 12, Microsoft.FeatureManagement, xUnit v3, FluentAssertions, Avalonia.Headless.

**Design:** [Approved GBT-008 design](../specs/2026-12-04-add-choice-visibility-design.md) · [Task](../../tasks/GBT-008.md) · [Feature flag lifecycle](../../../README.md#feature-flags)

---

## Chunk 1: Rollout and adaptive editor

### File map and constraints

- `src\Gamebook.UI\FeatureFlags\FeatureFlagRegistry.cs`: temporary `CHOICE_LAYOUT` registration.
- `src\Gamebook.Editor\Startup\EditorComposition.cs`, `Startup\App.axaml.cs`, `Workspace\MainWindow.axaml.cs`: obtain the asynchronous flag result from the existing captured definitions and pass it to the editor view; preserve startup, book-switch and operation lifetimes.
- `src\Gamebook.Editor\Entries\EntryEditorView.axaml` and `.axaml.cs`: legacy/new layout selection, viewport and safe reveal/focus.
- `src\tests\Gamebook.Desktop.Tests.Component\Editor\Entries\EntryEditorViewTests.cs`, `EditorFieldErrorTests.cs` and `Editor\Workspace\EditorLayoutTests.cs`: geometry, interaction and regression tests.
- `src\tests\Gamebook.Desktop.Tests.Acceptance\FeatureFlags\FeatureFlagCompositionTests.cs` and an existing editor acceptance fixture, or a new `Editor\Entries\ChoiceLayoutTests.cs`: real application composition and window interactions.
- `README.md`: temporary flag instructions and permanent editor layout guidance. `docs\feature-ledger.md`: status and evidence.

Work in an isolated worktree or coordinate with the current workspace owner.
Do not stash, overwrite or commit unrelated edits. Run commands from the
worktree root. Start the task by changing the ledger to **In progress** and
updating its review date. The legacy and new paths must operate on the same
model and event semantics; do not retain hidden duplicate interactive
controls, handlers or draft state in the active visual tree.

### Task 1: Process snapshot and gated composition

- [x] Register `CHOICE_LAYOUT` in `FeatureFlagRegistry.Definitions` with GBT-008 as owner and verified permanent behavior as its removal condition. Document `$env:GAMEBOOK_FEATURE_CHOICE_LAYOUT = 'true'` and restart/unset instructions in the README while the flag exists.
- [ ] Extend the real editor composition tests with absent/false and true settings using `EnvironmentFeatureDefinitionProvider`, not an example-only flag. Verify that opening another book after the source setting changes retains the initially captured setting, and that failed candidate preparation leaves the original window and unsaved draft intact. Existing tests asserting an empty registry must account for the temporary entry and return to empty after retirement.
- [x] Add headless tests that resolve the flag via the actual editor startup path and inspect the active `EntryEditorView`: off selects the original layout/add behavior; on selects the new layout. Test repeated initialization and book replacement without toggling mid-session.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests.Acceptance\Gamebook.Desktop.Tests.Acceptance.csproj --filter "FullyQualifiedName~FeatureFlagCompositionTests" --nologo` and the relevant component flag tests. The new true-state layout assertion should fail before wiring.
- [x] Resolve `IVariantFeatureManager.IsEnabledAsync("CHOICE_LAYOUT", cancellationToken)` from the editor's captured definition provider before the layout becomes interactive. Thread a boolean snapshot into `MainWindow`/`EntryEditorView`; do not synchronously block on the asynchronous manager or read environment variables from the view. The existing initial window initializes through `OnOpened` and `PrepareForDatabaseReplacementAsync`, whereas replacement windows call that preparation before promotion: cover both paths. If resolution is pending, guard both the Add button and its direct handler until the chosen layout is installed; cancellation, shutdown and candidate failure must use existing operation-lifetime cleanup. Preserve source-compatible construction paths used by designer and tests, with explicit off defaults.
- [x] Verify the same captured definition provider is reused on book switch, and that the flag-off branch uses the unmodified legacy rendering and add behavior. Rerun the flag and startup/book-switch fixtures; all pass before proceeding.

### Task 2: Bounded responsive stacked layout

- [x] Extend `EntryEditorViewTests.cs` with a visible, explicitly sized headless editor and named or otherwise reliably identified upper viewport, Choices heading, Add button and choices viewport. Test empty and overflowing choices at 640×480 and 960×640; test the full editor window at 320×240 in `EditorLayoutTests.cs`. Force layout/render ticks and assert actual translated bounds and clipping, not just `IsVisible`. Test resize in both directions. Use enough choices to guarantee `Extent.Height > Viewport.Height`.
- [x] For an overflowing enabled list, set choice offsets to top, midpoint and bottom. Check that the heading and Add button stay in the choice region's visible bounds and their position relative to that region does not change; the choice content moves. At 320×240 first use any outer scroll needed to reach the heading and footer; verify the heading stays visible while **the choice viewport** scrolls.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~EntryEditorViewTests|FullyQualifiedName~EditorLayoutTests" --nologo`. Expected: enabled-state geometry assertions fail before the layout change.
- [x] Implement the enabled branch with a bounded `Grid`/equivalent responsive layout: a separately scrollable upper form; an always-displayed heading row with Add choice; and an independently scrolling choices region consuming remaining available height. Ensure neither vertical scroller is measured with infinite height by a wrapping `StackPanel`. Retain an outer fallback for constrained heights, as needed, and keep `MainWindow.EntryFooter` outside the editor's scroll regions. Preserve the existing choice item template and event bindings.
- [x] Preserve location fields, story box, help, mention suggestions and all field-error text. Exercise focus traversal, target/open-target buttons, reorder/remove, footer buttons and model dirty state through the existing controls. The off branch stays legacy while the flag exists. Rerun the component filter and ensure the enabled geometry and legacy cases both pass.

### Task 3: Append, reveal and safely focus

- [x] Add an enabled-state headless interaction test that clicks the heading button and presses Space/Enter on it via actual keyboard input, from empty state and from top, middle and bottom list offsets. Each activation adds exactly one choice; after layout settles, assert the matching `ChoiceTextBox` intersects the choice viewport fully, is focused, and accepts typed text. Repeat add without manually scrolling back to the heading. Assert legacy-mode interaction still performs the existing add/focus behavior.
- [x] Add controlled delayed-layout tests: queue an add, then before the reveal callback remove the choice, change the selected entry while reusing the same editor view model, replace the view's `DataContext`, or close/detach the window. None may focus a stale or unrelated text box or mutate the new entry. Include two rapid adds so an earlier callback cannot steal focus from the latest add.
- [x] Run the `EntryEditorViewTests` filter. Expected: enabled reveal and stale-callback cases fail before the new behavior.
- [x] In `AddChoiceButton_Click`, after `editor.AddChoice()` retain the editor and returned choice identity plus a per-add request token. On the UI thread after container realization/layout, confirm the view is attached, `DataContext` is the same editor, the choice is still in `editor.Choices`, and this is the latest relevant add request. Find `ChoiceTextBox` by both name and reference-equal `DataContext`; call `BringIntoView()` and then `Focus()`. Use a bounded layout/dispatcher retry or realization event with cleanup on detach; do not loop indefinitely or sleep. If the context changes or the choice disappears, abandon the callback. Keep legacy behavior for the flag-off path.
- [x] Add actual headless `EntryEditorView.FocusFirstError()` tests for an upper location field and, separately, choice text and target errors below the current choice viewport. Validate the draft to generate each error, invoke the view method, flush layout and dispatcher work, then assert the correct text box/button is focused and its translated bounds are within the relevant viewport(s). Exercise the outer fallback where necessary. Run `dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~EntryEditorViewTests|FullyQualifiedName~EditorFieldErrorTests|FullyQualifiedName~ChoiceEditingTests" --nologo`. All cases pass.

### Task 4: End-to-end verification and flag retirement

- [x] In an acceptance test through a real editor window and composition, exercise flag off and on with a saved book and empty/many-choice drafts. In both states confirm target picking, reorder, remove, save, reopen, cancel book switch with an unsaved draft and footer navigation. In the enabled state assert actual mouse/keyboard add, visible header at top/middle/bottom, and newly focused text. Check the process snapshot survives an opened-book replacement.
- [x] Run the combined component filters and `dotnet test src\tests\Gamebook.Desktop.Tests.Acceptance\Gamebook.Desktop.Tests.Acceptance.csproj --filter "FullyQualifiedName~ChoiceLayoutTests|FullyQualifiedName~FeatureFlagCompositionTests" --nologo`. Record results separately for off and on.
- [ ] On native Windows, check 640×480 and 960×640 and a constrained 320×240 window where supported: empty list, many choices, resizing, scroll position, mouse and keyboard adds, focus, story text, destinations, reorder/remove and footer access. Record actual client bounds and results; don't equate headless checks with native evidence.
- [ ] Only after both states and native acceptance succeed, make the new layout permanent. Remove the `CHOICE_LAYOUT` definition, legacy layout, branching, pending flag guards, environment instructions and flag-specific assertions together; keep tests for permanent layout, interaction and snapshot-independent book switching. Return registry-empty expectations only if no other feature is concurrently registered.
- [ ] Run `dotnet build Gamebook.slnx --nologo`, `dotnet test Gamebook.slnx --nologo`, the focused component and acceptance filters, and `git diff --check`. Confirm no `CHOICE_LAYOUT` references remain in active code/configuration or current opt-in instructions. Record commands, SDK version, counts and native evidence below. Use a short worktree path if Windows path length affects SQLite tests.
- [ ] Mark GBT-008 **Complete** only after all checks pass and link this verification record from the ledger. Otherwise keep it **In progress** or **Blocked** with a reason; retain the temporary flag until verified. Commit only focused verified slices when authorized and include `Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>`.

## Verification record

Automated implementation and verification are complete; GBT-008 remains **In progress** because native Windows acceptance has not been performed. The temporary flag and legacy branch remain until that evidence is recorded.

- `dotnet build Gamebook.slnx --nologo` — passed with 0 warnings and 0 errors.
- `dotnet test Gamebook.slnx --nologo` — passed, 829 tests.
- Focused component filters for `EntryEditorViewTests`, `EditorLayoutTests`, `EditorFieldErrorTests`, `ChoiceEditingTests`, and `FeatureFlagCompositionTests` — passed, 39 tests.
- Acceptance filter for `ChoiceLayoutTests` and `FeatureFlagCompositionTests` — passed, 7 tests.
- `git diff --check` — passed.
- SDK: `11.0.100`.
- Native Windows checks at 320×240, 640×480, and 960×640 — not performed; headless tests are not a substitute for this acceptance gate.
