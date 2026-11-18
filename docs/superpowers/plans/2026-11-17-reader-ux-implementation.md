# Reader UX and Shared UI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task after approval. Steps use checkbox (`- [x]`) syntax for tracking. Read the linked design before execution.

**Goal:** Consolidate common UI in Gamebook.UI, display saved character colours for speakers and mentions, and improve the reader's identity, commands, layout, reading position, startup selection, and feedback.

**Architecture:** Preserve ReaderReducer/ReaderController and immutable reading state. Shared components own UI mechanisms; reader-specific actions, projections, focus/scroll policy, and persistence decisions stay in Gamebook.Desktop. Keep effectful adapters thin and each method at one abstraction level.

**Tech Stack:** .NET 10, Avalonia 12, EF Core/SQLite, xUnit v3, FluentAssertions, centrally managed Bogus/AutoFixture, native Windows UI Automation.

**Spec:** `docs/superpowers/specs/2026-11-17-reader-ux-and-shared-ui-design.md`, including its proposed first reader UX slice.

**Status:** **10/10 implementation and evidence-handoff tasks delivered** on 2026-11-18. The full suite passes 535 tests, the bounded legacy-artifact build/test passes, the final review is resolved, and the native reader/editor probe passes. Human release acceptance remains pending in Task 10; this count does not certify unperformed native/human checks. This is the combined execution order. `2026-11-17-shared-ui-consolidation.md` supplies component detail for Tasks 1–4/10; its five tasks are not additional work to execute twice. `2026-11-17-reader-ux-pass.md` is the assessment checklist feeding baseline and acceptance work, not eight extra implementation tasks. Current evidence: [reader validation](../../reader-ux-validation.md); responsibilities: [shared UI architecture](../../shared-ui-architecture.md).

## Global Constraints

- Extend the existing Gamebook.UI project; add no second UI project or production dependency. Dependencies remain apps → Gamebook.UI → existing Domain/Common. No executable, Application, EF, SQLite, or app view-model reference in Gamebook.UI.
- Preserve schema, default database location, session-only book selection, reducer/history semantics, start-entry persistence and rollback, shutdown cancellation, and session-root disposal. Start selection still saves the configured start; disclose that behavior rather than silently changing it.
- Both `[Name]:` speaker labels and `@[Name]` mentions use each character's saved editor-selected colour. Case-insensitive lookup, Unicode/multiword names, readable unknown-name fallback, literal escaping, and book-local palette isolation are required.
- Do not add bookmarks, durable reading progress, live cross-app colour synchronization, reader character-detail navigation, a general hyperlink system, or new reading preferences in this slice.
- Use pure immutable decisions/projections and existing Result/Option. Use named predicates and enums for behavior choices. Boolean state properties remain derived facts; do not add behavior flags to APIs.
- Centralize dialog creation/hosting. Prefer content sizing, proportional layout, scrolling, and actual working-area constraints; no copied fixed dialog dimensions. Preserve a user-resized reader window during subsequent navigation.
- Use Bogus/AutoFixture for ordinary data and SUT construction; retain intentional grammar, boundary, platform-ID, and expected-copy literals. New Avalonia tests join the existing serial collection and retain real Skia/InterFont headless rendering.
- Runtime verification monitors owned test/app processes, including native test executables, with a 512 MB private-memory watchdog per process and 180-second command budget. A filter matching no tests is not a pass. Never deliberately reproduce the previous multi-gigabyte allocation.
- Use isolated books and wait for builds/copies to finish before launch. Do not change system theme/scaling, select user books for failure tests, overwrite AGENTS.md, reset the checkout, or stage unrelated work.

## Review Focus

1. Rendering a mention of Bob inside Alice's dialogue must use Bob's colour; switching books or restarting after an editor colour save must not retain the wrong palette. **Tests: Task 3.**
2. Modal cancellation/background shutdown must close the actual window on its UI thread and finish before session disposal; ownerless startup errors must still work. **Tests: Tasks 2/4.**
3. Long passages and twenty long choices must remain readable/reachable in a small viewport without hiding navigation. **Tests: Tasks 6/7.**
4. Back/Forward through cycles or converging branches must restore the correct occurrence's viewport; failed loads and colour-only re-rendering must not move it. **Tests: Task 7.**
5. New command/error layers must not swallow candidate-startup failures, initialize a replacement book twice, or silently alter configured-start persistence. **Tests: Tasks 5/8/9.**

