# Speaker Tags and Characters Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Render `[Character]: text` speaker tags in a per-character colour defined in the book, and add a Characters tab to the editor for adding, renaming, deleting and recolouring characters.

**Architecture:** Spec: `docs/superpowers/specs/2026-11-05-speaker-tags-and-characters-design.md`. Tags are parsed at render time from the text as typed (per physical line, regex `^\[([^\]\r\n]+)\]:[ ]?`). Domain gets pure types (`CharacterName`, `NameColor`, `Character`, `SpeakerTagParser`); `ReadingFrame.Story` items carry segments, and colours are resolved by view models via a `CharacterPalette`, so frames stay pure. A new `Characters` table, `IGamebookStore` methods and `ICharacterSource` provide persistence. Validation gains an `unknown-speaker` warning.

**Tech Stack:** .NET 10, Avalonia 12.1.1, EF Core + SQLite, xUnit v3, FluentAssertions 7, Avalonia.Headless.

**Conventions (all tasks):** usings outside namespace, final newline, StyleCop clean, `Result<T, E>`/`Option<T>` for expected failures, validate in property setters. Run tests with `dotnet test src\tests\Gamebook.<Project>.Tests --nologo`. Commit with explicit paths and the trailer `Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>`. Never `git stash -u`.

---

## Chunk 1: Domain

### Task 1: NameColor

**Files:** Create `src/Gamebook.Domain/NameColor.cs`; Test `src/tests/Gamebook.Domain.Tests/NameColorTests.cs`

- [ ] Write failing tests: `TryParse("#ffb300")`, `"FFB300"`, `"#fb0"` all yield `#FFB300` (uppercase, expanded); `"#12"`, `"zzzzzz"`, `""`, `null` fail; `FromRgb(255,179,0).Hex == "#FFB300"`; `R/G/B` accessors; `Default.Hex == "#FFB300"`.
- [ ] Run: `dotnet test src\tests\Gamebook.Domain.Tests --filter "FullyQualifiedName~NameColorTests"` — expect FAIL (type missing).
- [ ] Implement `public readonly record struct NameColor(byte R, byte G, byte B)` with `Hex` (`$"#{R:X2}{G:X2}{B:X2}"`), `Default`, `FromRgb`, and `static Option<NameColor> TryParse(string?)` (trim, strip leading `#`, accept 3 or 6 hex digits, `byte.Parse(..., NumberStyles.HexNumber, CultureInfo.InvariantCulture)`).
- [ ] Run tests — expect PASS. Commit `feat(domain): add NameColor`.

### Task 2: CharacterName and Character

**Files:** Create `src/Gamebook.Domain/CharacterName.cs`, `Character.cs`; Test `CharacterTests.cs`

- [ ] Failing tests: name trimmed; empty/whitespace/contains `[`, `]`, CR/LF rejected; length > 100 rejected; equality and `GetHashCode` case-insensitive (`OrdinalIgnoreCase`); `Character(name, colour)` value equality.
- [ ] Implement `CharacterName` as a sealed record/class with a private ctor and `static Result<CharacterName, ReaderError-or-new CharacterNameError> Create(string?)`; use the existing `DomainGuards` style. Override `Equals`/`GetHashCode` for case-insensitivity; `ToString()` returns the name.
- [ ] Implement `public sealed record Character(CharacterName Name, NameColor Color)`.
- [ ] Run tests, commit `feat(domain): add Character and CharacterName`.

### Task 3: SpeakerTagParser

**Files:** Create `src/Gamebook.Domain/SpeakerTagParser.cs`, `StorySegment.cs`; Test `SpeakerTagParserTests.cs`

- [ ] Failing tests:
  - `Parse("[Ann]: Hello")` → one line: speaker `Ann`, text `Hello`.
  - `Parse("[Ann]:Hello")` (no space) → text `Hello`.
  - `Parse("Narration")` → no speaker.
  - Multi-line: each physical line parsed independently, `\r\n` and `\n` both supported, line breaks preserved.
  - `"[Ann] hi"` and `" [Ann]: hi"` (leading space) → not a tag.
  - `Rename("[Ann]: a\n[Bob]: b\n[ann]: c", "Ann", "Anna")` → `[Anna]: a\n[Bob]: b\n[Anna]: c` and count 2 (case-insensitive match).
  - `CountLines(text, name)` returns occurrences.
  - `SpeakerNames(text)` returns distinct names.
