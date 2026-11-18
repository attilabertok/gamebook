# Shared UI Consolidation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task after approval. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make both applications reuse concrete UI mechanisms through the existing Gamebook.UI library, including saved character colours for both speakers and mentions, while keeping authoring and reading policies separate.

**Architecture:** Extend Gamebook.UI with focused Dialogs, Story, and Operations components. Application facades translate their own models/intents into neutral presentation contracts. Preserve the existing functional core and effect boundaries.

**Tech Stack:** .NET 10, Avalonia 12, xUnit v3, FluentAssertions, centrally versioned Bogus/AutoFixture. No new production dependency or second UI project.

**Spec:** `docs/superpowers/specs/2026-11-17-reader-ux-and-shared-ui-design.md`.

**Status:** Implemented through Tasks 1–4 of [the integrated ten-task plan](2026-11-17-reader-ux-implementation.md); its Task 10 owns final evidence and remaining acceptance. This is a component reference, not five additional execution groups. See [shared UI architecture](../../shared-ui-architecture.md) and [reader validation](../../reader-ux-validation.md) for delivered responsibilities, tests and native/human limits. The checklists below retain their original design detail; authoritative completion tracking is in the integrated plan.

## Global Constraints

All spec constraints apply: dependency direction remains apps → Gamebook.UI → existing Domain/Common; no app, EF, SQLite, or application-view-model dependency in Gamebook.UI. No schema, start-entry persistence, story-routing, or reader-history changes in this migration. Keep functional transformations pure, delegate mechanics to named collaborators, name compound predicates, use enums for behavior parameters, centralize windows, and prefer content/screen-aware sizing. Preserve cancellation/error ordering and modeless fallback. Use generated ordinary test data and actual input/visual contracts. Preserve the dirty checkout and existing AGENTS.md; commit only changes that can be safely separated from the recorded baseline.

## Review Focus

1. Cancellation must close the actual dialog on the UI thread and wait for closure before an operation/session is released.
2. Ownerless startup/failure dialogs must remain usable when normal composition or the owner is unavailable.
3. Reader failure callbacks must retain their existing ordering; generic shared code must not decide when to close either app.
4. Shared rendering must preserve speaker colours, line breaks, literal escapes, unresolved mentions, and callback meaning without dispatching navigation itself.
5. Migration must not create reverse project references, fixed-size clipping, editor regressions, or changes to reader start configuration.

## Proposed file boundaries

| Unit | Proposed files under src/Gamebook.UI | Responsibility |
| --- | --- | --- |
| Dialog contracts | `Dialogs/MessageRequest.cs`, `ConfirmationRequest.cs`, `ConfirmationResult.cs` | Immutable UI requests and explicit results |
| Creation/hosting | `Dialogs/IWindowFactory.cs`, `WindowFactory.cs`, `IDialogHost.cs`, `DialogHost.cs` | Screen-aware creation and window lifecycle |
| Controls | `Dialogs/MessageDialog.cs`, `ConfirmationDialog.cs` | Message/confirmation content, keyboard semantics, safe default results |
| Story | `Story/StoryLinePresentation.cs`, `StoryParagraphRenderer.cs` | App-neutral line projection and rendering |
| Operations | `Operations/UiOperationRunner.cs`, `UiOperationOutcome.cs` | Generic cancellation/error handling with injected effects |

Existing `ModalDialogOperation`, `WindowSizing`, `CharacterTextRenderer`, commands and lifetime types remain authoritative. Do not rename/move every existing file as incidental cleanup. Organize only touched/new responsibilities.

## Task 1: Pin cross-app behavior and dependency boundaries

**Inspect:** `Gamebook.UI.csproj`, both app projects/composition roots, reader `DialogWindowHost`/guards/error/restart services, editor dialog factory/service/views, and the paired rendering implementations.

**Create:** `docs/shared-ui-inventory.md`; `src/tests/Invoke-BoundedTests.ps1` if no equivalent reusable runner exists. Reuse the existing desktop test project rather than creating another test project solely for extraction.

**Tests:** existing `DialogWindowHostTests.cs`, `WindowOperationLifetimeTests.cs`, `DesktopStartupCompositionTests.cs`, `ReaderStoryColorTests.cs`, `Editor/EditorWindowOperationLifetimeTests.cs`, `Editor/EditorDialogServiceTests.cs`, `Editor/SpeakerPreviewTests.cs`, and `Editor/CharacterTextRendererTests.cs`.