## File and Responsibility Map

| Area | Files | Responsibility |
| --- | --- | --- |
| Shared dialogs | Gamebook.UI/Dialogs request/result records, factory, host, message/confirmation controls | Construction, sizing, presentation, close/cancellation lifetime |
| Shared story | Gamebook.UI/Story/StoryLinePresentation.cs, StoryParagraphRenderer.cs; CharacterTextRenderer.cs | Palette-aware speaker/mention rendering |
| Shared operations | Gamebook.UI/Operations/UiOperationRunner.cs, UiOperationOutcome.cs | Generic completion/cancellation/error mechanics |
| Reader actions | Gamebook.Desktop/Services/ReaderActions.cs, ReaderCommands.cs, ReaderActionKind.cs, ReaderNavigationEvents.cs, ReaderBookActions.cs | Commands, guarded orchestration, book-picker effects, app policy |
| Reader presentation | ViewModels/ReaderSessionContext.cs, ReaderStoryProjection.cs, ReaderFeedback.cs | Immutable identity, transcript projection, derived feedback |
| Reader viewport | Services/ReaderViewportPolicy.cs, ReaderViewportCoordinator.cs, ReaderViewportModels.cs | Pure scroll/focus decisions and their UI adapter |
| Verification | Existing desktop test project, src/tests/Invoke-BoundedTests.ps1, docs/reader-ux-review.md, docs/reader-ux-validation.md | Reproducible regression/native evidence |

New reader files are under `src/Gamebook.Desktop/`; shared files under `src/Gamebook.UI/`. Keep unrelated existing files/namespaces in place. Suggested commit subjects below apply only if the implementation's changes can be safely isolated from the dirty baseline; otherwise preserve them uncommitted and record the reason.

## Task 1: Capture Reader Evidence and a Bounded Baseline

**Files:** Create the reader review/validation records and reusable bounded runner if absent; inspect both app composition roots, reader MainWindow, reader view models, existing Domain/Application reader tests, and shared-UI inventory.

**Produces:** A source baseline, fixture matrix, common-UI inventory, and `Invoke-BoundedTests.ps1 -Target <project-or-solution> -Filter <optional-filter> -PrivateMemoryLimitMB 512 -TimeoutSeconds 180`.

- [x] Record exact startup/Open/restart/save-start/cancel behavior and project references. Preserve existing staged/unstaged work; the previous 468-test result is historical, not a fresh baseline.
- [x] Generate isolated fixtures covering branching/cycles, converging paths, long passages/identities, twenty choices, missing targets/start, empty content, distinct character colours, unknown names, and two books sharing a character name.
- [x] Reproduce source-based layout/scroll/command issues with native or templated headless evidence. Record source hypotheses separately. If an assumed defect is not reproducible, ledger the evidence and do not force its proposed behavior change silently.
- [x] Characterize current dialog/modeless cancellation, failure-callback ordering, reader initialization/rollback, and palette behavior. Characterization tests should pass before extraction; new behavior tests in later tasks must first fail.
- [x] Make the runner portable and ownership-aware. Check exit status and nonzero matched-test count; stop/clean only owned process trees on thresholds. Do not depend on another plan's private scratch directory.
- [x] Run `dotnet build Gamebook.slnx --no-restore` and the bounded full suite. Record counts, warnings, viewport, DPI, theme, and memory observations.

**Acceptance:** Baseline and fixtures are reproducible; extraction and UX changes can be assessed independently. Suggested subject: `test: establish bounded reader UX baseline`.

## Task 2: Consolidate Dialog Creation and Lifetime

**Files:** Create `Gamebook.UI/Dialogs/{IWindowFactory,WindowFactory,IDialogHost,DialogHost,MessageRequest,ConfirmationRequest,ConfirmationResult,MessageDialog,ConfirmationDialog}.cs`. Modify reader error/restart services, DialogWindowHost, MainWindow and DesktopComposition; editor dialog factory/service/views and EditorComposition.