- [ ] Implement using `[GeneratedRegex(@"^\[([^\]\r\n]+)\]:[ ]?", RegexOptions.Multiline)]`. Types: `public sealed record StorySegment(string Text, string? Speaker)`; `Parse` returns `ImmutableArray<ImmutableArray<StorySegment>>`-free flat list: per line, `[speaker-segment "[Name]: " , text-segment]` with `Speaker` set only on the first, and a trailing newline segment where lines were split. Keep it simple: `StoryLine(string? Speaker, string Text)`; `Parse(string) -> ImmutableArray<StoryLine>`.
- [ ] Run tests, commit `feat(domain): add SpeakerTagParser`.

### Task 4: Story items carry lines

**Files:** Modify `src/Gamebook.Domain/TranscriptItem.cs`, `ReadingFrame.cs`; Test `ReaderReducerTests.cs`

- [ ] Failing test: a paragraph `[Ann]: Hi\nNarration` yields a `TranscriptItem` whose `Lines` are `[(Ann, "Hi"), (null, "Narration")]`; `Text` remains the original text; existing `Story_Interleaves…` still passes (choice and blank items have a single speaker-less line).
- [ ] Change to `record TranscriptItem(string Text, bool IsChoice)` with computed `Lines => IsChoice ? [new(null, Text)] : SpeakerTagParser.Parse(Text)`. Do not change `ReadingFrame.Equals`/`GetHashCode` (they use `Trail`/`Selections`).
- [ ] Run all Domain tests; commit `feat(domain): expose speaker lines on transcript items`.

---

## Chunk 2: Persistence and Application

### Task 5: Characters table and migration

**Files:** Create `src/Gamebook.Infrastructure/Persistence/Entities/CharacterEntity.cs`, `Configuration/CharacterEntityConfiguration.cs`; Modify `GamebookDbContext.cs`; Generated migration; Test `SchemaTests.cs`

- [ ] Failing schema test: `Characters` table exists with `Name` PK (`NOCASE` collation, max length 100) and `NameColor` (`TEXT`, length 7, not null).
- [ ] Add `CharacterEntity { string Name; string NameColor; }`, configuration (`HasKey(Name)`, `UseCollation("NOCASE")`, `HasMaxLength`), and `internal DbSet<CharacterEntity> Characters` to the context.
- [ ] Generate: `dotnet ef migrations add AddCharacters --project .\src\Gamebook.Infrastructure\Gamebook.Infrastructure.csproj --startup-project .\src\Gamebook.Desktop\Gamebook.Desktop.csproj --output-dir Persistence\Migrations`
- [ ] Run Infrastructure tests (~2 min); commit.

### Task 6: Application contracts and errors

**Files:** Modify `src/Gamebook.Application/Authoring/IGamebookStore.cs`; Create `Authoring/Errors/CharacterAlreadyExists.cs`, `CharacterDoesNotExist.cs`, `InvalidCharacter.cs` (follow existing `EditorError` subtypes and guards); Create `src/Gamebook.Application/ICharacterSource.cs`; Update fakes in `src/tests/Gamebook.Application.Tests/Authoring/FakeGamebookStore.cs` and `src/tests/Gamebook.Desktop.Tests/Editor/FakeGamebookStore.cs`

- [ ] Add to `IGamebookStore`:
  - `Task<Result<ImmutableArray<Character>, EditorError>> LoadCharacters(CancellationToken ct)`
  - `Task<Result<Unit, EditorError>> AddCharacter(Character c, CancellationToken ct)`
  - `Task<Result<Unit, EditorError>> SetCharacterColor(CharacterName n, NameColor c, CancellationToken ct)`
  - `Task<Result<int, EditorError>> RenameCharacter(CharacterName from, CharacterName to, CancellationToken ct)` (returns rewritten line count)
  - `Task<Result<int, EditorError>> DeleteCharacter(CharacterName n, CancellationToken ct)` (returns affected line count)
  - `Task<Result<int, EditorError>> CountCharacterLines(CharacterName n, CancellationToken ct)`
- [ ] `ICharacterSource { Task<Result<ImmutableArray<Character>, ReaderError>> LoadCharacters(CancellationToken ct); }`
- [ ] Implement in both fakes (in-memory list; rename rewrites stored entries via `SpeakerTagParser.Rename`). Build solution; commit.

