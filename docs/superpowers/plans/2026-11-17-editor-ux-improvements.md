# Editor UX Improvements Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make authoring safer and easier by clarifying the active book, persistence state, command scope, navigation, validation, and preview behavior.

**Architecture:** Preserve the functional core and imperative shell demonstrated by `ReaderReducer`, immutable domain state, and `Result`/`Option`. Implement new parsing, indexing, projections, and workflow decisions as pure transformations; keep I/O, Avalonia binding mutations, and lifecycle coordination at existing boundaries. Ship the tasks as incremental, independently reviewable changes.

**Tech Stack:** .NET 10, C#, Avalonia 12, EF Core/SQLite, xUnit v3, FluentAssertions, Avalonia.Headless.

**Spec:** The UX review in the conversation, captured as proposed behavior and acceptance criteria below. This is a planning deliverable; proposed design decisions remain reviewable before implementation.

## Implementation Status

Tasks 1–8B (11 task groups) are implemented and automatically verified. Task 9 remains in progress: build, 468 tests, documentation, and native Windows authoring, placeholder/search, validation navigation, book-switch cancellation, guarded workflow, and mention-keyboard checks at 100% scaling pass. Both system/dark and light presentations were inspected, including twenty choices at a small viewport. Remaining acceptance work includes native 150%/200% scaling, screen-reader announcements, real IME input, and representative-author feedback. Detailed step boxes below are the original execution checklist; commits were intentionally deferred to preserve the pre-existing dirty checkout. See `docs/editor-ux-validation.md` for evidence and outstanding checks.

## Global Constraints

- Preserve the database schema, default database location, and session-only database selection behavior.
- Preserve save/discard/cancel protection, operation serialization, cancellation, and service-provider disposal on window replacement.
- Use existing production libraries and controls; add no UI framework or production dependency. Per the author's follow-up, use Bogus and AutoFixture as centrally versioned test-only dependencies for ordinary generated data and SUT construction.
- Follow `AGENTS.md`, `.editorconfig`, and existing test helpers under `src/tests/Gamebook.Desktop.Tests/Editor/`.
- Changes must remain keyboard-operable and usable at 100%, 150%, and 200% Windows display scaling.
- No autosave, graph editor, identifier renaming, or general-purpose undo system in this scope.
- Existing reader behavior and story semantics remain authoritative for playtesting.
- Functional style is a requirement for every task: follow the architecture and review gate below; do not move new business rules into event handlers or mutable view models.
- Keep a consistent abstraction level within each workflow. Delegate rendering, control construction, tree-selection mechanics, and pure projections to named collaborators; see `docs/editor-architecture.md` for the implemented boundaries.
- Extract compound conditions into named predicates expressing the domain or interaction rule (for example, `CanEditEntry`, `ShouldRefreshCharacterReferences`, `IsReferenceTo`). Keep predicates pure; do not hide mutations or awaited effects in a boolean helper. Prefer a pure pattern-matching decision function for multiway rules such as keyboard shortcuts. Simple null/type checks can stay inline.
- Use named enums for behavior/configuration parameters, such as `SaveVisibility.Show`, `AfterSaveAction.CreateNextEntry`, `PlaceholderCreation.Disabled`, and `HexTextUpdate.Preserve`. Keep boolean properties/predicate results for facts; avoid positional boolean behavior flags in new or touched APIs.
- Prefer content sizing, proportional grids, stretching, and scrolling over fixed control/window dimensions. Clamp content-sized windows to the actual screen working area through a shared sizing policy; retain explicit sizes only for meaningful visual affordances such as colour swatches/splitters. Validate different viewports rather than assuming a resolution.
- Use shared AutoFixture customizations and locally seeded Bogus generators for valid arbitrary domain data and SUTs. Keep parser syntax, expected user-facing copy, and intentional boundary values explicit and named; avoid arbitrary repeated literals in behavioral tests.
- All editor dialog operations go through `IDialogService`. Inject `IEditorDialogFactory` for concrete window creation; handlers/view models must not instantiate dialogs. Keep the draft-confirmation interface as a delegating compatibility adapter. Preserve modal ownership, cancellation acknowledgement, and shutdown tracking. The startup failure window remains a composition-root fallback, since normal application services may be unavailable then.

## Functional Architecture and Style Gate

**Reference implementations:** `src/Gamebook.Domain/ReaderReducer.cs`, `src/Gamebook.Domain/Foundation/Result.cs`, `Option.cs`, `src/Gamebook.Application/Authoring/GamebookValidation.cs`, and `src/Gamebook.Domain/SpeakerTagParser.cs`. Follow their separation of pure calculation from effects, immutable values, pattern matching, and existing result/option composition. Preserve normal C# readability; a local loop or guard clause is not by itself an architectural regression.