- [ ] Record concrete duplicates, current owner/cancellation/error semantics, project references, and both apps' registered services. Mark policy code that must not move.
- [ ] Add missing behavioral characterization cases before migration: close-X result, invisible/no owner, background-thread cancellation, failure callback ordering, error-presenter failure, and Unicode/escaped mention rendering. First run must pass against the current implementation; distinguish characterization from a new failing feature test.
- [ ] Make bounded verification reproducible outside the editor plan's private workspace. Proposed command: `./src/tests/Invoke-BoundedTests.ps1 -Target Gamebook.slnx -Filter <optional-filter> -PrivateMemoryLimitMB 512 -TimeoutSeconds 180`. Validate exit status and matched-test count; a filter matching no tests is not success.
- [ ] Monitor only owned native test executables/testhosts by path, PID, and start time; terminate their owned trees on threshold. Do not test the watchdog by deliberately allocating gigabytes. Preserve real Skia/InterFont rendering and serial Avalonia collections.
- [ ] Run a baseline build and bounded full suite; record actual counts and existing warnings. Capture a source baseline before product edits.

**Acceptance:** Migration has concrete compatibility tests, a dependency inventory, and reproducible resource-bounded checks. Existing 468-test evidence is historical, not a substitute for a fresh baseline.

## Task 2: Share dialog creation, controls, and hosting

**Create:** the proposed `Gamebook.UI/Dialogs` files listed above.

**Modify:** reader `ErrorDialogService.cs`, `RestartConfirmationService.cs`, `DialogWindowHost.cs`, `MainWindow.axaml.cs`, `DesktopComposition.cs`; editor `Services/IEditorDialogFactory.cs`, `EditorDialogFactory.cs`, `DialogService.cs`, `Views/EditorErrorDialog.cs`, `Views/ConfirmationDialog.axaml(.cs)`, `EditorComposition.cs`. Remove redundant wrappers/views only once all references and resources are migrated.

**Interfaces:** `IWindowFactory.Create<T>() where T : Window, new()`; `IDialogHost.ShowAsync<TResult>(Window, Window, CancellationToken)`; `ShowMessageAsync(Window, Window?, CancellationToken)`; `ShowConfirmationAsync(ConfirmationDialog, Window?, CancellationToken) -> Task<ConfirmationResult>`. App facades supply requests and owner; shared controls do not locate either app globally. `ConfirmationResult.Cancelled = 0`, `Confirmed`.

- [ ] Write failing tests for shared creation/hosting APIs and the spec's exact modal/modeless, close-X, Escape/default-button, screen constraint, and cancellation behaviors.
- [ ] Run the focused tests through the bounded runner and verify failures are caused by missing new APIs, not stale binaries or setup errors.
- [ ] Implement shared request-configured message/confirmation controls, a screen-aware factory using WindowSizing, and a host using ModalDialogOperation. Keep UI-thread dispatch and close-wait semantics centralized.
- [ ] Migrate both facades and composition roots. Reader restart still owns restart wording/decision; editor save/discard/cancel and validation dialogs remain editor-specific and use the shared host/factory.
- [ ] Retain minimal composition-root startup fallback where DI may be unavailable. Do not require the failed container to resolve its own error UI.
- [ ] Run focused dialog/startup/lifetime tests, then both-app smoke checks for repeated open/close and cancellation.

**Acceptance:** Normal dialog creation/lifetime has one authoritative shared mechanism. No inline window construction remains in the migrated high-level services; any startup fallback is explicitly documented. Neither app's workflow policy moves into the library.

## Task 3: Share palette-aware speaker and mention presentation

**Create:** `Story/StoryLinePresentation.cs`, `Story/StoryParagraphRenderer.cs`.

**Modify:** reader `Gamebook.Desktop/StoryTextBlock.cs`, `ViewModels/MainWindowViewModel.cs`, `StoryItemViewModel.cs`, `StoryLineViewModel.cs`; editor `Views/PreviewParagraphRenderer.cs`, `EntryPreviewDialog.cs`, `PlaytestDialog.cs`, `ViewModels/EntryEditorViewModel.cs`, `EntryPreview.cs`, `PlaytestViewModel.cs`, and adapters consuming `PreviewLine.cs`; shared `Gamebook.UI/CharacterTextRenderer.cs`. Retain app-specific records/adapters where removing them would unnecessarily couple app view models to controls.

**Interfaces:** immutable `StoryLinePresentation(string? Speaker, string Text, NameColor? SpeakerColor)`; `StoryParagraphRenderer.Append(InlineCollection, ImmutableArray<StoryLinePresentation>, CharacterPalette palette, Action<string>? openCharacter = null)`; palette-aware `CharacterTextRenderer.Append(InlineCollection, string text, CharacterPalette palette, Action<string>? openCharacter = null)`. Proposed app snapshot adapters: StoryItemViewModel.Palette and EntryPreview.Palette init properties defaulting to CharacterPalette.Empty, and a read-only PlaytestViewModel.Palette getter.

