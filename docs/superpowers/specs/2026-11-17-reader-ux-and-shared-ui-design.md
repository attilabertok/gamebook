# Reader UX Pass and Shared UI Design

## Status and intent

Approved for implementation through [the integrated plan](../plans/2026-11-17-reader-ux-implementation.md). Shared UI extraction and the initial reader UX slice are implemented; final evidence and outstanding release checks are tracked in [reader validation](../../reader-ux-validation.md). Historical source observations and alternatives below describe the design baseline, not the current application.

Give someone reading/playing a book the same attention given to authoring: clear book identity, understandable actions, comfortable reading, dependable history, accessible input, and recovery without losing their place. Assess the existing experience before choosing reader feature changes. Author diagnostics are a secondary scenario, not an assumed replacement for ordinary reading.

## Existing architecture and observed code

Both applications already reference `src/Gamebook.UI/Gamebook.UI.csproj`. It contains commands, busy state, window-operation lifetime, service-provider lifetime, database-picker adapters, modal cancellation, character palette/token rendering, and screen-aware window sizing. It references Domain and Common; it does not reference either executable or Infrastructure.

The reader already resolves saved character colours for speaker labels. Inline mentions currently render readable bold names without resolving their character colour. Colour parity for speakers and mentions is an explicit user requirement, not an optional UX idea.

Concrete duplication remains:

| Concern | Reader | Editor | Proposed destination |
| --- | --- | --- | --- |
| Speaker prefix, colour, line breaks | `StoryTextBlock` | `PreviewParagraphRenderer` | Shared story presentation |
| Error window construction | `ErrorDialogService` | `EditorErrorDialog` | Shared message dialog |
| Binary confirmation construction | `RestartConfirmationService` | `Views/ConfirmationDialog` | Shared confirmation dialog |
| Operation cancellation/error handling | `UiOperationGuard` | `UiOperationGuard` | Shared operation runner, app adapters |
| Modal/modeless window lifetime | `DialogWindowHost` | Dialog implementations and modal wrapper | Shared dialog host using existing `ModalDialogOperation` |

The reader currently has a static title, a horizontal Back/Forward/Home/Open toolbar, an accumulated transcript, a pinned choice region, and automatic scrolling to the transcript end. Home confirms a restart. Initial startup shows an entry picker; selecting a start calls `SaveStartEntry`. Opening another book initializes its configured start. These are source observations; their usability and failure effects require assessment.

## Approaches

1. **Extend the existing Gamebook.UI project — recommended.** Add focused `Dialogs`, `Story`, and `Operations` components, migrate each consumer behind its existing facade, and reuse existing infrastructure. This addresses actual duplication with no additional project or production dependency.
2. **Create another controls/toolkit project.** Useful if there is a separate framework-independent or non-Gamebook consumer. None is established here; another boundary would currently add migration and dependency-management work.
3. **Improve the reader independently first.** Faster for a single isolated defect, but leaves the duplicated presentation and lifecycle code to diverge. Use only for an urgent reader blocker that does not depend on consolidation.

The first approach was approved and implemented. Reader baseline assessment preceded extraction; fixes now consume the shared mechanisms.

## Responsibilities and dependencies

Allowed direction: Reader and Editor → Gamebook.UI → existing Domain/Common dependencies. Keep Application → Domain and Infrastructure → application/domain responsibilities intact. Do not add executable, EF, SQLite, application view-model, or application workflow references to Gamebook.UI.

Shared components own control construction, rendering, window sizing, modal/modeless lifetime, and generic cancellation/error presentation mechanics. App facades own titles and action wording, owners, workflow decisions, and domain intents. Composition roots wire those pieces together.

Keep these app-specific:

- Reader restart/start selection, reading history, transcript scrolling/focus policy, and book-switch policy.
- Editor save/discard/cancel, pending colours, target/placeholder creation, validation scope, and playtesting.
- Startup composition and the fallback used when dependency injection itself fails.

Do not merge the reader start picker and editor target picker through behavior flags. Extract a common list/control only if the UX assessment establishes the same presentation need in both. Do not introduce a general-purpose UI framework, mode-heavy dialog service, plugin system, or NuGet distribution requirement.