### Pure Core

- Represent new snapshots, creation contexts, reference occurrences, and workflow states as immutable records/value types and immutable collections. Do not expose mutable index dictionaries, lists, or shared builders.
- Keep mention parsing, reference extraction/grouping, search matching, location inheritance, validation scope decisions, and display-state derivation deterministic: explicit inputs in, values out, no UI/DB/service calls or property notifications.
- Compose expected success/failure with existing `Result<T, TError>.Map`, `.Bind`, and `.Match`; model new optional domain/application values with `Option<T>`. Do not unwrap results into null sentinels, `.Value` chains, or exceptions for ordinary invalid input/missing references.
- Use pattern matching and named transformations for state transitions. Where a new workflow has several interdependent states, model explicit state/message/effect variants and a pure update function, following `ReaderReducer`. Do not accumulate overlapping flags such as saving+saved+failed or create a second reader reducer for playtesting.
- Derive `CanSave`, counts, filtered groups, and status copy from authoritative state. Avoid independently writable copies that can diverge. Keep UI adapter properties required by Avalonia, but do not make them the source of business truth.
- Local mutation inside a private parser/index builder is acceptable when it simplifies or improves a measured hot path, provided inputs remain unchanged and the result is immutable. Do not force expensive LINQ pipelines or introduce a functional library merely for appearance.

### Effect Boundaries

- Application methods load/save through existing store interfaces and pass immutable snapshots into pure transformations. EF mutation/transactions stay in Infrastructure; never put EF or Avalonia dependencies in the pure core.
- Window handlers and commands only translate user actions, invoke existing guarded orchestration, and apply returned presentation state. Keep `async`/`await`, cancellation, operation gates, and disposal in this shell; do not hide side effects inside LINQ projections.
- `ObservableCollection`, `INotifyPropertyChanged`, focus changes, rendering controls, and generation counters remain presentation/lifecycle adapters. Reuse established adapters instead of rewriting existing working code or converting the whole editor to a new framework.
- A failed/cancelled effect leaves the prior immutable state intact unless an explicit transition defines otherwise. Publish complete result snapshots at the boundary; reject stale results before applying them.

### Per-Task Verification and Review

Each task's existing test/commit steps also require the following:

- [ ] Unit-test the new pure transformation/decision independently of Avalonia and the database. Assert equal inputs give equal outputs, inputs are unchanged, and typed failure/absence cases are handled. Use example-based xUnit tests; no new property-testing dependency is required.
- [ ] Test effect execution separately with existing fakes: Save failure must not trigger validation/playtest, cancelled navigation must not publish new selection, and obsolete loads must not replace current state.
- [ ] Inspect the diff for new shared mutable state, result-to-null conversions, duplicated derived state, and business logic added to `.axaml.cs`. Resolve architectural drift before accepting the task; a passing UI test alone does not satisfy this gate.
- [ ] Document any necessary local-mutation or boundary exception in the task's change description, with its reason. No blanket ban on `if`, `foreach`, or `async`; the gate concerns observable mutation and effect placement.

**Concrete task applications:** Tasks 1–2 derive status/validation decisions from immutable state; Task 4 uses pure search projections; Task 5A uses a pure creation-context transformation; Task 6 returns structured validation values; Task 7 reuses the reader core; Tasks 8A–8B use pure reference/mention parsers and immutable index snapshots. Existing lifecycle and navigation services remain the effect runners.

## Approach and Delivery

Use incremental improvements within the current architecture. A full shell redesign would increase regression risk around modal dialogs and database switching. Cosmetic changes alone would leave the save/validation mismatch unresolved.

Deliver three milestones: **A: trustworthy state and actions** (tasks 1–3); **B: efficient authoring** (tasks 4–6); **C: preview, characters, and usability verification** (tasks 7–9). Execute sequentially because later tasks consume shared command and search state.

**Follow-up scope, 2026-11-17:** The author confirmed repeated copy/paste concerns the Act/Chapter/Scene fields, not headings inside prose. Task 5A below is part of milestone B and runs before Task 5. No separate display-title model or schema migration is needed to address this problem.

## Review Focus

1. Failed/cancelled saves must never display Saved or allow Save-and-validate to proceed (tasks 1–2).
2. Cancelled or failed database switching must retain the original book context and draft (task 1).
3. Filtered-out entries and cancelled navigation must not silently replace the current draft (task 4).
4. Late asynchronous results must not update a closed/replaced window or a different entry (tasks 2, 4, 7).
5. Long identifiers, many choices, empty books, and high scaling must leave essential actions accessible (tasks 5, 8–9).

