# Task: Build an Avalonia gamebook editor for the existing Gamebook solution

Add a second desktop application to the existing Gamebook solution: an editor for creating and maintaining the gamebook content consumed by the reader application.

The editor should use the same domain concepts, EF Core/SQLite persistence model, and overall architectural direction as the reader application.

The editor is an authoring tool. It should make it practical to create entries, write paragraph-based prose, add dynamic choices that link to other entries, validate the graph, and navigate efficiently while editing.

Do not duplicate the gamebook domain model in a new editor-specific domain project.

---

# Existing solution assumptions

Assume the solution already contains approximately:

```text
Gamebook.sln

src/
    Gamebook.Domain/
    Gamebook.Application/
    Gamebook.Infrastructure/
    Gamebook.Desktop/

tests/
    Gamebook.Domain.Tests/
    Gamebook.Application.Tests/
    Gamebook.Infrastructure.Tests/
```

The existing reader uses:

- .NET 10
- modern C#
- Avalonia UI
- EF Core
- SQLite
- `Microsoft.EntityFrameworkCore.Sqlite`
- immutable domain state
- explicit application boundaries
- functional error handling with `Result<T, TError>` and `Option<T>`
- xUnit v3

The editor should integrate with this architecture rather than introduce a separate stack.

---

# Technology choices

Use:

- .NET 10
- modern C#
- Avalonia UI
- Entity Framework Core with SQLite
- standard Microsoft dependency injection if DI is already used in the solution
- existing `Result<T, TError>` / `Option<T>` abstractions from the solution
- xUnit v3 for tests

Do NOT introduce:

- WPF
- WinForms
- a separate ORM
- Dapper
- MediatR
- AutoMapper
- a generic repository
- a generic Unit of Work
- Reactive Extensions unless a concrete stream-oriented requirement appears
- ReactiveUI unless plain Avalonia/MVVM becomes unnecessarily awkward
- EF Core dependencies into the Domain or Application projects
- long-lived `DbContext` instances in ViewModels

---

# Core architectural principle

The editor is another adapter over the same gamebook domain and persistence model.

The domain stays immutable.

The editor UI, however, is allowed to contain mutable temporary editing state.

That distinction is intentional:

```text
mutable editor draft state
        |
        v
validation / parsing
        |
        v
immutable domain Entry
        |
        v
application persistence boundary
        |
        v
EF Core / SQLite
```

Do not force the editor's transient ViewModel state to be immutable merely for stylistic consistency.

The mutable editing buffer is not domain state.

---

# Solution structure

Add approximately:

```text
src/
    Gamebook.Editor/
        App.axaml
        MainWindow.axaml
        MainWindow.axaml.cs

        Views/
            EntryEditorView.axaml
            TargetPickerDialog.axaml
            ConfirmationDialog.axaml
            ValidationResultsView.axaml

        ViewModels/
            MainWindowViewModel.cs
            EntryEditorViewModel.cs
            ChoiceDraftViewModel.cs
            TargetPickerViewModel.cs
            ValidationResultsViewModel.cs

        Services/
            DialogService.cs
            EditorNavigationService.cs
```

Extend the existing Application project with authoring use cases:

```text
Gamebook.Application/
    Authoring/
        IGamebookStore.cs
        SaveEntryCommand.cs
        EntryDraftParser.cs
        EntryValidation.cs
        GamebookValidation.cs
        EditorErrorBase.cs
```

Extend Infrastructure only as needed for EF Core implementations.

Do NOT create:

```text
Gamebook.Editor.Domain
```

The editor and reader share the same `Gamebook.Domain`.

---

# Main editor UI

Create a desktop editor with a layout approximately like this:

```text
┌────────────────────────────────────────────────────────────────────────────┐
│ New   Save   Delete                         Validate        Preview         │
├─────────────────┬──────────────────────────────────────────────────────────┤
│                 │ Act:     [ Act I        ]                                │
│ Entries         │ Chapter: [ Chapter 2    ]                                │
│                 │ Scene:   [ Library      ]                                │
│ Act I           │ Entry:   [ 4A           ]                                │
│ ├─ Chapter 1    │                                                          │
│ │  ├─ Scene A   │ Text                                                     │
│ │  │  ├─ 1      │ ┌──────────────────────────────────────────────────────┐ │
│ │  │  └─ 2A     │ │ Atlas looked up from the papers scattered across   │ │
│ │  └─ Scene B   │ │ the table.                                           │ │
│ └─ Chapter 2    │ │                                                      │ │
│    └─ Library   │ │ "Tee Cee sent you, didn't he?"                       │ │
│       ├─ 4A     │ │                                                      │ │
│       ├─ 4B     │ │ ...                                                  │ │
│       └─ 4C     │ └──────────────────────────────────────────────────────┘ │
│                 │                                                          │
│                 │ Choices                                                  │
│                 │ ┌──────────────────────────────────────────────────────┐ │
│                 │ │ [Ask about Sizi             ] -> [I/2/Library/4B]   │ │
│                 │ │ [Look at the contracts      ] -> [I/2/Library/4C]   │ │
│                 │ │ [Ask about Mara             ] -> [I/3/Lab/1]        │ │
│                 │ └──────────────────────────────────────────────────────┘ │
│                 │                 [+ Add choice]                           │
└─────────────────┴──────────────────────────────────────────────────────────┘
```

The precise layout can differ if a better Avalonia design emerges, but preserve the main concepts:

- hierarchical entry navigation
- metadata fields
- multiline prose editor
- dynamic choice editor
- toolbar actions
- preview
- validation feedback

---

# Entry tree

Display all entries in a hierarchical tree:

```text
Act
  Chapter
    Scene
      Entry
```

Use an Avalonia `TreeView` or equivalent.

Selecting an entry loads it into the editor.

The tree should show at minimum:

- Act
- Chapter
- Scene
- Entry code

Entry codes are alphanumeric.

Examples:

```text
1
4A
4B
7C
```

Do not sort entry codes numerically unless a correct natural ordering implementation exists.

A basic ordinal/culture-safe string sort is acceptable initially, but avoid converting codes to integers.

---

# Entry metadata

The editor must allow creating/editing the full `EntryId`:

```csharp
public readonly record struct EntryId(
    ActId Act,
    ChapterId Chapter,
    SceneId Scene,
    EntryCode Code);
```

Provide editable fields for:

- Act
- Chapter
- Scene
- Entry code

When editing an existing entry, changing its identity is potentially a graph-wide operation because choices may refer to it.

For the first version:

- either make the identity read-only after initial creation
- or implement rename as an explicit transactional operation that updates inbound references safely

Prefer the simpler option initially:

> Existing entry identity is read-only. Rename can be added later.

---

# Text editing

Use a multiline Avalonia `TextBox` for entry prose.

Requirements:

- arbitrary Unicode
- multiline editing
- normal copy/paste
- word wrapping
- vertical scrolling
- no rich-text requirement
- no Markdown interpretation in the initial version

The persisted domain model still uses:

```csharp
ImmutableArray<Paragraph>
```

The editor presents those paragraphs as ordinary prose.

---

# Paragraph parsing

Treat one or more blank lines as paragraph separators.

Example editor text:

```text
Atlas looked up from the papers scattered across the table.

"Tee Cee sent you, didn't he?"

You glance at the eight sheets in front of him.
```

should become:

```text
Paragraph 0:
Atlas looked up from the papers scattered across the table.

Paragraph 1:
"Tee Cee sent you, didn't he?"

Paragraph 2:
You glance at the eight sheets in front of him.
```

Implement paragraph conversion as pure functions.

Suggested API:

```csharp
public static ImmutableArray<Paragraph> ParseParagraphs(string text);

public static string FormatParagraphs(
    ImmutableArray<Paragraph> paragraphs);
```

Requirements:

- normalize CRLF/LF differences
- trim separator-only whitespace
- preserve meaningful whitespace inside a paragraph
- do not create empty paragraphs from repeated blank lines
- formatting/parsing should be stable enough for a load-edit-save cycle

Add unit tests for:

- one paragraph
- several paragraphs
- multiple blank separator lines
- CRLF
- LF
- Unicode
- leading/trailing blank lines
- empty text

---

# Choice editing

Each entry can contain zero or more choices.

A choice contains:

```csharp
public sealed record Choice(
    string Text,
    EntryId Target);
```

The editor should render a dynamic editable row for each choice.

Each row should contain approximately:

```text
[ choice display text........................ ] -> [ target entry ] [Open] [Remove]
```

Provide:

- editable choice text
- target entry selector
- open-target action
- remove-choice action

Add a button:

```text
+ Add choice
```

that appends a new choice draft row.

The ordering of choice rows must be preserved and persisted via the existing `Ordinal` field.

---

# Choice draft state

Do not directly edit immutable domain `Choice` records in the ViewModel.

Use mutable UI draft state, for example:

```csharp
public sealed class ChoiceDraftViewModel
{
    public string Text { get; set; } = "";

    public EntryId? Target { get; set; }

    public bool HasTarget => Target is not null;
}
```

The exact implementation may use observable properties/commands appropriate for Avalonia.

This draft object is UI state, not a domain entity.

---

# Target picker

Do not use one giant ComboBox containing every entry.

Create a searchable target picker dialog.

Suggested UI:

```text
┌─ Select target ─────────────────────────────────────┐
│ Search: [ library 4                               ] │
│                                                    │
│ Act I / Chapter 2 / Library / 4A                   │
│ Act I / Chapter 2 / Library / 4B                   │
│ Act I / Chapter 2 / Library / 4C                   │
│                                                    │
│                              [Cancel] [Select]      │
└────────────────────────────────────────────────────┘
```

Search should match at minimum:

- Act
- Chapter
- Scene
- Entry code
- formatted full composite ID

Search should be case-insensitive.

The target picker should support keyboard navigation if Avalonia makes this straightforward.

---

# Open target

Each choice row should provide an `Open` action.

When invoked:

- navigate the editor to the target entry
- respect unsaved-change handling before leaving the current entry

This should make graph navigation during authoring fast.

---

# Linking to an entry that does not exist yet

Authoring commonly requires creating a link before the target content has been written.

Do not remove foreign-key integrity merely to support this workflow.

Instead, support placeholder entry creation.

If the desired target does not exist, the target picker should allow:

```text
Create entry Act I / Chapter 3 / Courtyard / 7B
```

Creating the placeholder should:

- create a valid entry row
- use the selected `EntryId`
- have zero paragraphs
- have zero choices
- preserve referential integrity
- become selectable as the choice target

The editor tree should visually distinguish empty placeholder entries.

For example:

```text
⚠ 7B
```

or another unobtrusive indicator.

Do not encode "placeholder" as a new domain state unless needed.

It can initially be derived from:

```text
Paragraphs.Count == 0
```

Optionally also inspect choices if useful.

---

# New entry workflow

The `New` action should:

1. prompt for:
   - Act
   - Chapter
   - Scene
   - Entry code
2. validate the proposed ID
3. check whether the entry already exists
4. create/load an empty editor draft
5. persist only when the user saves, unless placeholder creation explicitly requires immediate persistence

For ordinary `New`, prefer unsaved draft creation first.

For "create missing target", immediate placeholder persistence is acceptable because referential integrity requires it.

---

# Save workflow

Saving is not merely "write ViewModel values to EF entities".

Use an application-level use case.

Suggested input:

```csharp
public sealed record SaveEntryCommand(
    EntryId Id,
    string Text,
    ImmutableArray<ChoiceDraft> Choices);
```

If `ChoiceDraft` is editor-specific, use an Application DTO rather than referencing a UI ViewModel type.

The save pipeline should be conceptually:

```text
editor draft
    |
    v
parse paragraphs
    |
    v
validate draft
    |
    v
construct immutable Entry
    |
    v
Result<Entry, EntryValidationError>
    |
    v
persist through application boundary
```

The pure transformation from editor input to domain `Entry` should be testable independently from EF Core.

---

# Entry validation

Validate at minimum:

- Act is not empty
- Chapter is not empty
- Scene is not empty
- Entry code is not empty
- each choice text is non-empty
- each choice has a target
- each target exists before final persistence
- choice ordering is valid
- paragraph parser does not produce invalid values

Do NOT automatically reject self-links.

This may be a legitimate gamebook construct:

```text
4A -> 4A
```

Do NOT automatically reject cycles.

Cycles may be intentional.

Optionally warn about duplicate choices that have the same text and same target, but do not invent business rules without a clear requirement.

---

# Persistence abstraction

The reader should keep its existing read-focused API.