### Task 7: EfGamebookStore character methods

**Files:** Modify `EfGamebookStore.cs`; Test `Authoring/EfGamebookStoreTests.cs`

- [ ] Failing tests (use `SqliteTestDatabase` + `MigrateAsync`): add + load round-trip ordered by name; duplicate add (different case) → `CharacterAlreadyExists`; `SetCharacterColor` persists; unknown name → `CharacterDoesNotExist`; **rename rewrites `[Old]:` in paragraphs in one transaction** and returns count, renaming onto an existing name → `CharacterAlreadyExists` with paragraphs untouched; case-only rename allowed; delete removes the row, leaves paragraph text, returns affected line count.
- [ ] Implement using `BeginImmediateTransactionAsync`, the existing `DbUpdateException`/`DbException` catch and `IsUniqueConstraintViolation` mapping. Rename: load paragraphs whose text contains `[`, apply `SpeakerTagParser.Rename`, save changed ones, update the character PK (delete + insert with the new name and same colour) in the same transaction.
- [ ] Run Infrastructure tests; commit.

### Task 8: EfCharacterSource and reader DI

**Files:** Create `src/Gamebook.Infrastructure/Persistence/EfCharacterSource.cs`; Modify `src/Gamebook.Desktop/DesktopComposition.cs` (~lines 138–153), `DesignTimeEntrySource.cs` neighbours; Test `EfEntrySourceTests.cs`-style `EfCharacterSourceTests.cs`

- [ ] Failing test: characters seeded via context are returned by the source; DB failure maps to `DatabaseFailure`.
- [ ] Implement mirroring `EfEntrySource` (factory, `AsNoTracking`). Register `ICharacterSource` in Desktop DI; add a design-time empty implementation if DI validation requires it.
- [ ] Run tests; commit.

### Task 9: Authoring service and unknown-speaker validation

**Files:** Modify `EditorAuthoringService.cs` (add thin character methods delegating to the store), `GamebookValidation.cs`; Test `GamebookValidationTests.cs`

- [ ] Failing tests: `Validate(start, entries, characters)` emits a `Warning` with code `unknown-speaker` and entry id for each distinct unknown speaker per entry; known speakers (case-insensitive) emit nothing; with no tags no change.
- [ ] Add the `characters` parameter (default empty) and implement via `SpeakerTagParser.SpeakerNames` over paragraph text. Update callers in the editor to load characters first.
- [ ] Run Application tests; commit.

---

## Chunk 3: Editor UI

### Task 10: ColorEditorViewModel

**Files:** Create `src/Gamebook.Editor/ViewModels/ColorEditorViewModel.cs`; Test `src/tests/Gamebook.Desktop.Tests/Editor/ColorEditorViewModelTests.cs`

- [ ] Failing tests: setting `Hex = "#00ff00"` updates `R/G/B` to 0/255/0 and `PickerColor`; setting `R = 10` updates `Hex`; setting `PickerColor` updates hex and RGB; invalid hex keeps last valid colour and sets `HexError`; `R` outside 0–255 rejected; `PropertyChanged` raised for each synchronised property; no feedback loop (guard with a `syncing` flag).
- [ ] Implement `INotifyPropertyChanged` view model holding a `NameColor` (the source of truth) and a `ColorChanged` event; use `Avalonia.Media.Color` for `PickerColor`.
- [ ] Commit.

### Task 11: ColorPicker package

- [ ] Avalonia 12.1.1 core does not contain `ColorPicker`. Add `<PackageVersion Include="Avalonia.Controls.ColorPicker" Version="12.1.1" />` to `Directory.Packages.props` (version must match Avalonia) and `<PackageReference Include="Avalonia.Controls.ColorPicker" />` to `Gamebook.Editor.csproj`; add the `ColorPicker` style include to `App.axaml` if the package requires it (`<StyleInclude Source="avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml" />` — verify against the package contents). `dotnet restore Gamebook.slnx`, build. Commit.

### Task 12: CharactersViewModel

**Files:** Create `src/Gamebook.Editor/ViewModels/CharacterItemViewModel.cs`, `CharactersViewModel.cs`; Test `CharactersViewModelTests.cs`