## Task 1: Book Identity and Save Feedback

**Modify:** `src/Gamebook.Editor/EditorComposition.cs`, `MainWindow.axaml`, `MainWindow.axaml.cs`, `ViewModels/MainWindowViewModel.cs`, `ViewModels/EntryEditorViewModel.cs`, `Services/EditorDraftConfirmationService.cs`, and its interface/call sites.

**Create:** `src/Gamebook.Editor/ViewModels/EditorSessionContext.cs` and `src/tests/Gamebook.Desktop.Tests/Editor/EditorSessionStatusTests.cs`.

**Interfaces:** Inject an immutable `EditorSessionContext(string DatabasePath)` into the editor shell at composition time. Expose `BookDisplayName`, `DatabasePath`, `WindowTitle`, `SaveStatusText`, `IsSaving`, and `CanSave` from the shell view model. Derive unsaved state from `EntryEditor.IsDirty`; do not create a second dirty tracker.

- [ ] Write regression tests: default/opened/new database paths yield correct titles; dirty edits show Unsaved changes; save-in-progress shows Saving…; only successful persistence shows Saved; failed/cancelled saves retain dirty state. Cancelled switching retains the original context.
- [ ] Run `dotnet test src/tests/Gamebook.Desktop.Tests --filter "FullyQualifiedName~EditorSessionStatusTests"` and confirm the new behavior is initially absent.
- [ ] Register the resolved full database path for both default and explicit database composition. Bind title to `<filename> — Gamebook Editor` and show the full path in a selectable Book details surface and tooltip. Avoid displaying connection strings.
- [ ] Add a persistent entry status area. Gate Save on dirty state and editing availability, with the existing save gate retained. Include the entry identity, or New entry, in unsaved-change prompts.
- [ ] Run the focused tests plus existing `EditorStartupCompositionTests` and `EditorWindowOperationLifetimeTests`; commit as `feat(editor): show book identity and save status`.

**Acceptance:** Authors can identify the book and persistence state without clicking Save or navigating away. Switching failures do not relabel the existing window.

## Task 2: Explicit Validation Scope and Useful Results

**Modify:** `MainWindow.axaml.cs`, `ViewModels/MainWindowViewModel.cs`, `ViewModels/ValidationResultsViewModel.cs`, `Views/ValidationResultsView.axaml`, `Services/IDialogService.cs`, and `Services/DialogService.cs` under `src/Gamebook.Editor/`.

**Create:** `Services/ValidationDraftDecision.cs` with `SaveAndValidate`, `ValidateSavedVersion`, `Cancel`; `src/tests/Gamebook.Desktop.Tests/Editor/EditorValidationWorkflowTests.cs`.

**Interfaces:** Add `Task<ValidationDraftDecision> ConfirmValidationScopeAsync(Window? owner, CancellationToken ct)` to the dialog service. Existing `ValidateGamebookAsync` remains the persisted-content validation operation; the window coordinates scope selection before calling it.

- [ ] Test all three dirty-draft decisions, clean-draft validation without prompting, failed Save-and-validate, cancellation, and database/window disposal during validation. Assert Validate saved version neither saves nor discards the draft.
- [ ] Run the new test class to confirm failures, then implement the scope decision inside the existing guarded operation. Stop immediately if saving returns false.
- [ ] Label results with the book name and `Saved content`; when applicable, add `Unsaved changes were not included`. Show `No issues found` for an empty report and counts by severity otherwise.
- [ ] Explain in the start-entry picker that selection sets the book's start entry. Preserve cancellation without configuration changes. Add severity filtering and ensure entry navigation still uses existing draft protection.
- [ ] Test empty reports, counts/filters, start-selection cancellation, and opening a result; run the workflow tests and `ValidationResultsViewModelTests`; commit as `fix(editor): make validation scope explicit`.

**Acceptance:** Validation cannot silently imply that an unsaved correction was checked. A successful empty report is distinguishable from an unpopulated screen.

## Task 3: Contextual Commands and Keyboard Support

**Modify:** `MainWindow.axaml`, `MainWindow.axaml.cs`, `Services/EditorNavigationService.cs`, `Views/CharactersView.axaml`.

**Create:** `src/tests/Gamebook.Desktop.Tests/Editor/EditorCommandTests.cs`.

**Interfaces:** Make navigation availability observable through the existing service, forwarding `CanGoBack` and `CanGoForward` to shell bindings. Add a single shared command path per entry action so keyboard and button invocation use identical guards.