**Interfaces:** `IWindowFactory.Create<T>() where T : Window, new()`; `MessageDialog.Configure(MessageRequest)`; `ConfirmationDialog.Configure(ConfirmationRequest)`; `ConfirmationResult.Cancelled = 0, Confirmed`. Host methods: `ShowAsync<TResult>(Window, Window, CancellationToken)`, `ShowMessageAsync(Window, Window?, CancellationToken)`, `ShowConfirmationAsync(ConfirmationDialog, Window?, CancellationToken)`.

- [x] Write failing shared-dialog tests: confirm/cancel/close-X, Enter/Escape, long content at a small working area, visible/invisible/no owner, cancellation from a background thread, and disposal waiting for queued closure.
- [x] Run focused tests through the bounded runner and confirm genuine failures rather than stale binaries/setup errors.
- [x] Implement shared controls, screen-aware factory, and modal/modeless host on the existing ModalDialogOperation. Ownerless fallback and request configuration belong here; finding an app's active owner and deciding business actions do not.
- [x] Migrate both app facades and composition roots. Keep editor save/discard/cancel, colour decisions, validation scope, and reader restart wording/policy in their apps.
- [x] Keep the minimal composition-root fallback usable if DI itself fails. Remove duplicate windows/wrappers only after references and XAML resources have migrated.
- [x] Run dialog/lifetime/startup tests and native repeated open/close/cancel checks for both applications.

**Acceptance:** One authoritative dialog mechanism; no new fixed sizing, unsafe default confirmation, or dependency cycle. Suggested subject: `refactor(ui): share dialog construction and hosting`.

## Task 3: Implement Shared Speaker and Mention Colours

**Files:** Create `Gamebook.UI/Story/{StoryLinePresentation,StoryParagraphRenderer}.cs`; modify CharacterTextRenderer, reader StoryTextBlock/MainWindowViewModel/StoryItemViewModel, editor PreviewParagraphRenderer/EntryPreview/EntryEditorViewModel/PlaytestViewModel and their preview/playtest views.

**Interfaces:** `StoryLinePresentation(string? Speaker, string Text, NameColor? SpeakerColor)`; `StoryParagraphRenderer.Append(InlineCollection, ImmutableArray<StoryLinePresentation>, CharacterPalette, Action<string>? openCharacter = null)`; palette-aware CharacterTextRenderer.Append. Carry Palette as an init property on StoryItemViewModel/EntryPreview and a read-only getter on PlaytestViewModel; default absent snapshots to CharacterPalette.Empty.

- [x] Add failing tests using generated Alice/Bob/Carol-equivalent names with distinct colours: one speaker prefix and two mentions within that speaker's dialogue must each have their own foreground; surrounding text must remain plain.
- [x] Add case-insensitive, multiword/Unicode, unknown/deleted, escaped-literal, multiple-token, and failed-character-load cases. Assert callbacks activate once and do not dispatch FollowEntry.
- [x] Run the tests red, then implement a single shared rendering path. Resolve mention colours from the supplied palette, never from SpeakerColor; colour both plain mention runs and editor callback buttons.
- [x] Migrate all three consumers. Map app models purely into the shared line contract; carry one active-book palette snapshot with those lines. No database queries during rendering and no global palette.
- [x] Add reader integration cases for Back/Forward, restart/reopen after saving an editor colour change, and two books with the same name/different colours. Character data failure retains readable text and functioning navigation.
- [x] Run renderer, reader-colour, preview/playtest, parser and rename regressions; check headless light/dark rendering and native views in the available system theme. Additional native-theme acceptance remains in Task 10.

**Acceptance:** Both speaker labels and explicit mention names use saved editor colours consistently. Live synchronization and reader detail links remain out of scope. Suggested subject: `feat(ui): share palette-aware speaker and mention rendering`.

## Task 4: Consolidate Guarded UI Operations

**Files:** Create `Gamebook.UI/Operations/{UiOperationRunner,UiOperationOutcome}.cs`; modify both UiOperationGuard facades and composition roots.

**Interfaces:** The runner receives `Func<string, CancellationToken, Task> presentErrorAsync`. `RunAsync(Func<CancellationToken, Task> operation, Func<CancellationToken, Task>? onFailure, CancellationToken ct)` returns `UiOperationOutcome.Completed/Cancelled/Failed`.