The editor should use a dedicated authoring abstraction rather than expanding the reader API into a generic CRUD repository.

Suggested interface:

```csharp
public interface IGamebookStore
{
    Task<Result<Entry, EditorErrorBase>> LoadEntry(
        EntryId id,
        CancellationToken cancellationToken);

    Task<Result<ImmutableArray<EntryId>, EditorErrorBase>> GetEntryIds(
        CancellationToken cancellationToken);

    Task<Result<Unit, EditorErrorBase>> SaveEntry(
        Entry entry,
        CancellationToken cancellationToken);

    Task<Result<Unit, EditorErrorBase>> DeleteEntry(
        EntryId id,
        CancellationToken cancellationToken);

    Task<Result<bool, EditorErrorBase>> EntryExists(
        EntryId id,
        CancellationToken cancellationToken);

    Task<Result<ImmutableArray<EntryReference>, EditorErrorBase>> GetInboundReferences(
        EntryId id,
        CancellationToken cancellationToken);
}
```

The exact method set may be refined.

Do not turn this into:

```text
IRepository<T>
```

Keep it specific to gamebook authoring.

---

# EF Core implementation

Implement `IGamebookStore` in Infrastructure using the existing `GamebookDbContext`.

Requirements:

- use short-lived DbContexts
- prefer `IDbContextFactory<GamebookDbContext>`
- use `AsNoTracking()` for reads
- use explicit persistence-to-domain mapping
- do not expose EF entities outside Infrastructure
- do not expose `IQueryable`
- preserve paragraph ordering
- preserve choice ordering
- save Entry + Paragraphs + Choices transactionally
- keep source/target foreign-key relationships valid

For updating an existing entry, replacing child paragraph/choice rows is acceptable for the initial implementation if done transactionally and clearly.

Do not optimize prematurely.

---

# Save transaction semantics

Saving an entry should be atomic.

Either:

- all metadata/content/choices are saved
- or nothing changes

Do not leave partially updated entries if persistence fails.

Expected EF/database failures should be translated to `EditorErrorBase` / existing error value types.

Do not leak EF Core or SQLite exceptions into Application or Domain.

---

# Delete behavior

Deletion must respect inbound references.

Before deleting an entry:

1. query all choices that target it
2. if inbound references exist, block deletion
3. show the references to the user

Example UI:

```text
Cannot delete entry 4A.

The following choices reference it:

Act I / Chapter 1 / Hall / 3
    "Enter the library"

Act I / Chapter 2 / Stairs / 7B
    "Go back downstairs"

[Open reference]                                  [Close]
```

Do not cascade-delete inbound choices silently.

Do not automatically rewrite those choices.

For the first version, deletion should only succeed if there are no inbound references.

Deleting an entry should also delete its own Paragraph and outgoing Choice rows through configured cascade behavior or explicit deletion.

---

# Dirty state

Track unsaved changes.

The editor should know whether the current draft differs from the loaded/saved state.

Expose something like:

```csharp
bool IsDirty
```

This does not need to be modeled as immutable domain state.

Dirty state should become true when the user changes:

- text
- a choice text
- a choice target
- choice ordering
- choice count
- any editable metadata for a new draft

---

# Unsaved changes confirmation

If the user attempts to:

- select another entry
- open a choice target
- create a new entry
- close the editor
- reload current content

while `IsDirty == true`, show:

```text
You have unsaved changes.

[Save] [Discard] [Cancel]
```

Semantics:

## Save

- validate
- persist
- navigate only if save succeeds

## Discard

- discard current draft
- continue navigation

## Cancel

- remain on current entry
- keep current draft unchanged

---

# Preview

Add a `Preview` mode/action.

The preview should render the current draft approximately as the reader would:

```text
Atlas looked up from the papers scattered across the table.

"Tee Cee sent you, didn't he?"

You glance at the eight sheets in front of him.


[ Ask about Sizi ]

[ Look at the contracts ]

[ Ask about Mara ]
```

Preview must work against the current unsaved draft.

Do not require saving first.

This is an editor preview, not the full game runtime.

When a preview choice is activated:

- navigate the editor to the choice target
- do not run a separate game session
- respect unsaved changes handling

Reuse reader presentation components where practical, but do not tightly couple Editor to the reader ViewModel.