- [ ] Test history availability after navigation, branching history, deletion/reload, and cancelled navigation. Test that hidden entry actions cannot be invoked through shortcuts from Characters.
- [ ] Run the tests to confirm failures. Move Open book… and New book… into a File menu and keep Validate book available at book scope. Put entry actions within Entries; keep Rename and Apply colour within Characters.
- [ ] Use explicit labels: New entry, Delete entry, Preview entry, Open target, Apply colour, Revert colour. Disable unavailable Back/Forward and boundary reorder actions.
- [ ] Add Ctrl+S for entry save, Ctrl+N for new entry, Ctrl+O for open book, and Alt+Left/Right for entry history. Scope entry shortcuts to Entries and show shortcuts in menu labels/tooltips. Do not bind unmodified Delete globally.
- [ ] Run command tests, `EditorNavigationTests`, and `CharactersViewTests`; commit as `feat(editor): scope commands to the active workspace`.

**Acceptance:** Every enabled command visibly identifies its target. Characters does not expose a misleading entry Save button.

## Task 4: Searchable Entry Navigation and Target Selection

**Modify:** `ViewModels/MainWindowViewModel.cs`, `ViewModels/TargetPickerViewModel.cs`, `ViewModels/TargetPickerOption.cs`, `ViewModels/EntryEditorViewModel.cs`, `MainWindow.axaml`, `Views/TargetPickerDialog.axaml`.

**Create:** `src/Gamebook.Editor/ViewModels/EntrySearchItem.cs`, `src/tests/Gamebook.Desktop.Tests/Editor/EntrySearchTests.cs`.

**Interfaces:** `EntrySearchItem` carries `EntryId`, a normalized first-prose excerpt capped at 120 characters, and `IsPlaceholder`. Populate from the existing entry-loading store path used by the tree; do not query once per search keystroke. Target picker consumes the same projection. Validation filters use the latest report and expose whether it is stale.

- [ ] Test case-insensitive ID/prose matching, whitespace-only input, long excerpts, empty results, placeholders, and validation-issue filtering. Assert navigation cancellation restores the actual selected entry.
- [ ] Run the focused tests to confirm failures. Add search above the tree, with a flat results list showing identity and excerpt while searching. Preserve tree expansion when clearing search.
- [ ] Add All entries, Placeholders, and Validation issues filters. Before a report exists, explain that validation is required. Mark reports stale after persisted entry/character/start changes and offer revalidation.
- [ ] Show excerpts and an explicit No matching entries state in the target picker. Prefill placeholder Act/Chapter/Scene from the source entry, leaving the new code blank; preserve duplicate/invalid-target errors.
- [ ] Refresh the projection after save, placeholder creation, deletion, and book replacement. Discard results belonging to a replaced session. Run search and existing choice/navigation tests; commit as `feat(editor): search entries by identity and prose`.

**Acceptance:** Authors can find a destination by remembered text and identify incomplete entries without expanding every branch.

## Task 5A: Create Chapters and Entries Without Repeating Location Fields

**Observed current flow:** `MainWindowViewModel.NewEntry()` clears the selected entry and calls `EntryEditorViewModel.NewEntry()`, which blanks all four identity fields. Tree selection only handles nodes with an `EntryId`; chapter/scene branches do not establish a creation location. Branch records carry labels/children but no typed ancestor context. The tree groups persisted entries; chapters and scenes are not independently persisted objects. Placeholder creation also starts with blank location fields.

**Recommended flow:** Select a location once, create entries within it, and enter only each new entry's code and prose. Create a chapter or scene by preparing its first entry, with clear feedback that the branch is persisted when that entry is saved. Do not silently create empty story entries or promise persistent empty chapters.

**Modify:** `ViewModels/EntryTreeNodeViewModel.cs`, `ViewModels/MainWindowViewModel.cs`, `ViewModels/EntryEditorViewModel.cs`, `ViewModels/TargetPickerViewModel.cs`, `MainWindow.axaml`, `MainWindow.axaml.cs`, `Views/EntryEditorView.axaml`, and `Views/TargetPickerDialog.axaml` under `src/Gamebook.Editor/`.

**Create:** `src/Gamebook.Editor/ViewModels/EntryCreationContext.cs`, `src/tests/Gamebook.Desktop.Tests/Editor/EntryCreationFlowTests.cs`. Extend `EntryEditorViewModelTests`, `EditorNavigationTests`, and `ChoiceEditingTests`.

**Interfaces:** An immutable `EntryCreationContext` carries `Option<ActId> Act`, `Option<ChapterId> Chapter`, and `Option<SceneId> Scene`; pure factory/transition functions enforce that descendants cannot exist without ancestors. Add this context to every tree node; never recover ancestry by parsing rendered labels. Expose `SelectedCreationContext` separately from `SelectedEntryId`. Add `NewEntry(EntryCreationContext context)` to both relevant view models while retaining parameterless empty initialization for startup/tests. Pass context into placeholder initialization; keep its target code blank. Convert to editable text only in the view-model adapter.