- [x] Write failing runner tests for success, token-associated cancellation, ordinary failure, presenter cancellation/failure, reader failure-callback order, and shutdown while a dialog is closing.
- [x] Implement the common mechanics with named helpers/predicates; preserve characterized exception ordering and propagate unrelated presenter/failure-hook faults rather than swallowing them.
- [x] Wire app-specific presentation callbacks. Reader startup supplies its existing close-on-failure callback; common code never decides to close an app. Compatibility facades may map Completed to true until callers migrate.
- [x] Run operation, lifecycle, startup, editor save/navigation, and database-switch regressions. Check no independent duplicate busy flags or mode-based dialog services were introduced.

**Acceptance:** Shared mechanics and app policy are independently testable. Suggested subject: `refactor(ui): consolidate guarded operation handling`.

## Task 5: Clarify Reader Identity and Commands

**Files:** Create ReaderSessionContext and the reader action/command files in the map. Modify MainWindow.axaml(.cs), MainWindowViewModel and DesktopComposition; add `ReaderSessionTests.cs`, `ReaderCommandTests.cs` to `src/tests/Gamebook.Desktop.Tests/`.

**Interfaces:** immutable `ReaderSessionContext(string DatabasePath)` exposes BookDisplayName/WindowTitle. ReaderActions owns guarded Start/FollowChoice/Back/Forward/Restart/OpenBook orchestration; ReaderCommands owns ICommand adapters. `ReaderActionKind` names these actions. Events use immutable `ReaderNavigationStarted(Kind, ReadingFrame)` and `ReaderNavigationFinished(Kind, UiOperationOutcome, Before, After)` records, consumed by Tasks 7/9. Expose the current ReadingFrame read-only from the existing reader view model.

- [x] Write failing tests for two book paths, title/footer identity, busy/shutdown availability, restart Cancel/Confirm, shortcut dispatch, and no double initialization of a prepared replacement book.
- [x] Register context from the actual full database path. Show `<book filename> — Gamebook Reader`, plus a trimmed selectable path/footer with the full path available on demand.
- [x] Replace Home with **Restart story** and Open with **Open book…**. Use Ctrl+O, Alt+Left/Right, and Ctrl+R respectively; keep Home/Ctrl+Home for ordinary reading/scroll behavior. A pure shortcut policy returns an Option of ReaderActionKind and ignores unrelated/modified text-editing commands.
- [x] Move command adapters and high-level action sequencing into named reader collaborators; migrate bindings/tests so there is one active UI command authority. Derive availability from reader state, actual operation/busy state, and shutdown.
- [x] Emit navigation events around guarded user actions without moving reducer transitions into UI handlers. Keep candidate preparation failure-propagating: do not wrap it in a guard that swallows an error and marks a candidate ready. A prepared window must not initialize/save its start a second time on Opened.
- [x] Run command, restart, startup, palette and session-switch tests. Use actual input events/native keys to verify shortcut routing and retained focus.

**Acceptance:** Actions name their effects, the active book is identifiable, and existing restart/start persistence semantics remain unchanged. Suggested subject: `feat(reader): clarify book identity and navigation commands`.

## Task 6: Make Story and Choices Responsive

**Files:** Modify reader MainWindow.axaml, StoryTextBlock and reader sizing adapter; add `ReaderLayoutTests.cs`. Use shared WindowSizing/factory, not new runtime pixel sizes.

- [x] Write failing templated layout cases for long prose/identifiers, a twenty-choice entry, a small viewport, and both themes. Assert physical bounds/reachability, not just IsOffscreen.
- [x] Put transcript, ending feedback, and current wrapping choices in one vertically scrollable reading surface. Keep toolbar and status outside it. Give choice buttons wrapping text content, full accessible names, and stable generated automation identities; preserve semantic choice order.
- [x] Make the toolbar wrap at narrow widths. Constrain initial content sizing to the actual working area, allow resizing, and retain a user-resized window size across choice/history operations.
- [x] Preserve existing choice-history styling and theme font metrics. Do not add unreviewed font/zoom preferences or fixed reading-width defaults in this slice.
- [x] Verify every choice can be reached/activated by scrolling and keyboard while navigation remains accessible. Run light/dark layout/choice/routing regressions and inspect native screenshots in the available system theme. Additional native-theme acceptance remains in Task 10.