## Shared component contracts

Proposed names and interfaces are fixed for the extraction plan; internal implementation is left to the implementer:

- `StoryLinePresentation(string? Speaker, string Text, NameColor? SpeakerColor)` is a UI-only immutable projection. Each app maps its own line model into it; SpeakerColor affects only the speaker prefix.
- `StoryParagraphRenderer.Append(InlineCollection, ImmutableArray<StoryLinePresentation>, CharacterPalette palette, Action<string>? openCharacter = null)` owns speaker/line/mention rendering and delegates token handling to `CharacterTextRenderer`.
- Extend `CharacterTextRenderer.Append` with an explicit `CharacterPalette` argument so each mention resolves its own colour. A compatibility overload may delegate to CharacterPalette.Empty, but reader, preview, and playtest consumers must use the palette-aware path.
- `IWindowFactory.Create<T>() where T : Window, new()` applies the existing `WindowSizing` policy. App-specific factories remain facades and delegate generic creation.
- `MessageRequest(Title, Message, CloseText)` and `ConfirmationRequest(Title, Message, ConfirmText, CancelText)` configure reusable controls. `ConfirmationResult` has `Cancelled = 0` and `Confirmed`; close-X cannot confirm.
- `IDialogHost.ShowAsync<TResult>(Window, Window, CancellationToken)` owns modal display. `ShowMessageAsync(Window, Window?, CancellationToken)` and `ShowConfirmationAsync(ConfirmationDialog, Window?, CancellationToken)` additionally support the existing ownerless/modeless behavior. The host uses `ModalDialogOperation` and UI-thread close dispatch; it never infers business intent or searches for the main window globally.
- `UiOperationRunner` receives an error-presentation callback. `RunAsync(Func<CancellationToken, Task>, Func<CancellationToken, Task>? onFailure, CancellationToken)` returns `UiOperationOutcome` (`Completed`, `Cancelled`, `Failed`). Reader startup supplies its existing failure callback; the shared runner does not decide to close an application. Existing bool-returning facades may temporarily map `Completed` to true to preserve callers.

The renderer can accept a character callback, but reader character-detail navigation is not automatically included. Without an approved detail-surface design, reader mentions remain readable text and do not dispatch `FollowEntry` or change history.

## Required character colour behavior

- `[Name]: dialogue` displays the speaker label in that character's saved editor-selected colour; `@[Name]` displays the mention name in the referenced character's saved colour. Narration and dialogue body retain their normal theme foreground.
- Resolve names case-insensitively through the active book's CharacterPalette. Multiword and Unicode names follow the existing speaker/mention grammar. Do not colour ordinary unmarked name occurrences or the escaped literal `@@[Name]` as references.
- A mention inside another speaker's dialogue uses its own character colour, not the speaker's colour. Multiple mentions may therefore have different colours within one line.
- Unknown/deleted names, unavailable character data, and empty palettes retain readable text with the normal theme foreground. Colour is not the only identity cue; preserve the visible name and existing emphasis.
- Use the same rendering implementation for reader transcript, editor preview, and editor playtest. Editor clickable mentions use the same character foreground as noninteractive reader mentions.
- Carry the palette with an immutable presentation snapshot. Proposed app adapters: reader StoryItemViewModel.Palette and editor EntryPreview.Palette init properties, plus a read-only PlaytestViewModel.Palette getter. Line speaker colours and mention lookup must derive from that same snapshot. Never query SQLite per paragraph/reference or use a global palette shared between books.
- Load saved colours on book initialization/open and refresh on restart, consistent with the existing reader palette lifecycle. A colour saved in the editor must appear after reopening/restarting the reader; automatic live synchronization between running apps is not assumed.
- Back/Forward must retain correct colours; switching between books that use the same character name with different colours must not leak the previous palette. Rendering/colouring must not mutate stored prose, dispatch story navigation, or change reading history.

Test the cross-character example `[Alice]: Ask @[Bob] and @[Carol].` with distinct generated colours: Alice's prefix, Bob's mention, and Carol's mention each use their own colour while the surrounding sentence remains plain.

## Reader assessment scope