- [ ] Failing tests (with `FakeGamebookStore`): `RefreshAsync` loads sorted items; `AddAsync("Ann")` adds with `#FFB300` and selects it; duplicate/invalid name sets `ErrorMessage` and does not add; changing the selected item's colour calls `SetCharacterColor`; rename asks for confirmation (via `IDialogService.ConfirmRenameCharacterAsync(count)`), on accept calls the store and refreshes; delete confirms with the affected-line count; declining does nothing.
- [ ] Implement with `Busy` guarding like `MainWindowViewModel`; add `ConfirmRenameCharacterAsync`/`ConfirmDeleteCharacterAsync` to `IDialogService` (default `Task.FromResult(false)`) and implement them in `DialogService` via `ConfirmationDialog`.
- [ ] Expose `CharactersViewModel Characters` from `MainWindowViewModel` (constructor parameter; update the test constructions listed in `DatabaseSelectionWorkflowTests`, `ChoiceEditingTests`, `DeleteAndPreviewTests`); register in `EditorComposition.CreateServiceProviderForDatabase` (ValidateOnBuild is on). Commit.

### Task 13: Characters tab UI

**Files:** Modify `src/Gamebook.Editor/MainWindow.axaml`; Create `Views/CharactersView.axaml(.cs)`; headless UI test in `src/tests/Gamebook.Desktop.Tests/Editor/`

- [ ] Wrap the existing entries grid in a `TabControl` (`Entries`, `Characters`); the toolbar stays above it.
- [ ] `CharactersView`: left `ListBox` of names (each with a colour swatch), "Add" row (name `TextBox` + button), right pane for the selected character: name `TextBox` with Rename, Delete button, `ColorEditor` (hex `TextBox`, three `NumericUpDown`s, `ColorPicker`) bound to `ColorEditorViewModel`.
- [ ] Headless test: Characters tab exists; adding a character shows it in the list; editing hex updates the swatch.
- [ ] Commit.

### Task 14: Preview and validation colouring

**Files:** Modify `EntryEditorViewModel.CreatePreview`, `EntryPreview.cs`, `DialogService.ShowPreviewDialogAsync`, validation call sites

- [ ] Failing test: `CreatePreview()` exposes lines with resolved colours (unknown → default text colour).
- [ ] Add a shared `CharacterPalette` (in `Gamebook.UI`): `Resolve(string speaker) -> NameColor?`, case-insensitive. Preview builds a `TextBlock` with `Inlines` (`Run` for the speaker `[Name]: ` with the foreground, then the text).
- [ ] Load characters before `Validate` and pass to `GamebookValidation`. Commit.

---

## Chunk 4: Reader and docs

### Task 15: Reader palette and coloured runs

**Files:** Modify `src/Gamebook.Desktop/ViewModels/MainWindowViewModel.cs`, `MainWindow.axaml`; Create `Gamebook.UI/CharacterPalette.cs` (if not made in Task 14), a `StoryTextBlock` control or attached property; Tests in `src/tests/Gamebook.Desktop.Tests`

- [ ] Failing tests: with a palette `{Ann: #FF0000}`, the `Story` view-model items for `[Ann]: hi` expose a speaker run with `#FF0000`; unknown speaker uses default; after `GoBack`/`GoForward` the same items render with the same colours (the palette is independent of frames).
- [ ] Inject `ICharacterSource`; load once on start (`StartReading`) and on `Restart`; failure falls back to an empty palette and is logged.
- [ ] Add a `StoryItemViewModel` (lines + resolved colours) and bind the transcript `ItemsControl` to it, rendering `Inlines`; keep `TextBlock.choice` styling for choices.
- [ ] Run all four test projects; commit.

### Task 16: Docs

- [ ] Update `README.md` (authoring `[Name]: text`, Characters tab) and `.github/copilot-instructions.md` (characters, palette, `unknown-speaker`). Run `dotnet build Gamebook.slnx` and `dotnet test Gamebook.slnx`; commit.

---

## Final verification

- [ ] `dotnet build Gamebook.slnx` — 0 warnings from StyleCop.
- [ ] `dotnet test Gamebook.slnx` — all pass.
- [ ] Manual: run the editor, add "Ann" with a colour, write `[Ann]: Hi`, preview; run the reader, follow choices, go back and forward and confirm colours.