**Acceptance:** Twenty choices cannot squeeze out the story or hide navigation. Reading order remains narrative → choices. Suggested subject: `feat(reader): make reading and choice layout responsive`.

## Task 7: Preserve Reading Position and Focus

**Files:** Create ReaderStoryProjection and ReaderViewportPolicy/Coordinator/Models; modify reader action event wiring and remove unconditional TranscriptEndAnchor scrolling. Add `ReaderViewportPolicyTests.cs` and `ReaderViewportInteractionTests.cs`.

**Interfaces:** `ReaderStoryProjection.Build(ReadingFrame, CharacterPalette)` returns immutable story items and `Option<int> CurrentPassageStartIndex`. Preserve ReadingFrame.Story's paragraph/spacer/chosen-choice sequence. Key cached viewport snapshots by complete ReadingFrame identity/value, not EntryId alone. `ReaderViewportPolicy.Decide(ReaderViewportTransition)` returns `Keep`, `RestoreOffset`, or `RevealCurrentPassage`; the transition includes action kind, outcome, before/after frames, saved snapshot, and current-passage index. The coordinator alone reads/applies UI offsets/focus.

- [x] Write failing pure policy tests for a long newly entered passage, first start, restart at the same entry, Back/Forward, repeated IDs in cycles, converging branches, failure/cancellation, and palette-only re-rendering.
- [x] Implement the pure projection/current-passage index from trail positions and paragraph/selection counts; do not find boundaries by matching text or IDs.
- [x] Capture offset and semantic focus before actions via NavigationStarted. On successful Start/FollowChoice/Restart reveal the beginning of the current occurrence; for an empty passage reveal its ending/choice feedback. Back/Forward restores a cached viewport, otherwise reveals the current passage. Failed/cancelled actions and palette-only updates keep position.
- [x] Apply decisions after layout through the coordinator, guarded by the expected frame/session and shutdown state. Focus the reading region or a valid saved choice anchor without activating anything; do not steal focus during manual scrolling. Handle already-prepared windows on Opened without restarting them.
- [x] Keep cache session-local, prune snapshots outside current/back/forward reachability, and detach subscriptions on close. A new book gets a fresh cache.
- [x] Run interaction tests and native long-passage/history/cycle journeys; verify the first new paragraph is visible rather than only the transcript end.

**Acceptance:** A reader does not skip the beginning of new text, lose their place through history, or jump after a failed operation. No reducer/persistence change. Suggested subject: `feat(reader): preserve reading position and focus`.

## Task 8: Improve Start Selection Without Changing Persistence Policy

**Files:** Modify `ViewModels/EntryPickerViewModel.cs`, `Views/EntryPickerDialog.axaml(.cs)`, reader dialog facade and MainWindow startup wiring; add `ReaderStartPickerTests.cs` and extend initialization/rollback tests.

**Interfaces:** SearchText, FilteredOptions, HasNoMatches, and existing SelectedOption/CanConfirm; filtering operates on the already-loaded EntryOptions, not per-keystroke database reads.

- [x] Write failing cases for case-insensitive identity search, long identifiers, empty books/results, a hidden selected row, configured start preselection, and missing configured start.
- [x] Replace the fixed-size ComboBox dialog with a content/screen-constrained searchable list, wrapping identities, accessible labels and an explicit empty/no-match message. Remove fixed Width/Height/CanResize=False.
- [x] Preserve initial saved-start preference and existing fallback semantics. Filtering out the selection clears it and disables Start; clearing search does not silently confirm a hidden choice.
- [x] Label the action **Start reading** and explain **Your selection becomes this book's configured starting entry.** Keep the existing save/rollback and initial Cancel/close behavior in this slice; record any proposed session-only start or landing screen separately.
- [x] Route creation/hosting through Task 2. Test Enter/Escape/selection with actual input, including that Enter cannot start with no valid selection and cancellation performs no start write.
- [x] Run reader initialization, failed start/rollback, startup composition and book-switch tests.

**Acceptance:** Users can identify/select a start without clipped IDs or undisclosed persistence changes. Suggested subject: `feat(reader): improve starting-entry selection`.

## Task 9: Expose Loading and Failure Recovery State