Follow the complete journey: launch → identify book → choose/start reading → read long text → choose → Back/Forward → branch differently → ending → restart/cancel → open another book/cancel/failure → close during loading. Include empty books, missing configured starts/targets, invalid databases, repeated clicks, large histories, long identifiers, twenty choices, both themes, keyboard-only use, visible focus, and assistive technology.

Specifically establish whether readers understand Home, which passage becomes visible after navigation, whether choices squeeze out the story, and whether first launch versus Open book behaves consistently. Record whether start selection modifies book configuration; do not silently change that behavior during extraction. Any proposal to separate session start from the authored default requires a product decision and its own persistence analysis.

Font scaling, reading width, copy/select behavior, progress/resume expectations, and supplementary character information are evaluation topics. Their absence is not automatically a defect or approval to add them. Do not present a branching/cyclic story as having a known linear completion percentage.

## Proposed first reader UX slice

The integrated implementation plan proposes these concrete behaviors, subject to approval and baseline verification:

- Identify the active book by filename in the window title and expose its full path without forcing a wide window.
- Label commands **Restart story** and **Open book…**. Support Ctrl+R, Ctrl+O, and Alt+Left/Right through one guarded command authority; keep ordinary scrolling keys available.
- Place narrative, endings, and wrapping choices in one scrollable reading surface. Keep commands and status accessible, constrain initial sizing to the available screen, and preserve user resizing.
- Reveal the beginning of the current passage after starting, following a choice, or restarting. Restore session-local reading offsets on Back/Forward. Key snapshots by complete reading frames, including repeated occurrences, rather than entry IDs. Failed/cancelled navigation and palette updates preserve the viewport.
- Make the starting-entry picker searchable and keyboard accessible. Disclose that selection changes the book's configured starting entry; preserve current write/rollback and initial-cancellation behavior.
- Show working state and truthful recovery feedback derived from actual operation outcomes. Claim that a reading path was retained only when the before/after state proves it. Candidate-book preparation must propagate failures and must not initialize twice.

Reader action events connect guarded commands to viewport and feedback adapters; immutable projections and named policies decide presentation behavior. The reader reducer remains authoritative. Baseline assessment must distinguish confirmed problems from source-level hypotheses before applying fixes.

## Implementation and verification constraints

- Preserve the functional reducer/controller and immutable state. New decisions/projections stay pure and use existing Result/Option; effectful UI adapters remain thin.
- Keep each method at one abstraction level. Delegate low-level work to named collaborators; name compound predicates and use enums for behavior parameters.
- Centralize dialog creation and hosting. Prefer content sizing, scrolling, and available-screen constraints; do not copy the reader's fixed window dimensions into shared components.
- Use existing production dependencies. Use centrally managed Bogus/AutoFixture for ordinary test data/SUTs; preserve intentional grammar, boundary, platform-ID, and UI-copy literals.
- Preserve schema, reader routing semantics, editor functionality, cancellation/error ordering, and session-root disposal. This work includes no autosave, bookmarks, durable reading progress, or default-start changes without separate approval.
- All runtime verification is bounded: monitor owned native test executables as well as testhost, use a 512 MB private-memory watchdog per process and a 180-second command budget, and clean up only owned child processes. Preserve the real Skia/InterFont headless configuration and serial Avalonia test collection.
- Use isolated test books and wait for copies/builds to finish before launching. Never alter system theme/scaling or select a user's book for destructive testing. Simulated scaling is not native DPI evidence.
- Preserve the dirty checkout and existing AGENTS.md. Planning creates documents only; implementation must retain a source baseline and must not stage or commit unrelated work.

## Outputs and decisions still open

The authoritative execution roadmap is `docs/superpowers/plans/2026-11-17-reader-ux-implementation.md`, with ten ordered tasks. Produce `docs/reader-ux-review.md`, `docs/reader-ux-validation.md`, and a ranked findings register during baseline assessment and validation. The earlier reader-pass document is an assessment checklist; the shared-UI document is a component reference. Their task counts are not additional implementation work.

Deferred product decisions include a reader character-detail surface, session-only start selection, reading preferences, and durable progress. Required speaker/mention colour parity is included. The proposed reader slice above is specified for review in the integrated plan; planning does not imply that implementation or native validation has occurred.