- [ ] Write tests for selecting Act, Chapter, Scene, and Entry nodes: inherited values are respectively Act only, Act+Chapter, all three, and all three. Branch selection updates the next-creation destination without replacing the open draft. Cancelled leaf navigation restores both tree selection and creation context.
- [ ] Write tests that New entry retains the selected location but clears code, prose, choices, and prior errors. After saving an entry, the next New entry reuses its location. Capture the destination before the dirty-decision dialog so a save/refresh cannot change the intended destination. Cancellation changes neither draft nor destination.
- [ ] Write tests for New chapter inheriting only Act; New scene inheriting Act+Chapter; empty-book creation; identical chapter names in different acts; identical scene names in different chapters; duplicate full entry identity; and book replacement resetting all location options/context. Run `dotnet test src/tests/Gamebook.Desktop.Tests --filter "FullyQualifiedName~EntryCreationFlowTests"` to confirm the missing behavior.
- [ ] Implement branch context and display `New entries will be created in: <path>` when a branch is selected while another entry remains open. Use the explicit tree selection as destination; with no selection, use the current entry's location; with neither, show the empty location form. Do not silently reuse context from another book.
- [ ] Provide New entry here, New scene…, and New chapter… through visible creation actions and equivalent tree context-menu actions. New chapter asks for Chapter under the inherited Act; New scene asks for Scene under the inherited Act/Chapter. Obtain missing ancestors in the same compact location form. Let users pick existing ancestors from searchable, editable selectors, scoped to the parent. A changed parent clears invalid descendant selections.
- [ ] For New chapter/scene, confirm the location, then open the first-entry draft with that location prefilled. Show `This chapter/scene will appear after you save its first entry`. On name collision offer Use existing chapter/scene rather than pretending another group was created. Do not write anything merely by opening or cancelling this flow.
- [ ] Show the location as a breadcrumb with Change location for new drafts. Existing entry identities remain read-only. Keep entry code explicit; do not assume codes are numeric or automatically create story links. Focus Code for New entry here; after code entry, Tab leads to prose. Location setup must not duplicate prior prose or choices.
- [ ] Add Save and new entry as a secondary authoring action. Successful save opens the next blank entry at the just-saved location and focuses Code; failure/cancellation leaves the original draft intact. Protect against double invocation through the existing operation/save guards. A newly prepared draft's initial location is its clean baseline; typed changes still activate existing draft protection.
- [ ] Prefill placeholder creation from the source draft's location, including a newly chosen unsaved location. Selecting an existing target must not overwrite its actual location. Keep placeholder persistence explicit and retain duplicate-target handling.
- [ ] Run the new flow tests plus existing navigation, entry-editor, and choice tests. Manually create one new chapter and five entries across two scenes: Act is entered/chosen once; Chapter once; each Scene once; no repeated location copy/paste is needed. Verify Cancel/failed Save loses no authored prose. Commit as `feat(editor): create entries within the selected chapter and scene`.

**Acceptance:** Repeated entry authoring requires a new code and text, with location inherited. Creating a new chapter no longer requires assembling the same full path on every entry. Authors can distinguish the location of the open entry from the destination for the next one.

**Dependencies:** Task 3 supplies guarded actions; Task 4 supplies refreshed entry data for location options. Task 5 uses this task's creation context instead of implementing separate prefill logic. No database migration, chapter rename, bulk move, or prose-heading generation is included.

## Task 5: Writing Layout, Identity, and Choice Editing

**Modify:** `MainWindow.axaml`, `Views/EntryEditorView.axaml`, `Views/EntryEditorView.axaml.cs`, `ViewModels/EntryEditorViewModel.cs`, `ViewModels/ChoiceDraftViewModel.cs`, and new-entry initialization in `MainWindowViewModel.cs`.

**Test:** Extend `ChoiceEditingTests.cs`, `EntryEditorViewModelTests.cs`, and add `EditorLayoutTests.cs` under `src/tests/Gamebook.Desktop.Tests/Editor/`.

