# Gamebook Solution Design

## Scope and delivery

The solution contains two Avalonia desktop applications that operate on one
SQLite gamebook database:

- `Gamebook.Desktop` is the reader. At startup, it presents a stored-entry
  picker so the user chooses the starting entry.
- `Gamebook.Editor` is the authoring tool. It follows the reader in delivery
  order and edits the same database.

Both executables are deployed into one user-writable installed application
directory and use the same database at `data\gamebook.db` beside that
directory. The installer must grant the current user write access to `data`.
The database is initialized through EF Core migrations and seeded only when
empty, so normal startup never overwrites user content.

Delivery is phased:

1. Shared projects, domain, persistence, migrations, sample data, and reader.
2. Authoring application model, authoring persistence, and basic editor shell.
3. Choice editing, searchable target selection, and placeholder creation.
4. Safe deletion, preview, editor navigation history, and graph validation.

## Projects and dependencies

```text
Gamebook.Desktop ─┐
                  ├──> Gamebook.Application ───> Gamebook.Domain
Gamebook.Editor ──┤              ^
                  │              │
                  └──> Gamebook.Infrastructure ┘
```

`Gamebook.Domain` contains immutable gamebook data and pure logic only. It
does not reference Avalonia, EF Core, SQLite, dependency injection, or logging.

`Gamebook.Application` depends on Domain and owns application-specific
contracts and use cases. It does not reference Avalonia or EF Core.

`Gamebook.Infrastructure` implements those contracts with EF Core and SQLite.
EF entities and exceptions do not leave this project.

The two desktop projects are separate executables. They compose standard
dependency injection and contain the Avalonia views, dialogs, and ViewModels.
This keeps reader and authoring concerns separate without duplicating the
domain or creating a plugin system.

## Shared domain and reader

The domain models `ActId`, `ChapterId`, `SceneId`, `EntryCode`, and composite
`EntryId` as strongly typed immutable value objects. `Entry`, `Paragraph`, and
`Choice` are immutable records using `ImmutableArray` for ordered content.

The reader state is immutable:

```text
ReaderState
  Current: ReadingFrame
  Back: ImmutableStack<ReadingFrame>
  Forward: ImmutableStack<ReadingFrame>
```

`ReadingFrame` owns the trail of entries. Its transcript and current choices
are derived, not separately synchronized.

The reader uses a pure message/reducer/effect loop:

```text
ViewModel message
  -> ReaderReducer.Update(state, message)
  -> new state + optional LoadEntry effect
  -> effect runner / IEntrySource
  -> EntryLoaded(Result<Entry, ReaderError>)
  -> ReaderReducer.Update(...)
```

Following a choice pushes the whole frame to Back and clears Forward. Back and
Forward restore complete frames. Restart first receives UI confirmation, then
loads the persisted starting entry and clears both histories. Database I/O
never occurs in the reducer.

## Application contracts and authoring

The reader uses a narrow read contract:

```csharp
public interface IEntrySource
{
    Task<Result<Entry, ReaderError>> LoadEntry(
        EntryId id,
        CancellationToken cancellationToken);

    Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(
        CancellationToken cancellationToken);
}
```

The application also owns a narrow `IGamebookStartEntryStore` contract. It
loads and saves the canonical starting `EntryId`. Every reader launch displays
an entry picker preselected to the prior configured start, if one exists. The
user's selected entry updates configuration only; it never changes entry
content. Restart reads that same selected start. When the editor runs
whole-gamebook validation and no start is configured yet, it asks the editor
user to select one and persists that selection before analysis.

The editor uses a separate authoring-specific contract rather than generic CRUD:

```csharp
public interface IGamebookStore
{
    Task<Result<Entry, EditorError>> LoadEntry(
        EntryId id,
        CancellationToken cancellationToken);

    Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(
        CancellationToken cancellationToken);

    Task<Result<Unit, EditorError>> SaveEntry(
        Entry entry,
        CancellationToken cancellationToken);

    Task<Result<Unit, EditorError>> DeleteEntry(
        EntryId id,
        CancellationToken cancellationToken);

    Task<Result<bool, EditorError>> EntryExists(
        EntryId id,
        CancellationToken cancellationToken);

    Task<Result<ImmutableArray<EntryReference>, EditorError>>
        GetInboundReferences(
            EntryId id,
            CancellationToken cancellationToken);

    Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(
        CancellationToken cancellationToken);
}
```

The Application layer owns `SaveEntryCommand`, its UI-independent choice DTO,
paragraph parsing/formatting, draft validation, graph validation, and delete
orchestration.

An editor ViewModel holds intentionally mutable draft state. It converts that
state to a command; the Application layer parses blank-line-separated text into
paragraphs, validates it, builds an immutable `Entry`, and persists it through
`IGamebookStore`.

## Persistence

Infrastructure defines mutable EF entities and explicit configuration classes:

```text
Entries
  PK: Act, Chapter, Scene, Code

GamebookConfiguration
  PK: Singleton
  StartAct, StartChapter, StartScene, StartEntryCode
  optional composite FK: starting entry

Paragraphs
  PK: Act, Chapter, Scene, EntryCode, Ordinal
  FK: entry

Choices
  PK: SourceAct, SourceChapter, SourceScene, SourceEntryCode, Ordinal
  FK: source entry
  FK: target entry
```

Paragraph and choice ordering is represented by `Ordinal`. Choice source and
target foreign keys preserve graph integrity. `GamebookConfiguration` has zero
or one row and persists the selected canonical starting entry, which is the
root for reader restart and graph validation.

Every persistence operation uses a short-lived context from
`IDbContextFactory<GamebookDbContext>`. Read operations use `AsNoTracking()`.
Mappings between EF entities and immutable Domain records are explicit.

Saving an entry updates the aggregate transactionally; replacing child
paragraph/choice rows is acceptable initially. Expected database/provider
failures are translated at this boundary to `ReaderError` or `EditorError`.

Deleting first queries inbound references. It is rejected with structured
reference data when any exist; it never cascades by silently rewriting or
removing incoming choices. Deletion is also blocked if the entry is the
configured start entry, with an explicit `EntryIsConfiguredStart` error. The
user must choose another start through the reader picker or validation start
selector before deleting it.

## Editor behavior

The editor displays entries in an Act, Chapter, Scene, Entry tree. Empty
entries are marked as placeholders. Existing entry identity is read-only; New
creates an unsaved draft.

The prose editor is a multiline Unicode text box. One or more blank lines split
paragraphs. The parser normalizes line endings, removes separator-only
whitespace, preserves meaningful internal whitespace, and avoids empty
paragraphs. Formatting is stable for load-edit-save cycles.

Choice rows expose mutable text and nullable target draft values, plus Add,
Remove, Move Up, Move Down, target selection, and Open Target. A searchable
target picker matches each ID component and the formatted composite ID.

When a target does not exist, the picker can create and immediately persist an
empty entry with the selected ID. This placeholder has no paragraphs or choices
and remains a valid foreign-key target. It is visually distinguished but is not
a new domain state.

The editor maintains `IsDirty` from a snapshot of the loaded or saved draft.
Before selection changes, target navigation, New, reload, or close, it presents
Save, Discard, and Cancel:

- Save validates and persists; navigation proceeds only on success.
- Discard restores the baseline and navigates.
- Cancel keeps the current draft unchanged.

Editor Back and Forward record entry-to-entry editing navigation separately from
the reader history. New navigation after Back clears Forward.

Preview renders the current unsaved draft and uses choice activation only to
navigate the editor after dirty-state handling; it does not start a reader
session.

Delete failures display each inbound source entry and its choice text. Each
reference has an Open action that uses the same dirty-state navigation guard.
Validation results display severity, code, message, and related entry. A
double-click or Open action likewise navigates to the related entry through
that guard.

## Validation

Entry save validation requires non-empty identity components, non-empty choice
text, a choice target, valid choice order, valid paragraph values, and existing
targets before final persistence. Self-links and cycles are valid.

Whole-gamebook validation loads all entries and runs pure graph analysis. It
returns structured `GamebookValidationIssue` records containing severity, stable
code, human-readable message, and optional related `EntryId`.

It uses the configured canonical start entry. If none exists, the editor
requests a start-entry selection and persists it before validation. The reader
uses that same persisted entry for Restart after the confirmation dialog.

It reports:

- errors for broken targets and invalid persisted choices;
- warnings for empty entries, unreachable entries, and non-start entries with
  no inbound references;
- informational endings for entries with no choices;
- optional warnings for exact duplicate choices.

Traversal is iterative and cycle-safe. Validation does not mutate data or block
editing because of warnings.

## Error handling

`Result<T, TError>` and `Option<T>` are small shared functional abstractions.
Reader operational failures use value-based `ReaderError` cases; authoring
operational failures use reusable error cases or `EditorError` cases such as
entry-already-exists, missing entry, inbound references, invalid draft, and
database failure.

Expected operational conditions travel as error values. Programming defects are
not broadly caught or disguised as operational errors.

## Testing

Domain tests cover reader reducer transitions, history invariants, transcript
ordering, and failure preservation. Application tests use fakes for
`IEntrySource` and `IGamebookStore`.

Authoring tests cover paragraph parsing/formatting, valid and invalid draft
construction, choice ordering, placeholder flows, deletion blocking, and graph
analysis including cycles and self-links.

Infrastructure integration tests use isolated real SQLite databases, never EF
Core InMemory. They cover migrations, idempotent seeding, composite IDs,
Unicode, order reconstruction, target integrity, inbound-reference queries,
transaction behavior, and error translation.

Avalonia testing remains focused on UI-independent ViewModel behavior rather
than broad visual automation.
