# Speaker tags and characters design

Date: 2026-11-05

## Goal

Dialogue lines are written as `[Character]: text` in entry prose. The reader and the editor preview render the `[Character]` part in a colour defined for that character in the book. The editor gets a Characters page to list, add, rename, recolour and delete characters.

## Decisions

- A speaker tag is recognised **per physical line**: a line starting with `[Name]:` (optionally followed by one space). The tag is matched by `^\[([^\]\r\n]+)\]:[ ]?`.
- Text stays exactly as typed. Nothing is stored structurally on paragraphs. Colour is resolved at render time.
- An unknown speaker renders in the default text colour and produces a **warning** in Validate Gamebook.
- Characters can be added, renamed, recoloured and deleted. Rename rewrites `[Old]:` to `[New]:` at the start of lines in every paragraph, in one transaction. Delete leaves tags in the text (they become unknown speakers).
- Default colour for new characters: `#FFB300`.
- Colour is edited through three synchronised inputs: hex text, R/G/B numeric boxes and a colour picker.
- Out of scope: fonts, portraits, other tag syntaxes, per-entry overrides.

## Domain

- `CharacterName`: validated value (non-empty, trimmed, no `]`, `[`, or line breaks). Names are unique case-insensitively.
- `NameColor`: RGB value (`RRGGBB`), parsed from and formatted as `#RRGGBB`. Invalid input returns a `Result` failure.
- `Character(CharacterName Name, NameColor Color)`.
- `SpeakerTagParser.Parse(string line) -> (Option<CharacterName> Speaker, string Text)`; also used to rewrite tags on rename (`Rename(text, old, new)`, line-start only, case-insensitive match).
- `ReadingFrame.Story` items carry segments instead of a bare string: a `TranscriptItem` holds `IsChoice` plus an ordered list of segments (`SpeakerSegment(name)` or `TextSegment(text)`). Colours are not stored in the frame; view models map speaker names to colours through a `CharacterPalette` lookup (Option colour). This keeps back/forward correct because frames stay pure.
- `Entry` remains authored content with no separator paragraph. The blank spacer after each entry is produced by `ReadingFrame.Story`.

## Persistence

- New `Characters` table: `Name` (primary key, case-insensitive collation), `NameColor` (text, `#RRGGBB`). New EF migration under `Persistence\Migrations`. The reader's `DatabaseInitializer` applies it; `GamebookDatabaseValidator` already rejects schemas that are not current.
- `IGamebookStore` gains: `LoadCharacters`, `AddCharacter`, `SetCharacterColor`, `RenameCharacter` (updates the character and rewrites paragraphs in one transaction), `DeleteCharacter`. New `EditorError` cases: `CharacterAlreadyExists`, `CharacterDoesNotExist`, `InvalidCharacter`.
- The reader reads characters through a new `ICharacterSource` in Application, implemented by an EF class next to `EfEntrySource`. Characters load once per reading session, and again on Restart.

## Application

- `EditorAuthoringService` exposes the character operations and returns `Result<T, EditorError>`.
- `GamebookValidation` adds an `UnknownSpeaker` warning (code, message, entry id) for every tagged line whose name has no matching character.

## Editor UI

- `MainWindow` gets a `TabControl` with **Entries** (the current layout) and **Characters**.
- `CharactersViewModel`: list of characters, selected character, Add, Rename, Delete, and a `ColorEditorViewModel`.
- `ColorEditorViewModel`: one `Color` source of truth exposed as `Hex`, `Red`, `Green`, `Blue` and `PickerColor`. Setting any updates the others; an invalid hex or out-of-range channel is rejected and the other values are not changed. Changes are saved on commit (button or Enter), with the standard unsaved-changes guard.
- The entry preview renders speaker tags in the character colour.
- Deleting or renaming a character that is used in entries shows a confirmation with the count of affected lines.

## Reader UI

- The story list renders each item as an inline run sequence: coloured speaker run plus normal text runs. Choice lines keep their existing style.
- Colours come from `MainWindowViewModel`, which holds the loaded palette.

## Errors and edge cases

- Tag text that is empty (`[]:`) or contains `]` is not a tag.
- A `[x]:` in the middle of a line is not a tag.
- Rename to an existing name (case-insensitive) fails without changes.
- Rename rewrite is atomic with the character update; failure leaves both unchanged.
- Colour parsing accepts `#RGB`, `#RRGGBB`, and `RRGGBB`; output is always `#RRGGBB` uppercase.

## Testing

- Domain: `SpeakerTagParser` (no tag, tag, multiple lines, mid-line, `]` in name, empty name), `NameColor` parse/format, name validation, `Story` segments and back/forward.
- Application: validation warning for unknown speakers; authoring service character operations.
- Infrastructure: character CRUD, rename rewrite atomicity, migration applies on a fresh and an existing database.
- Desktop: colour editor synchronisation (hex, RGB, picker), invalid input rejection, characters page add/rename/recolour/delete, reader renders coloured speaker runs and keeps them correct after back/forward.