Prefer extracting reusable presentation-level controls/components if duplication becomes obvious.

---

# Editor navigation history

Implement lightweight editor navigation history for entry-to-entry movement.

Support:

- Back
- Forward

This history is independent from the gamebook reader's story navigation history.

Example:

```text
editing 4A
-> open choice target 7B
-> open target 12
-> Back
```

should return to 7B.

When navigating to a new entry after going Back, clear Forward.

Use a small editor-specific navigation component or service.

Do not reuse the game runtime reducer if its semantics do not fit.

---

# Validate Gamebook

Add a toolbar action:

```text
Validate Gamebook
```

This performs whole-gamebook structural validation.

The validation engine should load the gamebook graph and report issues without mutating data.

Prefer pure graph-analysis functions once the data is loaded.

---

# Whole-gamebook validation rules

At minimum detect:

## Error: broken target

A choice refers to an entry that does not exist.

This should normally be prevented by foreign keys, but validation should still model the condition defensively where applicable.

## Warning: empty entry

An entry has no paragraphs.

This is useful for identifying placeholders.

## Info: ending

An entry has zero choices.

This is not an error.

Report it as an ending or informational result.

## Warning: unreachable entry

An entry cannot be reached from the configured starting entry.

## Warning: no inbound references

An entry has no inbound links, excluding the configured starting entry.

This may indicate orphaned content.

## Error: invalid choice

A choice has:

- blank text
- invalid target
- malformed persisted state

## Warning: duplicate choice

Optional:

Two choices in the same entry have identical text and target.

Treat this as a warning, not an error.

---

# Graph validation

Implement graph reachability as a pure function.

Suggested shape:

```csharp
public static ImmutableHashSet<EntryId> ReachableFrom(
    EntryId start,
    ImmutableDictionary<EntryId, Entry> entries);
```

Then unreachable entries can be derived from:

```csharp
entries.Keys.Except(reachable);
```

The exact implementation can use iterative traversal rather than recursion if that is simpler or safer.

The important requirement is that graph analysis is:

- deterministic
- side-effect free
- independently testable

Do not treat cycles as invalid.

The traversal must handle cycles safely.

---

# Validation result model

Use structured validation results rather than plain strings.

For example:

```csharp
public enum ValidationSeverity
{
    Info,
    Warning,
    Error
}

public sealed record GamebookValidationIssue(
    ValidationSeverity Severity,
    string Code,
    string Message,
    Option<EntryId> EntryId);
```

Use stable machine-readable codes such as:

```text
EMPTY_ENTRY
UNREACHABLE_ENTRY
NO_INBOUND_REFERENCE
INVALID_CHOICE
BROKEN_TARGET
ENDING
```

The exact names may be refined.

---

# Validation results UI

Display results in a list/table.

Each result should show:

- severity
- issue code
- message
- related entry, if any

Allow:

- double-click / Open action to navigate to the related entry
- filtering by severity if straightforward

Do not block normal editing merely because warnings exist.

Errors should block saving only when they relate to the entry currently being saved and make the persisted state invalid.

---

# Placeholder visualization

Empty entries should be visually distinguishable in the tree.

Examples:

```text
⚠ 7B
```

or:

```text
7B  [empty]
```

Use an unobtrusive indicator.

Do not rely only on color.

---

# Choice reordering

Choice order matters.

Provide a basic way to reorder choices.

Acceptable first-version approaches:

- Move Up / Move Down buttons
- keyboard commands
- drag-and-drop if straightforward

Prefer Move Up / Move Down over complex drag-and-drop if drag-and-drop adds disproportionate implementation complexity.

Persist the final order through `Ordinal`.

---

# Entry tree refresh

After:

- creating an entry
- saving a new entry
- deleting an entry
- creating a placeholder

refresh the tree while preserving selection where practical.

Avoid reloading the entire database after every keystroke.

A reload after persistence operations is acceptable.

---

# Search entries

Add a simple entry search/filter in the editor shell if implementation is straightforward.

Search should match:

- Act
- Chapter
- Scene
- Entry code
- composite ID

This is secondary to the core editor functionality.

Do not delay the first working editor slice for advanced search.

---

# Keyboard shortcuts

If straightforward, support common shortcuts:

```text
Ctrl+S     Save
Ctrl+N     New entry
Ctrl+F     Focus search
Alt+Left   Editor Back
Alt+Right  Editor Forward
```

Do not hard-code platform-inappropriate behavior if Avalonia provides a standard command mechanism.

---

# Error handling

Use the existing functional error-handling style.

Expected authoring failures should be represented as values.

Suggested hierarchy:

```csharp
public abstract record EditorErrorBase;

public sealed record EntryAlreadyExists(EntryId Id) : EditorErrorBase;

public sealed record EntryDoesNotExist(EntryId Id) : EditorErrorBase;

public sealed record EntryHasInboundReferences(
    EntryId Id,
    ImmutableArray<EntryReference> References)
    : EditorErrorBase;

public sealed record InvalidEntryDraft(
    ImmutableArray<EntryValidationIssueBase> Issues)
    : EditorErrorBase;

public sealed record EditorDatabaseFailure(string Message)
    : EditorErrorBase;
```

Refine if the existing reader/application errors can be reused sensibly.

Do not duplicate error types merely because the caller is the editor.

Do not catch programming bugs and silently convert them to generic failures.

---

# ViewModel responsibilities

The editor ViewModels may contain mutable editing state.

They may:

- expose editable text
- expose editable metadata
- manage draft choice rows
- expose commands
- expose `IsDirty`
- expose selection state
- call Application services
- coordinate dialogs

They should NOT:

- directly instantiate or query `GamebookDbContext`
- contain EF Core entities
- expose `IQueryable`
- implement graph algorithms
- contain persistence mapping logic
- silently modify the database during ordinary field editing

---

# Application responsibilities

The Application layer should own authoring use cases such as:

- loading entries
- constructing domain `Entry` from editor input
- validating entry drafts
- saving entries
- checking inbound references before delete
- deleting entries
- loading graph data for validation

The Application layer must remain independent of:

- Avalonia
- EF Core
- SQLite provider types

---

# Domain responsibilities

The Domain project remains focused on gamebook concepts.

It may contain:

- `EntryId`
- `Entry`
- `Paragraph`
- `Choice`
- reusable pure domain validation if it truly belongs to the domain

It must not reference:

- editor ViewModels
- Avalonia
- EF Core
- database entities
- dialogs
- UI-specific validation messages

---

# Testing strategy

Add tests at the appropriate layers.

---

# Unit tests: paragraph parser

Test:

- empty input
- one paragraph
- multiple paragraphs
- repeated blank lines
- LF
- CRLF
- Unicode
- leading/trailing blank lines
- round-trip formatting where meaningful

---

# Unit tests: entry draft construction

Test:

- valid draft becomes immutable `Entry`
- blank choice text fails validation
- missing target fails validation
- self-target is allowed
- zero choices is allowed
- zero paragraphs may be allowed but should produce a warning if that is how validation is modeled
- choice order is preserved

---

# Unit tests: graph validation

Test:

- all nodes reachable
- one unreachable node
- disconnected subgraph
- cycles
- self-cycle
- ending node
- no-inbound-reference detection
- configured start entry is not incorrectly flagged as orphaned
- empty placeholder warning
- duplicate choice warning if implemented

---

# Unit tests: editor navigation

Test:

- navigate A -> B -> C
- Back returns B
- Forward returns C
- Back then navigate to D clears Forward
- dirty-state navigation can be cancelled at the orchestration level

---

# Application tests

Use fakes for `IGamebookStore`.

Do not mock EF Core internals.

Test:

- save orchestration
- save failure leaves editor on current draft
- delete blocked by inbound references
- placeholder creation flow
- opening target through editor navigation
- whole-gamebook validation orchestration

---

# EF Core integration tests

Use the real SQLite provider.

Do NOT use EF Core InMemory provider as a replacement for relational behavior.

Test:

- create entry
- update entry prose
- update choices
- preserve choice order
- preserve paragraph order
- placeholder entry creation
- foreign-key integrity
- inbound reference lookup
- deletion blocked at application layer
- deleting an unreferenced entry removes its paragraphs/outgoing choices
- save transaction rollback on failure where practical to exercise
- alphanumeric entry codes
- Unicode prose

Use isolated temporary SQLite databases.

---

# UI behavior tests