- [ ] Write failing shared-renderer tests for exact speaker prefix/colour, multiple lines, plain prose, Unicode, multiple/escaped/unknown mentions, and optional callback invocation. Add the currently missing behavior first: two mentions with distinct generated palette colours inside another speaker's dialogue; assert each name's foreground separately and assert surrounding text remains uncoloured. Cover case-insensitive lookup and escaped literals that must remain plain.
- [ ] Implement rendering once, delegating mention grammar/rendering to the existing CharacterTextRenderer. Resolve each mention through the supplied palette; do not reuse SpeakerColor for the whole line. Apply the same foreground to callback buttons and plain mention runs. Do not add a second parser or infer navigation from rendered text.
- [ ] Replace both duplicated rendering loops with pure mappings and one shared renderer call. Carry the active-book palette with each immutable presentation snapshot and pass it explicitly in reader, preview, and playtest; no global palette or database calls from rendering. Preserve reader choice styling and editor callback intent at the app boundary.
- [ ] Add integration regressions showing saved editor colours on both reader speakers and mentions, correct colours after Back/Forward and restart, refresh after reopening/restarting following an editor colour save, readable fallback after character-load failure, and no colour leakage when switching between books with the same character name. Use generated ordinary names/colours and deliberate token-syntax literals.
- [ ] Verify no callback leaves readable fallback text; with a callback, activation invokes it once and does not dispatch FollowEntry or mutate history.
- [ ] Run shared rendering, reader colour, editor preview/playtest, and mention interaction tests; inspect both themes in both apps.

**Acceptance:** Reader transcript, editor preview, and playtest render both speaker labels and explicit mention names in the saved colour of the corresponding character. Unknown names and escaped literals remain readable without incorrect colour inheritance. No app view models, rendering I/O, or story-routing semantics are shared/changed. Character-detail UI remains a separate product decision.

## Task 4: Share generic operation/error mechanics

**Create:** `Operations/UiOperationRunner.cs`, `UiOperationOutcome.cs`.

**Modify:** both `UiOperationGuard.cs` facades and composition roots; migrate callers only where it removes duplication without burying app policy.

**Interfaces:** constructor-injected `Func<string, CancellationToken, Task> presentErrorAsync`; `Task<UiOperationOutcome> RunAsync(Func<CancellationToken, Task> operation, Func<CancellationToken, Task>? onFailure, CancellationToken ct)`; outcomes `Completed`, `Cancelled`, `Failed`.

- [ ] Write failing tests for completion; token-associated cancellation without an error; ordinary failure; presenter cancellation/failure; reader onFailure execution/order; and shutdown arriving while a dialog is closing.
- [ ] Implement the shared runner with named helpers/predicates. Preserve characterized exception/cancellation ordering rather than broadening catch blocks or swallowing unrelated failures.
- [ ] Wire app error facades as injected callbacks. Reader startup supplies its own failure action; editor supplies none where existing behavior has none.
- [ ] Keep compatibility facade returns if required by existing callers, mapping Completed to true. New behavior parameters use named enums; do not add flags such as closeOnError or showReaderStyle.
- [ ] Run both-app operation, lifetime, startup, navigation, save, and database-switch tests.

**Acceptance:** The common runner contains only generic mechanics. Reader/editor control flow and error wording stay inspectable in named application collaborators.

## Task 5: Verify integration, boundaries, and reader handoff

**Modify:** `docs/shared-ui-inventory.md`, `docs/editor-architecture.md`, reader review/validation records, and README as appropriate.

- [ ] Confirm neither executable depends on the other and Gamebook.UI has no app/Application/Infrastructure reference added. Check XAML resource URIs, style keys, theme loading, and renamed-type references in both outputs.
- [ ] Build the solution with no new attributable analyzer warnings and run the complete suite through the bounded runner. Run `src/tests/Verify-LegacyProjectArtifacts.ps1` under the same process watchdog if build/resource configuration changed.
- [ ] Repeat native reader startup/restart/error/open-book cancellation and editor save/preview/playtest/validation/pending-colour flows using isolated books. Record actual DPI/theme/viewport and retained-state assertions.
- [ ] Inspect light/dark presentation, long messages and names, a small viewport, unavailable owners, startup composition failure, and repeated modal shutdown. Keep real screen-reader/IME/DPI checks pending until performed.
- [ ] Remove duplicate implementations only after both consumers use the shared authority and all characterization tests remain green. Avoid unrelated directory/namespace cleanup.
- [ ] Document shared-versus-app responsibilities and link reader findings to the reused pieces. Review the final change against the recorded dirty-checkout baseline; do not stage unrelated work.

**Acceptance:** Both applications use the shared mechanisms without changed persistence or routing behavior. The reader-fix plan can consume the shared components without recreating editor-specific dependencies. Approval of this migration alone does not approve a reader redesign.