- [ ] Reuse Task 5A's creation-context tests and interfaces; do not add a second inheritance mechanism. Test first/last choice reorder availability and text preservation across reorder.
- [ ] Run behavioral tests to confirm failures. Replace existing-entry identity fields with a compact breadcrumb; keep the editable four-field form for new entries.
- [ ] Use a resizable navigation pane, initial width 260 DIPs with minimum 180. Give writing the remaining width. Make prose and choices reachable with vertical scrolling, retaining a visible command/status area outside the scroll region.
- [ ] Change choices to two-row cards: wrapping text above, wrapping target and actions below. Cap target display width and expose full identity via tooltip. Focus a new choice's text field after Add; maintain sensible focus after Remove.
- [ ] Verify controls remain within viewport at a 960×640-DIP window with 20 choices and long identifiers. Test representative headless layout bounds, then manually check resizing and scrolling. Run choice tests; commit as `feat(editor): improve writing and choice layout`.

**Acceptance:** Choices cannot push Save or error feedback out of reach; narrow windows retain a usable prose editor.

## Task 6: Field-Level Errors and Authoring Guidance

**Modify:** `ViewModels/EntryEditorViewModel.cs`, `ViewModels/ChoiceDraftViewModel.cs`, `Views/EntryEditorView.axaml`, `Views/EntryEditorView.axaml.cs`, and the application draft-validation mapping if structured field information is missing.

**Create:** `src/Gamebook.Editor/ViewModels/EditorFieldError.cs`; extend `EntryEditorViewModelTests.cs` and `ChoiceEditingTests.cs`.

**Interfaces:** `EditorFieldError(string FieldKey, string Message, int? ChoiceIndex)` identifies identity fields, prose, and individual choice fields. Keep database/global failures in `ErrorMessage`. Derive messages from domain/application validation rules rather than duplicating their limits.

- [ ] Test multiple invalid fields, missing targets, changed choice order, duplicate entry IDs, error clearing after correction, and a database save failure. Assert prose/choices remain untouched on failure.
- [ ] Run tests to confirm failures. Map validation issues to inline errors plus a concise summary. On failed save focus/scroll to the first invalid control; identify fields with text and visual styling rather than colour alone.
- [ ] Add persistent labels/accessibility names, including Move choice up/down. Add prose help: `[Name]: dialogue` and `Separate paragraphs with a blank line`. Explain unknown speakers and provide a route to Characters.
- [ ] Add empty states for an empty book and no selected character. Keep Create your first entry reachable without a selection. Run focused tests; commit as `feat(editor): guide authors through validation errors`.

## Task 7: Separate Entry Preview from Playtesting

**Modify:** `Services/DialogService.cs`, `Services/IDialogService.cs`, `MainWindow.axaml.cs`; add `Views/EntryPreviewDialog.axaml(.cs)`, `Views/PlaytestDialog.axaml(.cs)`, and `ViewModels/PlaytestViewModel.cs` under `src/Gamebook.Editor/`.

**Test:** Extend `DeleteAndPreviewTests.cs`, `SpeakerPreviewTests.cs`; create `EditorPlaytestTests.cs` under `src/tests/Gamebook.Desktop.Tests/Editor/`.

**Interfaces:** Entry preview displays a snapshot of the current draft and returns an optional explicit Edit target request. Playtest consumes saved content using existing reader controller/reducer composition and returns an optional entry ID through Edit this entry. No playtest navigation mutates the editor draft, stored start entry, or editor navigation history.

- [ ] Test that Preview entry includes unsaved prose/choices and labels itself Draft preview. Clicking an explicit Edit target action may navigate only after the modal closes through existing draft protection.
- [ ] Test saved playtest choices/back/restart remain inside the dialog; missing targets, character-load failure, close/cancellation, and disposal are handled without affecting the editor. Test that stored start configuration is unchanged.
- [ ] Run tests to confirm failures. Replace implicit preview-choice-to-editor navigation with visibly separate actions. Add Playtest from here for persisted entries; for a dirty draft offer Save and playtest, Playtest saved version, Cancel. New unsaved entries require successful save.
- [ ] Reuse the reader's rendering/state semantics without invoking startup workflows that write configuration or seed data. Show the current entry and saved-content scope. Edit this entry closes the modal and then navigates through existing guards.
- [ ] Run preview, speaker, playtest, navigation, and operation-lifetime tests; commit as `feat(editor): separate preview from saved story playtesting`.

**Acceptance:** Following a story choice no longer unexpectedly leaves preview and opens the authoring form.

## Task 8: Character Feedback and Accessible Colour Preview

**Modify:** `Views/CharactersView.axaml`, `ViewModels/CharacterItemViewModel.cs`, `ViewModels/CharactersViewModel.cs`, and character-selection/tab/close guard call sites.

**Test:** Extend `CharactersViewTests.cs`, `CharactersViewModelTests.cs`, `ColorEditorViewModelTests.cs`.

