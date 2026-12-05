# Character Mention Aliases Implementation Plan

> **For agentic workers:** Use `superpowers:subagent-driven-development` or `superpowers:executing-plans` to implement this plan task by task. Mark steps as their checks pass.

**Goal** — An author can write `@[Mira](the captain)`. Readers see “the captain,” and character operations still identify Mira.

**Architecture** — One pure Domain scanner supplies the occurrence spans, target names and display text. Application resolves references against known characters. Shared UI uses the same occurrences for styled text and navigation. During rollout, each host selects the syntax once from its existing Microsoft.FeatureManagement startup snapshot.

**Tech stack** — .NET 10, xUnit v3, FluentAssertions, Avalonia.Headless and the existing SQLite component fixtures. [Approved design](../specs/2026-11-26-character-mention-aliases-design.md) · [Task GBT-004](../../tasks/GBT-004.md) · [Feature flag lifecycle](../../../README.md#feature-flags)

## Global constraints

- Keep authored prose and choice labels as strings. Preserve existing books, speaker tags, autocomplete, and the current scope of validation, indexing and rename. Entry paragraphs participate in all three operations today. Choice labels already support rendering and choice navigation.
- Preserve the existing `@[Name]` and `@@[Name]` behavior. An alias may contain any non-empty single-line text except parentheses. Preserve whitespace exactly, including a space-only alias.
- New unit cases use `Should_…` methods in the member’s derived fixture. Use existing Gamebook AutoData for incidental data and explicit strings for grammar and source offsets. Run the commands below from the repository root.
- Set GBT-004 to **In progress** in `docs/feature-ledger.md` when implementation starts. Keep this plan’s acceptance checks open until verified.

## Review focus

| Case | Expected result | Task |
| --- | --- | --- |
| A malformed alias followed by another mention | The malformed source stays literal and the later reference retains its source offset | 1 |
| A label contains spaces or mention-like text | Display it verbatim, count one reference, and preserve the label on rename | 1 |
| An unknown aliased target has a navigation callback, even when alias and target are spelled alike | Plain text with no character button, colour or callback | 3 |
| The alias is itself another known character’s name | Validation, References, rename and the character link all use the bracketed name | 2–3 |
| A saved book opens under either flag state | The same raw text survives a round trip, and both apps consistently use their startup setting across book switches | 4 |

## 1. Scan and rewrite mention text in Domain

**Files** — `src/Gamebook.Domain/Characters/CharacterMentionParser.cs`, `src/Gamebook.Domain/Characters/CharacterMentionOccurrence.cs` and `src/Gamebook.Domain/Characters/CharacterReferenceRename.cs`. Extend `CharacterMentionParserTests.Find.cs` and `CharacterMentionParserTests.Rename.cs` under `src/tests/Gamebook.Domain.Tests.Unit/Characters/`. Add `CharacterMentionParserTests.RenderText.cs` for the new render cases.

- [x] Introduced `MentionSyntax` (`Legacy`, `Aliases`), syntax-taking parser overloads and occurrence alias/display metadata while preserving the original signatures' legacy behavior. Verified by `CharacterMentionParserTests`.
- [x] Added failing alias cases and legacy controls. Coverage includes the exact source spans, a CRLF alias, absent versus equal aliases, whitespace preservation, mention-like alias text, escapes, malformed aliases, later source offsets and target-only rename behavior.

  | Enabled input | Visible text | References or rename result |
  | --- | --- | --- |
  | `@[Mira]( captain )` | `" captain "` including both spaces | Rename Mira to Ada → `@[Ada]( captain )`, count 1 |
  | `@[Mira]( )` | One space | One reference to Mira |
  | `@[Mira](ask @[Ivo])` | `ask @[Ivo]` | Mira alone. Renaming Ivo leaves this string intact |
  | `@@[Mira](captain)` | `@[Mira](captain)` | Zero references and replacements |
  | `@[Mira]()`, `@[Mira](open`, `@[Mira](a(b))`, or an alias containing CR/LF | Original source | Zero partial matches or replacements |

- [x] Verified the new alias cases failed while the mode overloads still used legacy behavior, then implemented a single-pass source scanner that records mention candidates and parenthesis state as it advances. It resolves spans from those records without a whole-input pre-index or suffix rescans. Balanced malformed candidates (nested parentheses or line breaks) remain literal through their matching close. An unmatched alias recovers at the next mention opener, or at end of text, so later mentions remain discoverable. `CharacterReferenceRename.Apply` accepts the same syntax while retaining speaker renames.

  ```powershell
  dotnet test src/tests/Gamebook.Domain.Tests.Unit --filter 'FullyQualifiedName~CharacterMentionParserTests'
  ```

- [x] Follow-up regressions first reproduced four failures for nested, LF/CRLF and escaped malformed candidates. A deterministic stress case scans 8,000 repeated unmatched candidates without a wall-clock assertion. The `CharacterMentionOccurrence` retains its 3-argument constructor and 3-value deconstruction. `dotnet test src/tests/Gamebook.Domain.Tests.Unit --filter 'FullyQualifiedName~CharacterMentionParserTests'` passed all 26 cases; the full Domain unit project passed all 102.

## 2. Carry the syntax through saved-book operations

**Files** — `src/Gamebook.Application/Authoring/EditorAuthoringService.cs`, `src/Gamebook.Application/Authoring/Characters/CharacterReferenceIndex.cs` and `src/Gamebook.Application/Authoring/BookValidation/GamebookValidation.cs`. Follow `CharacterReferenceRename` through `src/Gamebook.Infrastructure/Authoring/EfAuthoringPersistence.cs` and `src/Gamebook.Editor/Characters/CharactersViewModel.cs` into the existing draft and search refresh paths.

- [x] Extended `Authoring/Characters/CharacterReferenceIndexTests.Build.cs` and `Authoring/BookValidation/GamebookValidationTests.Validate.cs` in `src/tests/Gamebook.Application.Tests.Unit/`. With known Mira and Ivo, `@[Mira](Ivo)` adds one mention to Mira’s scene and displays Ivo in its excerpt. `@[Missing](Mira)` reports `unknown-character-mention` for Missing, while `@[Mira](Missing)` raises no such warning. Enabled `@[Missing]()` stays literal and produces no warning or index entry; the legacy control still references Missing. A multiline malformed alias does not index an apparent nested mention on the next line, while a later valid mention retains its line location and global-rendered excerpt.
- [x] The session syntax reaches `Build`, `Validate` and the rename request. A service-level mode-sensitive validation test verifies the whole paragraph is validated with the selected syntax. The editor uses that mode for rename confirmation counts, persisted paragraphs, and post-save draft synchronization. Flag lookups remain out of Domain and storage.
- [x] Extended `src/tests/Gamebook.Infrastructure.Tests.Component/Authoring/EfGamebookStoreTests.cs` and `src/tests/Gamebook.Desktop.Tests.Acceptance/Editor/Characters/CharacterRenameSynchronizationTests.cs`. Saved paragraph boundaries are retained separately from editable draft text, so blank lines inside one stored paragraph do not become false rename boundaries. Dirty draft rewriting preserves separator whitespace, while genuinely edited prose follows the editor's blank-line paragraph semantics. Search and draft rewrites now operate on actual paragraph boundaries.
- [x] Reference indexing maps whole-paragraph scanner spans back to their source lines and uses one scanner projection returning rendered text, mention spans and source-to-rendered boundaries. This preserves malformed multiline alias context while mapping speaker-prefix offsets; tests cover source prefixes containing mentions, malformed multiline aliases followed by valid mentions, valid display aliases and transformed earlier lines. Speaker and mention rename spans are both selected from the original text, preventing speaker replacement text from changing malformed-alias parsing. CR-only line breaks are recognized for speaker parsing, indexing and rename; the editor preserves those draft separators while updating speaker names before save normalizes line endings.

  ```powershell
  dotnet test src/tests/Gamebook.Application.Tests.Unit --filter 'FullyQualifiedName~CharacterReferenceIndexTests|FullyQualifiedName~GamebookValidationTests'
  dotnet test src/tests/Gamebook.Infrastructure.Tests.Component --filter 'FullyQualifiedName~EfGamebookStoreTests'
  dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance --filter 'FullyQualifiedName~CharacterRenameSynchronizationTests'
  ```

- [x] Re-verified the saved-book filters, related domain/editor tests and solution build. Regressions cover alias-like speaker text in excerpts, paragraph-context mapping through malformed multiline aliases and valid aliases, original-source rename spans, dirty draft whitespace, saved paragraph boundaries, malformed saved aliases and CR-only speaker lines through the actual editor save path. `EntrySearchItem.ParagraphTexts` is private-init so existing AutoFixture-created items remain constructible. No schema migration was needed. Application index/validation tests: 24 passed; Domain mention parser tests: 27 passed; Desktop rename acceptance tests: 8 passed; Desktop component tests: 389 passed; solution build completed with zero warnings or errors.

## 3. Render aliases and preserve the intended action

**Files** — `src/Gamebook.UI/Story/CharacterTextRenderer.cs`, `CharacterMentionButton.cs`, `StoryParagraphRenderer.cs` and `ChoiceButton.cs` in the same folder. Follow their callers in `src/Gamebook.Desktop/StoryPresentation/StoryTextBlock.cs`, `src/Gamebook.Editor/Preview/PreviewParagraphRenderer.cs`, `EntryPreviewDialog.cs` and `src/Gamebook.Editor/Playtesting/PlaytestDialog.cs`.

- [x] In `src/tests/Gamebook.Desktop.Tests.Component/UI/Story/` extended `CharacterTextRendererTests.cs`, `SharedStoryRendererTests.cs` and `EntryMentionLayoutTests.cs`. For `@[Mira](the captain)`, the alias text uses Mira’s saved colour; the button has accessible name `Mira`, tooltip `Open character: Mira`, and keyboard activation calls back once with `Mira`. With an empty palette and callback, both `@[Missing](the captain)` and `@[Missing](Missing)` stay plain, uncoloured runs with no button or callback. The legacy no-palette link and explicit Legacy suffix behavior remain covered.
- [x] The renderer uses occurrence alias presence and `CharacterPalette.Resolve(mention.Name)` to decide whether an alias may be interactive or coloured. It supplies display text and target separately to `CharacterMentionButton`, keeps its baseline/layout behavior, and forwards the selected syntax through paragraph literal spans and choice labels. Reader story items, choice buttons, draft previews and saved playtests default to Legacy and accept an explicit syntax. Paragraph prose is scanned once using its original source, including speaker prefixes; source offsets map occurrences back to speaker-stripped line text. The same source context drives StoryTextBlock accessibility, while speaker runs and line breaks keep their existing grouping and styling.
- [x] Extended `Choices/ChoiceMentionTests.cs` and `Editor/Playtesting/EditorPlaytestTests.cs` under `src/tests/Gamebook.Desktop.Tests.Acceptance/`. Reader coverage checks alias prose, choice label, selected-choice transcript, accessible prose target, and keyboard choice navigation. Draft preview coverage verifies unsaved alias text, opening the bracketed prose target and retaining **Edit target** on choices. Saved playtest coverage verifies opening a prose target and following an aliased choice branch. Multiline regressions verify `@[Mira](a\n@[Ivo])` stays literal and that the exact source `@[Mira](a\n[Bob)]: @[Ivo](captain))` recognizes Ivo in the reader, actual draft preview and saved playtest despite stripping the speaker tag for display. An unchanged saved paragraph `@[Mira](a\n\n@[Ivo])` keeps its stored boundary and creates no preview action; edited draft text still derives paragraph boundaries from the editor text. Tests exercise `EntryEditorViewModel.CreatePreviewAsync` and `MainWindowViewModel.CreatePlaytestAsync` with an Alias-configured authoring service, independently of task 4 host wiring. Existing Legacy, keyboard, wrapping and baseline regressions remain.

  ```powershell
  dotnet test src/tests/Gamebook.Desktop.Tests.Component --filter 'FullyQualifiedName~CharacterTextRendererTests|FullyQualifiedName~SharedStoryRendererTests|FullyQualifiedName~EntryMentionLayoutTests'
  dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance --filter 'FullyQualifiedName~ChoiceMentionTests|FullyQualifiedName~EditorPlaytestTests'
  ```

- [x] Follow-up regression tests first failed in the reader, draft preview and saved playtest when source was reconstructed after stripping a speaker prefix; the saved-preview test also reproduced splitting an unchanged stored paragraph at blank lines. `SpeakerTagParser.ParseWithOffsets` now exposes source coordinates without changing existing line-value equality. Updated preview projection retains saved paragraph boundaries while prose is unchanged, and returns to draft parsing after edits. On 2026-12-05, the focused parser, component and acceptance filters passed 17, 21 and 21 tests. Full Desktop component and acceptance projects passed 399 and 138 tests; `dotnet test Gamebook.slnx --no-build` passed all 939 tests. `dotnet build Gamebook.slnx -warnaserror` succeeded with zero warnings or errors. Task 4 host flag composition and retirement checks remain open.
- [x] A choice-only save initially split the unchanged `@[Mira](a\n\n@[Ivo])` paragraph even though the draft preview preserved it. The editor now carries the stored paragraph boundaries with `SaveEntryCommand` only while prose matches its saved text; `EntryValidation` uses them when their formatted text matches the command, and falls back to normal draft parsing otherwise. An actual preview → choice-only save → reload regression verifies the malformed paragraph stays literal, creates no Ivo button, and contributes no Ivo reference. The edited-prose save regression still splits paragraphs as before. On 2026-12-05, focused `EntryValidationTests|EntryDraftParserTests` passed 21 tests, the focused alias/editor acceptance filter passed 22, the full Desktop acceptance suite passed 139, and `dotnet build Gamebook.slnx -warnaserror` completed with zero warnings or errors. Legacy command callers continue to use normal parsing; task 4 remains open.

## 4. Verify the temporary flag in both applications, then retire it

**Files** — `src/Gamebook.UI/FeatureFlags/FeatureFlagRegistry.cs`, `src/Gamebook.Desktop/Startup/DesktopComposition.cs` and `src/Gamebook.Editor/Startup/EditorComposition.cs`. Use the existing `FeatureFlags/FeatureFlagCompositionTests.cs` fixtures in the Desktop component and acceptance projects. Keep the feature guide in `README.md` and the verification record in `docs/feature-ledger.md`.

- [x] Register `CHARACTER_MENTION_ALIASES` with GBT-004 as the owning item and the checks below as its removal condition. Document the temporary `GAMEBOOK_FEATURE_CHARACTER_MENTION_ALIASES` variable. In each app’s startup path, await `IVariantFeatureManager.IsEnabledAsync` against the existing captured definitions before composing alias-sensitive operations. Pass the resulting immutable `MentionSyntax` through the session. Use the same value after a book switch. Keep pure methods and synchronous render callbacks independent of services and environment variables.
- [x] Exercise the host wiring with a saved book containing `@[Mira](the captain)`, `@@[Mira](the captain)` and `@[Missing]()`. With the variable unset or false, verify the existing `Mira(the captain)` display, legacy reference spans, validation and rename behavior. With it true, verify the alias display, target colour/activation, index excerpt, malformed fallback and saved rename. Run both states through the reader, preview and playtest entry points above. Opening and switching books must preserve the authored text and captured setting. Use the composition fixtures’ controllable provider to isolate the two states.
- [x] Run both flag fixtures and the focused commands from tasks 1–3. Record per-state results, then commit the verified opt-in. If the two host states produce identical results for the distinguishing examples, correct the wiring before retirement.

  ```powershell
  dotnet test src/tests/Gamebook.Desktop.Tests.Component --filter 'FullyQualifiedName~FeatureFlagCompositionTests'
  dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance --filter 'FullyQualifiedName~FeatureFlagCompositionTests'
  ```

### Task 4 temporary-flag verification

On 2026-12-05, follow-up review found synchronous waits in startup, per-book syntax reevaluation, and missing host-level choice actions. Both app startup paths now await feature resolution without blocking and cache `MentionSyntax` once for the composition lifetime. A mutable provider test changes the same captured provider after startup and proves both applications keep the original syntax after opening another book. The host acceptance now activates the reader’s composed choice, checks its selected transcript and raw saved text, activates the preview’s Edit target action, and follows the playtest choice. All three alias settings pass: unset, explicit `false`, and `true`.

The subsequent lifecycle review found that an asynchronous framework callback could return before any main window was assigned. Reader and editor now assign a startup-progress window synchronously, then explicitly show either the ready window or the failure dialog when startup completes. An application-exit cancellation cancels the caller’s wait on pending feature resolution and prevents late window promotion; a ready host returned after cancellation is disposed. Acceptance tests invoke each actual app callback with a delayed provider and cover delayed success, delayed failure, and shutdown before provider completion. The typed composition startup test also asserts `Ready` and disposes its host.

A final startup review required composition to begin only after the startup window is shown, with blocking provider capture, feature lookup, provider construction and database initialization kept off the UI thread (window resolution stays on it). Promotion failures (activation, show, wrong window type) now dispose the ready host, close its window, log the failure and show the failure dialog, or request shutdown with exit code 1 if that cannot be shown. Closing the startup window cancels pending startup, and a host that completes late is disposed. Acceptance tests use each real app callback and real window show/close: composition starts only after Show and its capture and lookup run off the UI thread, closing during blocked database initialization discards the late ready host, failing activation shows the failure dialog, and failing both requests shutdown. The tests use a ClassicDesktopStyleApplicationLifetime subclass with non-terminating Shutdown; no in-process test runs the real lifetime main loop, because real Shutdown terminated the shared headless dispatcher. A native application launch was not performed.

- **Unset / false:** Reader, preview, and playtest rendered `@[Mira](the captain)` as `Mira(the captain)`. The escaped mention remained literal; the malformed `@[Missing]()` followed legacy rendering/reference behavior, contributed one reference excerpt, and produced one unknown-character validation issue. Renaming Mira to Ada saved `@[Ada](the captain)` while leaving the escaped and malformed source unchanged. Reader and preview/playtest targets resolved Mira with the configured character color; preview and playtest keyboard activation opened Mira.
- **True:** Reader, preview, and playtest displayed `the captain`. The escaped mention remained literal; malformed `@[Missing]()` remained literal, contributed no reference, and produced no unknown-character validation issue. The Mira index excerpt was `the captain`; saved rename preserved the alias and left escaped/malformed source unchanged. Reader and preview/playtest targets resolved Mira with the configured character color; preview and playtest keyboard activation opened Mira.

Verification:

| Command | Result |
| --- | --- |
| `$env:GAMEBOOK_FEATURE_CHARACTER_MENTION_ALIASES = 'true'; $env:GAMEBOOK_FEATURE_CHOICE_LAYOUT = 'true'; dotnet test src/tests/Gamebook.Desktop.Tests.Component --filter 'FullyQualifiedName~FeatureFlagCompositionTests'` | Passed 2; both external variables restored |
| `dotnet test src/tests/Gamebook.Desktop.Tests.Component` | Passed 400 |
| `dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance --filter 'FullyQualifiedName~FeatureFlagCompositionTests'` | Passed 26 (unset/false/true host states, cached syntax, delayed startup success/failure, shutdown, off-UI-thread composition, late-ready disposal and promotion-failure handling) |
| `dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance --filter 'FullyQualifiedName~App_|FullyQualifiedName~Startup_awaits_asynchronous_feature_definition_resolution'` | Passed 16 for both reader and editor |
| `dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance --filter 'FullyQualifiedName~FeatureFlagCompositionTests|FullyQualifiedName~DefaultDatabaseStartupTests|FullyQualifiedName~CharacterRenameSynchronizationTests|FullyQualifiedName~ChoiceMentionTests|FullyQualifiedName~EditorPlaytestTests'` | Passed 65 |
| `dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance --filter 'FullyQualifiedName~FeatureFlagCompositionTests|FullyQualifiedName~StartupLifetimeProcessTests'` | Passed 38 |
| `StartupLifetimeProcessTests` (reader and editor) | Passed 12 (stable over two consecutive runs). Each launches `Gamebook.Desktop.Tests.LifetimeHost` as a separate headless process running the real App on a real classic desktop lifetime and drives it with marker files. Blocked database initialization → user closes the startup window → the process is still alive after 2 s and `init-finished` is absent → initialization is released → it finishes, the late ready host is discarded (event 1005) and the process exits 0. A second case releases first, then closes the ready window and expects exit 0. Red first: against the previous App code the close-during-initialization cases failed (process exited before initialization finished). Additional cases hold host disposal pending through a tracked window operation (`hold-disposal`): after a close during initialization or on the ready window, the process stays alive and event 1005 is absent until the disposal gate is released, then it exits 0 with no 1003; a mutation that stops awaiting disposal made the late-ready case fail. Initialization failure after the user closed the window exits 0 without a failure window, and a displayed failure window keeps the process alive until closed, then exits 0. Cleanup tolerates the child exiting before Kill and waits for exit. Review follow-up: the host records every opened window synchronously (`windows.log`), so failed initialization after a close asserts that only the startup progress window ever opened (no failure window), and a displayed failure asserts `Window` then `MessageDialog`. A provider-owned probe (registered through a new internal `configureServices` composition seam and created by the container) blocks its own `DisposeAsync`; the tests show the process alive, event 1005 and `probe-disposed` absent until released, then `probe-disposed` present before exit. Mutation: not awaiting the provider disposal in `ServiceProviderHost` failed all four disposal cases. One full-suite run had a single unreproduced failure of the reader ready-window close case under load (passed 4/4 in isolation); the likely cause, log files opened without sharing while the host appended, was fixed on both sides and the next full run passed 972/972, so the root cause is not proven. |
| `dotnet test src/tests/Gamebook.Desktop.Tests.Acceptance` | Passed 170 |
| `dotnet test Gamebook.slnx --no-build --no-restore` | Passed 972 across all solution test projects |
| `dotnet test src/tests/Gamebook.Domain.Tests.Unit --filter 'FullyQualifiedName~CharacterMentionParserTests'` | Passed 27 |
| `dotnet test src/tests/Gamebook.Application.Tests.Unit --filter 'FullyQualifiedName~CharacterReferenceIndexTests|FullyQualifiedName~GamebookValidationTests'` | Passed 24 |
| `dotnet test src/tests/Gamebook.Infrastructure.Tests.Component --filter 'FullyQualifiedName~EfGamebookStoreTests'` | Passed 22 |
| `dotnet test src/tests/Gamebook.Desktop.Tests.Component --filter 'FullyQualifiedName~CharacterTextRendererTests|FullyQualifiedName~SharedStoryRendererTests|FullyQualifiedName~EntryMentionLayoutTests'` | Passed 21 |
| `dotnet build Gamebook.slnx -warnaserror --no-restore` | Succeeded; zero warnings and errors |

- [x] In a separate commit, make the verified scanner permanent. Remove the flag registration, host branches, temporary mode/overloads, regex-only path, opt-in documentation and flag-specific test setup together. Retain legacy **syntax**, escaped/malformed cases, saved-book regressions and UI behavior tests. Document the permanent authoring syntax in `README.md`.
- [x] Build and run the complete solution. Verify test discovery, no analyzer regressions, and no remaining alias-flag references in active code or configuration. Record the results and mark GBT-004 **Complete** only after these checks pass.

  ```powershell
  dotnet build Gamebook.slnx -warnaserror
  pwsh -NoProfile -File src/tests/Verify-UnitTestStructure.ps1
  pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1 -TimeoutSeconds 720
  git diff --check
  ```

### Flag retirement verification

On 2026-12-05, the permanent scanner replaced both syntax modes. The temporary
asynchronous startup/progress-window existed to evaluate the flag, so both apps
were restored to synchronous startup; existing book-switch and window-operation
lifetime handling remains. Progress-window-only process scenarios were removed;
the real-lifetime host and its ready-window shutdown and disposal tests were
retained and adapted. No native application launch was performed.

The new no-opt-in parser test first failed with `Mira(the captain)` rather than
`the captain`, then passed with the scanner enabled. A permanent headless
composition regression opens a saved book in both applications and checks
reader, preview and playtest rendering, colour, keyboard character activation,
choice actions, raw saved text, malformed/escaped mentions, reference excerpts,
validation and saved rename. It does not itself exercise the host switch.
Separate host-coordinator tests now invoke the installed recent-book action in
each `App`, prepare and promote the replacement, and wait for shutdown after
closing it. The editor test cancels a dirty draft, verifies it remains intact,
then discards it and switches; the reader follows the replacement's aliased
choice, and editor preview/playtest activate the bracketed character and choice
targets after switching. These are headless tests with a safe lifetime, not a
native launch. Existing tests retain saved paragraph-boundary regressions.

Review of `35e5987^` confirms synchronous startup, root replacement and
provider cleanup match the pre-flag behavior; remaining startup differences
are internal test seams with baseline defaults. Ready-window process tests
independently verify that both real desktop lifetimes await tracked work and
provider disposal. No new startup regression was identified.

The reader has no character navigation destination: `StoryTextBlock` renders
without an open-character callback, as before. Its accessible prose includes
the target; editor preview and playtest provide keyboard-navigable character
links. The design's broad “navigable as Character name” wording is therefore
verified only where a destination exists, not as a reader navigation feature.
`ChoiceButton` exposes the rendered label as its accessible name and its
action follows the entry choice; prose links instead identify the character
target. The switched-reader test verifies the choice name and action.

An intermediate run exposed a test-isolation error: both choice-layout cases
used the process-wide default composition, which retained the first snapshot.
The test now creates independent compositions with controlled providers; both
states pass without modifying process environment variables.

| Check | Result |
| --- | --- |
| .NET SDK | 11.0.100, targeting net10.0 |
| `dotnet build Gamebook.slnx -warnaserror` | Passed; zero warnings and errors |
| `pwsh -NoProfile -File src/tests/Verify-UnitTestStructure.ps1` | Passed; 162 unit methods across 66 groups and 36 fixtures |
| `pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1 -TimeoutSeconds 720` | Passed; 945 discovered and executed, zero failures or skips: Application component 28, Application unit 46, Desktop acceptance 145, Desktop component 400, Desktop unit 48, Domain unit 106, Infrastructure component 160, Infrastructure unit 12 |
| Actual `App` host switch acceptance | Passed 2: reader choice and editor cancel/discard, preview and playtest actions |
| Focused host/choice/playtest/rename/flag acceptance | Passed 37 |
| Focused renderer/startup component tests | Passed 30 |
| `StartupLifetimeProcessTests` | Passed 4: both apps exit on ready-window close and wait for tracked operations and provider disposal |
| `git diff --check` | Passed |
| Search of `src`, `README.md` and `.github` for `CHARACTER_MENTION_ALIASES`, its environment variable and the `MentionSyntax` identifier | No active references |

The temporary-flag and startup-lifetime evidence above is historical and does
not describe the retired startup implementation.