Do not over-invest in UI automation initially.

Test UI-independent ViewModel behavior where useful.

Prioritize:

- Domain
- Application
- Persistence

over brittle visual tests.

---

# First implementation slice

Implement incrementally.

## Phase 1 — Authoring application model

Create:

- `IGamebookStore`
- authoring error types
- entry draft DTO/command
- paragraph parser/formatter
- entry validation
- graph validation primitives
- tests

No Avalonia UI changes yet.

## Phase 2 — EF Core authoring persistence

Implement:

- load all Entry IDs
- load Entry
- save Entry
- create Entry
- delete Entry
- inbound reference lookup
- placeholder creation support

Add integration tests.

## Phase 3 — Basic editor shell

Create `Gamebook.Editor`.

Implement:

- entry tree
- select/load entry
- metadata display
- multiline text editing
- save
- new
- dirty state
- unsaved-change dialog

At this point, the editor should already be useful for prose-only entries.

## Phase 4 — Choices

Add:

- choice rows
- add/remove
- target picker
- target search
- open target
- choice ordering
- placeholder target creation

## Phase 5 — Delete

Add:

- delete
- inbound reference check
- reference list dialog
- open referencing entry

## Phase 6 — Preview and editor history

Add:

- preview
- preview choice navigation
- editor Back/Forward history

## Phase 7 — Whole-gamebook validation

Add:

- graph loading
- validation engine
- validation results UI
- navigation from validation issue to entry

## Phase 8 — Cleanup

Review:

- dependency direction
- EF Core leakage
- ViewModel responsibilities
- duplicate logic with reader
- reusable presentation controls
- transaction boundaries
- test coverage
- error handling
- naming

Do not add frameworks merely during cleanup.

---

# First deliverable

Before editing files, inspect the existing repository and produce a short implementation plan containing:

1. how the editor will integrate with the current projects
2. new projects/files to add
3. which existing abstractions can be reused
4. proposed `IGamebookStore` API
5. editor draft model
6. paragraph parsing strategy
7. target picker strategy
8. placeholder-entry strategy
9. dirty-state navigation strategy
10. delete/inbound-reference strategy
11. graph validation design
12. EF Core transaction/lifetime strategy
13. first vertical slice

Do not ask for confirmation unless a requirement is genuinely ambiguous or implementation-blocking.

Implement the phases incrementally.

Run build and tests after every meaningful phase.

Do not knowingly leave the solution broken between phases.

---

# Definition of Done

The editor is complete when:

1. the solution builds cleanly
2. all automated tests pass
3. `Gamebook.Editor` runs on Windows 10
4. existing entries appear in an Act -> Chapter -> Scene -> Entry hierarchy
5. selecting an entry loads it for editing
6. entry prose is editable in a multiline Unicode text editor
7. blank-line-separated prose is persisted as ordered paragraphs
8. loading an entry reconstructs editor text from persisted paragraphs
9. new entries can be created
10. existing entries can be saved
11. unsaved changes are detected
12. navigation away from dirty content asks Save / Discard / Cancel
13. dynamic choice rows can be added
14. choice rows can be removed
15. choice order can be changed
16. every choice can select a target entry
17. target selection is searchable
18. target entries can be opened directly from choice rows
19. links to not-yet-written content can create placeholder entries
20. placeholder entries remain valid database rows with referential integrity
21. empty placeholders are visually distinguishable
22. preview renders the current unsaved draft
23. preview choice actions navigate to the target editor entry
24. editor Back/Forward navigation works
25. branching after editor Back clears Forward
26. deletion is blocked when inbound references exist
27. inbound references are displayed to the user
28. unreferenced entries can be deleted safely
29. saving an entry is transactional
30. EF entities do not leak outside Infrastructure
31. no long-lived `DbContext` is stored in a ViewModel
32. no `IQueryable` leaks outside Infrastructure
33. the editor uses the same immutable gamebook domain model as the reader
34. whole-gamebook validation detects unreachable entries
35. whole-gamebook validation identifies empty placeholders
36. whole-gamebook validation identifies endings
37. graph validation handles cycles safely
38. validation results can navigate to the affected entry
39. self-links and cycles are not rejected merely for existing
40. README documentation explains how to run the editor and how editor data maps to the SQLite gamebook structure