- [ ] Test pending colour state, invalid hex input, successful/failed Apply, Revert, selection change, tab change, and close/book replacement. Preserve pending edits until the user explicitly applies or discards them; cancellation must retain the previous selection.
- [ ] Run tests to confirm failures. Use Apply colour / Discard colour / Cancel when a pending colour would be lost through selection or book/window replacement. Label rename separately as an immediately persisted action. Preserve existing entry-draft guards.
- [ ] Add a sample `[Character]: Example dialogue` rendered against the actual reader background, using the pending colour. Label it Preview; show Applied/Unapplied state using text. Warn about poor readability without blocking persistence.
- [ ] Allow RGB controls to wrap, make character details scrollable, and add a character-list search for name matching. Explain how the exact character name is used in prose.
- [ ] Verify empty lists, long names, dark/light themes, and 200% scaling. Run character tests; commit as `feat(editor): clarify character colour editing`.

## Task 8A: Character Reference Index and Entry Navigation

**Follow-up request:** Selecting a character should reveal scenes containing references to that character, with direct access to relevant entries. Explicit inline mentions are a related proposed extension (Task 8B). Whether ordinary unmarked name matches should also be included remains a user preference; do not treat heuristic text matches as confirmed references.

**Current support:** `CountCharacterLinesAsync` counts case-insensitive `[Name]:` speaker lines using `SpeakerTagParser`; it returns a total without locations. `IGamebookStore.LoadEntries` already supplies prose and full entry identities. No separate scene entity exists: group by the complete Act/Chapter/Scene tuple, never by scene label alone.

**Modify:** `src/Gamebook.Application/Authoring/EditorAuthoringService.cs`, `src/Gamebook.Editor/ViewModels/CharactersViewModel.cs`, `Views/CharactersView.axaml(.cs)`, and `MainWindow.axaml(.cs)`.

**Create:** `src/Gamebook.Application/Authoring/CharacterReference.cs`, `CharacterReferenceIndex.cs`, `src/Gamebook.Editor/ViewModels/CharacterReferencesViewModel.cs`; tests `CharacterReferenceIndexTests.cs` under `src/tests/Gamebook.Application.Tests/Authoring/` and `CharacterReferenceNavigationTests.cs` under `src/tests/Gamebook.Desktop.Tests/Editor/`.

**Interfaces:** Application reference records carry character name, full `EntryId`, zero-based paragraph/line position, kind (Speaker or Mention), and excerpt. `CharacterReferenceIndex.Build(IEnumerable<Entry> entries)` produces an immutable character-to-reference lookup. Add `LoadCharacterReferencesAsync(CancellationToken ct)` to the authoring service, returning `Result<ImmutableArray<CharacterReference>, EditorError>` from one saved-entry load. Editor projections group the selected character's references by full scene key and then by entry.

- [ ] Test case-insensitive speaker matching, repeated references within an entry, multiple paragraphs, identical scene names under different ancestors, unknown names, empty books, and excerpt truncation. Count distinct scenes and entries separately from reference occurrences.
- [ ] Run the new application test class to confirm failures. Build all character references in a single pass over saved prose. Reuse `SpeakerTagParser` semantics; add explicit mention occurrences only after Task 8B. Do not run one full-book scan for each selected character.
- [ ] Add a Referenced in panel beside/below character details, with `Saved content`, scene/entry counts, expandable Act → Chapter → Scene groups, and entry rows with code, kind, excerpt, and Open entry. Provide loading, no references, failure/retry, and stale states. Keep the existing character editor accessible when results are long.
- [ ] Route Open entry through `EditorNavigationService.NavigateToAsync` and existing dirty-draft decisions. Switch to Entries only after successful navigation; expand/reveal the entry in the tree. Preserve the selected character and index position when returning to Characters. A failed load or cancelled save must leave the current tab, draft, and selection intact.
- [ ] Refresh/invalidate after entry save/delete and character rename/delete; palette-only changes do not require rescanning prose. Cancel obsolete loads when the book changes and ignore late results after character selection changes. Index errors must not block character editing. A dirty entry remains excluded and is called out explicitly.
- [ ] Test save/discard/cancel navigation, pending character-colour decisions from Task 8, failed target load, rapid character changes, rename, deletion, book replacement, and stale-index refresh. If the target entry no longer exists, refresh the index and explain the missing entry without opening a different one.
- [ ] Run application reference tests and editor character/navigation tests. Manually locate a character across two acts with identically named scenes and verify each entry opens correctly. Commit as `feat(editor): index character references by scene and entry`.

**Acceptance:** Selecting a character exposes an accurate, navigable index of saved speaker references (and explicit mentions once supported), without conflating scene names or losing drafts. Ordinary name occurrences, if requested, are separately labelled Possible text matches and never change story text automatically.