**Files:** Create `ViewModels/ReaderFeedback.cs` and its pure presentation mapping; modify reader actions, MainWindow.axaml and error facade. Add `ReaderFeedbackTests.cs` and extend ReaderViewModelBehaviorTests/WindowOperationLifetimeTests.

**Interfaces:** Immutable feedback carries an optional active ReaderActionKind and optional failure notice. Failure recovery uses a named enum (`PathRetained`, `NoStartedPath`, `StateChanged`), derived from before/after frames. Availability/status are projections, not separately writable copies of CanChoose/CanGoBack.

- [x] Write failing tests for visible in-progress state, correct command availability, successful completion, silent cancellation, failed choice/restart, failed replacement, and shutdown with late results.
- [x] Show a nonmodal working indicator/status while an operation is active; keep the current story readable. Disable only unavailable commands/choices through the shared command authority.
- [x] After failure, offer truthful recovery context: only say the reading path is unchanged if a started before/after frame is equal. Do not claim retention before initial start or after an unexpected partial state change. Clear stale feedback on a new action or successful replacement.
- [x] Keep app-specific error wording/recovery in named reader presenters and use shared dialog/operation mechanics. Do not parse SQL strings to decide behavior or move business recovery policy into Gamebook.UI. Keep technical diagnostics in logging rather than new primary-flow UI.
- [x] Preserve failure-propagating candidate preparation and old-root disposal ordering. Failed/cancelled opening keeps the old book, transcript, history, palette, and viewport. Existing startup failure close policy remains explicit until separately redesigned.
- [x] Run failure, cancellation, startup and lifetime regressions; verify native missing-target and invalid-book recovery without losing the active reading session.

**Acceptance:** Busy/failure states are clear, available actions are consistent, and recovery claims match actual retained state. Suggested subject: `feat(reader): expose loading and recovery feedback`.

## Task 10: Cross-App Verification and Evidence Handoff

**Files:** Complete `docs/reader-ux-review.md`, `docs/reader-ux-validation.md`, shared-UI inventory, README, and architecture documentation.

- [x] Recheck project references, neutral DTOs, resources/styles, callback semantics and remaining inline dialog construction. The shared library must not know reader/editor workflow modes.
- [x] Build the solution and run all tests through the bounded runner. Require no new attributable warnings; record the actual test count. Run the legacy-artifact verifier inside the same watchdog if build/resource configuration changed.
- [x] Perform native reader launch/start → long passage → choose → Back/Forward → different branch → ending → restart/cancel → book switch/cancel/failure. Include cycles, twenty choices, palette refresh, missing-target recovery and same-name/different-colour books. Automated lifetime tests cover close during loading; native delayed-load closure remains a release check below.
- [x] Run editor regressions for save/draft protection, placeholder/search/history, colour apply/discard/cancel, preview/playtest, mentions/rename, validation and book-switch cancellation after extraction. Repeat native save/draft protection, search, colour apply/delete-cancel, preview/playtest and mention-to-character navigation.
- [ ] **Release acceptance pending:** native delayed-load closure; complete native editor/keyboard-only checklist; native light theme/higher DPI; actual screen-reader speech, IME/clipboard and representative-reader feedback. Headless light/dark, actual input routing and automation metadata checks are recorded separately. Do not change system settings or mark unavailable human checks complete.
- [x] Record severity, evidence, remaining issues and deferred product decisions. Compare implementation with its captured dirty-checkout baseline, obtain the final whole-change review, and retain evidence needed to separate unrelated work.

**Acceptance:** Both apps use the shared mechanisms; required colours and reader UX scenarios pass; editor behavior and domain/persistence semantics remain compatible. Missing human/native-DPI evidence is reported as pending, not a completed release gate. Suggested subject: `docs: record reader and shared UI validation`.

## Execution Order and Completion Tracking

Execute **1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10**. Do not run the older component/checklist plans as additional projects. Each task records its tests, source range/patch and any ruling in this plan's own ledger. Tasks 5–9 are the proposed initial reader UX slice; approval of this document accepts those concrete behaviors, while the explicitly deferred product features remain outside scope.

Implementation completes when all ten task acceptance criteria pass. Release acceptance additionally requires the recorded native/human checks; automated evidence cannot substitute for unperformed screen-reader, IME, DPI or usability checks.