## Task 8B: Proposed Inline Character Mentions

**Design proposal for review:** Typing `@` in prose opens a filtered character chooser. Up/Down selects, Enter/Tab inserts, Escape dismisses. Existing text is untouched until selection is confirmed. Support spaces and Unicode names; do not hijack normal clipboard operations or IME composition. A plain `@` remains valid prose.

**Proposed storage:** Serialize a selected reference as `@[Character Name]` in existing paragraph text; current names already disallow square brackets. Parse this as a typed character reference, render its visible name, and index it separately from Speaker references. Reserve `@@[Name]` as a literal escaped token. This name-based representation follows current speaker identity semantics; stable character IDs and independent link labels would require a separate schema/design decision if later needed.

**Files:** Create `src/Gamebook.Domain/CharacterMentionParser.cs` and domain parser tests; add shared inline rendering support under `src/Gamebook.UI/`; modify editor prose input/completion, `CharacterReferenceIndex`, `GamebookValidation`, reader story rendering, and editor preview rendering. Extend infrastructure character-rename handling and tests so tokens and speaker tags update atomically. Locate the actual reader rendering control before implementation; do not add a second divergent rendering grammar.

- [ ] Test multiword/Unicode names, case-insensitive lookup, multiple tokens, literal escapes, email-like text, malformed/unclosed tokens, unknown/deleted characters, and mentions inside dialogue. Include existing plain-prose fixtures to prove backward compatibility.
- [ ] Add completion without replacing the plain multiline text editor with a rich-text framework. Filter from the active book's character catalogue; keep focus in prose and replace only the active completion span. Provide Insert character reference as a discoverable keyboard/menu alternative.
- [ ] Render tokens consistently in reader, draft preview, and playtest. Provide an unknown-reference validation warning and readable fallback. Update rename confirmation counts to distinguish speaker lines from inline mentions; rename only parsed references, never ordinary narration. Deleted characters leave readable unresolved references with a warning.
- [ ] Extend Task 8A indexing with Mention records and Speaking / Mentioned filters. An entry containing both kinds appears once with both indicators. Preserve distinct reference positions for later highlighting/navigation.
- [ ] In the editor, expose Open character on a rendered reference to select the matching character and show its index, respecting draft guards. In the reader, treat a character link as supplementary information; opening/closing it must not dispatch FollowEntry or alter story history. Agree the reader character-detail surface before implementing that extension.
- [ ] Run parser, rename, validation, index, completion, reader-rendering, speaker-preview, and playtest tests. Manually verify keyboard completion, literal token text, copied prose, and character rename round-trips.

**Scope boundary:** Character references can support future hypertext navigation through character details and the scene index. Links to entries, scenes, arbitrary objects, aliases, and a general hyperlink format are separate design work. Do not implement speculative story-routing behavior in this task.

## Task 9: Integrated Verification and Documentation

**Modify:** `README.md`; add `docs/editor-ux-validation.md` to record manual evidence and any remaining issues.

- [ ] Run `dotnet build Gamebook.slnx`; require success and no new analyzer warnings attributable to the changes.
- [ ] Run `dotnet test Gamebook.slnx`; require all tests passing. No build-layout changes are planned; run `src/tests/Verify-LegacyProjectArtifacts.ps1` if implementation changes build configuration.
- [ ] Manually exercise create entry → add destination → preview → playtest → edit character → validate → fix issue → switch book → reopen. Cover save failure, cancelled navigation, empty books, 20 choices, and repeated modal open/close.
- [ ] Check Windows display scaling at 100%, 150%, and 200%, keyboard-only navigation, visible focus, screen-reader labels, both themes, long paths, and resizing. Record actual viewport sizes; headless tests do not establish screen-reader or scaling usability.
- [ ] Ask representative authors to complete the same task sequence. Record completion, errors, and hesitation around save target, active book, destination choice, and validation scope; resolve blockers before release.
- [ ] Document shortcuts, saved-versus-draft behavior, playtesting, and unchanged session-only database selection. Run `git diff --check`; commit documentation as `docs: document editor authoring workflows`.

## Completion Criteria

All task acceptance criteria and the Functional Architecture and Style Gate hold; existing draft/database lifecycle tests still pass; manual evidence confirms controls remain reachable at the tested sizes and scaling. Database content and reader behavior remain compatible. Every finding from the review maps to a task: state (1), validation (2), commands (3), navigation (4), repeated chapter/scene entry (5A), identity/choices/layout (5), errors/help (6), preview (7), character preview (8), character index (8A), proposed inline mentions (8B), and integrated accessibility/usability (9).
