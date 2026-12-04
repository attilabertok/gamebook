# Task: Build a functional-style C# desktop gamebook reader

Create a new C# desktop application that implements a "choose your own adventure" / gamebook reader.

The application should use modern C# and .NET, with a deliberately functional architecture: immutable domain state, explicit state transitions, functional error handling, and a functional core / imperative shell separation.

Do not over-engineer the solution. Prefer small, explicit abstractions over frameworks or generic infrastructure.

---

# Technology choices

Use:

- .NET 10
- Modern C#
- Avalonia UI
- SQLite
- Entity Framework Core with the SQLite provider
- `Microsoft.EntityFrameworkCore.Sqlite`
- `System.Collections.Immutable`
- xUnit v3 for tests

Do NOT use:

- WPF
- WinForms
- Dapper or another micro-ORM
- MediatR
- AutoMapper
- a generic repository abstraction
- a generic Unit of Work abstraction
- a long-lived `DbContext` owned by the ViewModel
- a DI container beyond the standard `Microsoft.Extensions.DependencyInjection` facilities if DI is needed
- Reactive Extensions unless a concrete stream-oriented requirement emerges
- ReactiveUI unless Avalonia binding becomes significantly simpler with it; prefer plain Avalonia/MVVM first
- exceptions for expected domain/application failures

The application is local and single-user. There is no server component.

---

# Architectural principles

The application should follow a functional-core / imperative-shell architecture.

The core game/navigation logic must be deterministic and side-effect free.

Prefer:

- immutable records
- `readonly record struct` for small value objects
- pure functions
- expression-oriented code where readable
- pattern matching
- discriminated-union-like record hierarchies
- explicit error values
- `Result<T, TError>`
- `Option<T>` where absence is expected and meaningful
- `ImmutableArray<T>` and `ImmutableStack<T>` where appropriate
- functions that transform old state into new state

Avoid:

- mutable domain entities
- domain objects with setters
- hidden global state
- service locators
- mutable singleton state
- broad `try/catch` blocks
- throwing exceptions for expected situations such as "entry not found"
- putting business/navigation logic into Avalonia ViewModels

Side effects should be pushed to the boundaries:

- EF Core / SQLite access
- UI interaction
- confirmation dialogs
- logging
- filesystem access

Entity Framework Core is an infrastructure concern. The domain model must not depend on EF Core attributes, `DbContext`, change tracking, lazy-loading proxies, or persistence-specific collection types.

It is acceptable for persistence entities inside the infrastructure project to be mutable if that makes EF Core mapping simpler. That mutability must not leak into the domain model.

---

# Domain

The content is organized hierarchically:

1. Act
2. Chapter
3. Scene
4. Entry

Each entry has an alphanumeric entry code.

Examples:

- `3`
- `4A`
- `4B`
- `4C`

Do not model the entry code as an integer.

Use strongly typed identifiers, approximately like:

```csharp
public readonly record struct ActId(string Value);
public readonly record struct ChapterId(string Value);
public readonly record struct SceneId(string Value);
public readonly record struct EntryCode(string Value);

public readonly record struct EntryId(
    ActId Act,
    ChapterId Chapter,
    SceneId Scene,
    EntryCode Code);
```

The precise implementation may be adjusted if there is a compelling reason, but preserve strong typing.

An entry contains:

- zero or more paragraphs
- zero or more choices

A paragraph is Unicode plain text.

A choice contains:

- display text
- the `EntryId` of the target entry

Model these as immutable domain data, for example:

```csharp
public sealed record Paragraph(string Text);

public sealed record Choice(
    string Text,
    EntryId Target);

public sealed record Entry(
    EntryId Id,
    ImmutableArray<Paragraph> Paragraphs,
    ImmutableArray<Choice> Choices);
```

An entry with zero choices represents an ending.

---

# Reader semantics

When the application starts, load a configured starting entry.

The reader displays all paragraphs accumulated along the current path.

Initially:

```text
Entry A
```

If A links to B and the user chooses B:

```text
Entry A paragraphs

Entry B paragraphs
```

If B links to C:

```text
Entry A paragraphs

Entry B paragraphs

Entry C paragraphs
```

Only the choices belonging to the CURRENT entry are displayed.

Therefore after navigating A -> B -> C:

- transcript = paragraphs from A + B + C
- visible choices = choices from C

The UI should NOT imperatively append TextBlocks or remove/add buttons.

Instead, the application state should represent the entire current reader state, and the UI should render that state declaratively.

---

# Reading frame

Represent the currently accumulated reading path explicitly.

A suitable model is:

```csharp
public sealed record ReadingFrame(
    ImmutableArray<Entry> Trail);
```

with derived operations/properties such as:

- current entry
- flattened transcript
- current choices

Do not duplicate derived state unless there is a good reason.

For example, the transcript should preferably be derived from the trail rather than separately maintained and synchronized.

---

# Navigation history

Implement browser-like Back and Forward navigation.

The reader state should conceptually contain:

```csharp
public sealed record ReaderState(
    ReadingFrame Current,
    ImmutableStack<ReadingFrame> Back,
    ImmutableStack<ReadingFrame> Forward);
```

Required semantics:

## Following a choice

Given:

```text
A -> B -> C
```

navigating from C to D must:

- push the current reading frame onto Back
- append D to the trail
- make the resulting frame Current
- clear Forward

## Back

Back restores the entire previous reading frame.

Example:

Current transcript:

```text
A
B
C
```

Back produces:

```text
A
B
```

and C becomes available through Forward.

## Forward

Forward reverses a Back operation when possible.

## Branching after Back

Given:

```text
A -> B -> C
```

then:

```text
Back
```

to B, followed by navigation to D:

```text
A -> B -> D
```

must clear the Forward stack.

C must no longer be reachable through Forward.

## Home / Restart

Provide a Home button.

When pressed:

1. ask the user for confirmation
2. if confirmed, reload/reset the game to the initial entry
3. clear Back
4. clear Forward

Restart should be implemented as a state transition rather than UI-specific mutation.

---

# State transition architecture

Use an Elm/Redux-like update loop internally.

Represent user/system messages explicitly, for example:

```csharp
public abstract record ReaderMessageBase;

public sealed record FollowLink(EntryId Target) : ReaderMessageBase;
public sealed record GoBack : ReaderMessageBase;
public sealed record GoForward : ReaderMessageBase;
public sealed record Restart : ReaderMessageBase;

public sealed record EntryLoaded(
    Result<Entry, ReaderErrorBase> Result)
    : ReaderMessageBase;
```

The core state update should be a pure function conceptually similar to:

```csharp
UpdateResult Update(
    ReaderState state,
    ReaderMessageBase message);
```

Because loading an entry requires I/O, the pure update function must NOT directly access EF Core or SQLite.

Represent required side effects as data.

For example:

```csharp
public abstract record ReaderEffectBase;

public sealed record LoadEntry(EntryId Id)
    : ReaderEffectBase;
```

and:

```csharp
public sealed record UpdateResult(
    ReaderState State,
    Option<ReaderEffectBase> Effect);
```

You may refine these types if that improves correctness or readability.

The important invariant is:

```text
ReaderMessageBase
      |
      v
pure Update(state, message)
      |
      +----> new ReaderState
      |
      +----> optional effect description

effect runner
      |
      v
EF Core / SQLite / other side effect
      |
      v
new ReaderMessageBase
```

Do not execute database I/O from the reducer/update function.

---

# Functional error handling

Create a small, focused implementation of:

```csharp
Result<T, TError>
Option<T>
```

Do not build a large general-purpose FP library.

Support only operations that are genuinely useful, such as:

For `Result`:

- `Success`
- `Failure`
- `Map`
- `Bind`
- `Match`
- possibly `MapError`

For `Option`:

- `Some`
- `None`
- `Map`
- `Bind`
- `Match`

Make invalid states difficult or impossible to represent.

Expected failures should be modeled as values.

Use a domain/application error hierarchy similar to:

```csharp
public abstract record ReaderErrorBase;

public sealed record EntryNotFound(EntryId Id)
    : ReaderErrorBase;

public sealed record InvalidEntry(
    EntryId Id,
    string Reason)
    : ReaderErrorBase;

public sealed record DatabaseFailure(string Message)
    : ReaderErrorBase;
```

EF Core/provider exceptions should be caught at the infrastructure boundary and translated into a suitable `ReaderErrorBase`.

Do not leak `DbException`, `DbUpdateException`, provider-specific SQLite exceptions, or EF Core types into the functional core.

Unexpected programming defects do not need to be converted into `Result` values merely to avoid exceptions. Keep the distinction between expected operational failures and programmer errors.

---

# Persistence with Entity Framework Core

Use Entity Framework Core with the SQLite provider.

Do not use raw SQL for normal application persistence unless there is a demonstrated need that EF Core cannot reasonably handle.

Do not use a generic repository or generic Unit of Work. `DbContext` already provides persistence coordination; add only application-specific abstractions that are useful at architectural boundaries.

## DbContext lifetime

This is a desktop application, so do not keep one `DbContext` alive for the lifetime of the application or ViewModel.

Prefer `IDbContextFactory<GamebookDbContext>` or an equivalent short-lived-context approach.

A typical database operation should:

1. create a fresh context
2. execute the query asynchronously
3. materialize the result
4. map persistence data to immutable domain data
5. dispose the context

Register the factory using standard Microsoft dependency injection if DI is used.

## Tracking

Reader queries are read-only.

Use `AsNoTracking()` for normal reads.

Do not rely on EF Core change tracking as application/domain state.

The reader state is the immutable `ReaderState`, not the EF change tracker.

## Persistence model

Keep EF persistence concerns out of the domain project.

It is acceptable, and likely preferable, to define separate EF persistence entities inside the infrastructure project, for example:

```text
EntryEntity
ParagraphEntity
ChoiceEntity
```

These may use mutable properties/collections where required by EF Core.

Map them explicitly to immutable domain records when loading data.

Do not annotate domain records with EF persistence attributes.

## Schema

The relational model should contain separate tables for:

- Entries
- Paragraphs
- Choices

The logical schema should be equivalent to:

```text
Entries
-------
Act
Chapter
Scene
Code
PK (Act, Chapter, Scene, Code)

Paragraphs
----------
Act
Chapter
Scene
EntryCode
Ordinal
Text
PK (Act, Chapter, Scene, EntryCode, Ordinal)
FK -> Entries

Choices
-------
SourceAct
SourceChapter
SourceScene
SourceEntryCode
Ordinal
Text
TargetAct
TargetChapter
TargetScene
TargetEntryCode
PK (SourceAct, SourceChapter, SourceScene, SourceEntryCode, Ordinal)
FK source -> Entries
FK target -> Entries
```

Preserve paragraph and choice ordering through `Ordinal`.

Configure relationships, composite keys, required fields, maximum lengths where sensible, and indexes using `IEntityTypeConfiguration<T>` rather than putting extensive configuration in `OnModelCreating`.

Use explicit EF Core configuration classes, approximately:

```text
EntryEntityConfiguration
ParagraphEntityConfiguration
ChoiceEntityConfiguration
```

## Migrations

Use EF Core migrations as the source of truth for the database schema.

Create an initial migration.

At application startup, initialize the database safely and apply pending migrations before loading the starting entry.

Keep migration/application startup concerns in infrastructure/composition-root code, not in the domain.

## Seeding

Provide a small sample gamebook for development/testing.

Seed it through an explicit development/sample-data seeding component after migrations are applied.

Prefer a clear application-controlled seed routine over a large `HasData` configuration if the latter makes relational sample data awkward.

Seeding must be idempotent.

Do not overwrite an existing populated user database merely because the application starts.

## Query shape

Load a complete `Entry` aggregate including:

- its ordered paragraphs
- its ordered choices
- choice target IDs

Prefer a small number of clear EF Core queries over clever query abstractions.

Avoid accidental N+1 query behavior.

The application-facing persistence abstraction should be specific to this use case, for example:

```csharp
public interface IEntrySource
{
    Task<Result<Entry, ReaderErrorBase>> LoadEntry(
        EntryId id,
        CancellationToken cancellationToken);
}
```

`IEntrySource` belongs in the Application project.

Its EF Core implementation belongs in Infrastructure.

The abstraction is intentionally application-specific and should not grow CRUD methods that the reader does not need.

---

# Sample data

Create a small sample gamebook database automatically for development/testing.

It should contain enough data to demonstrate:

- multiple paragraphs
- multiple choices
- a branch
- Back
- Forward
- branching after Back
- at least one ending
- an alphanumeric entry code such as `4A`

Example topology:

```text
1
├── 2A
│   ├── 3
│   └── 4A
└── 2B
    └── 4B
```

Use readable placeholder prose.

Do not put meaningful production content into source code.

---

# Avalonia UI

Create a simple but polished desktop reader.

The main window should have three conceptual regions:

## Toolbar

At the top:

- Back button
- Forward button
- Home button

Back and Forward should be disabled when unavailable.

## Reading area

A vertically scrollable reading area displaying all accumulated paragraphs.

Paragraphs should:

- wrap naturally
- have readable spacing
- support arbitrary Unicode
- not be editable

Do NOT use a TextBox merely to display prose.

Prefer an `ItemsControl`, `ListBox`, or another suitable document-like arrangement using `TextBlock`s.

When a new entry is added, scroll to make the newly appended content visible.

Implement this without moving navigation/domain logic into the view.

## Choices

Below the text, dynamically display one button per choice of the current entry.

Each button:

- displays the choice text
- invokes navigation to the target `EntryId`

If the current entry has no choices, show an unobtrusive indication that the ending has been reached.

---

# ViewModel responsibilities

The ViewModel is an adapter between Avalonia and the application state.

It may:

- expose state-derived collections/properties
- expose commands
- raise property changed notifications
- invoke the application/controller/effect loop

It should NOT:

- contain navigation algorithms
- manipulate Back/Forward stacks directly
- query `DbContext` directly
- contain business rules
- mutate domain entities
- hold a long-lived EF Core context

Prefer deriving UI state from the immutable `ReaderState`.

---

# Confirmation dialog

Pressing Home must display a confirmation dialog.

Suggested wording:

```text
Restart the game?

Your current reading path will be cleared.
```

Buttons:

- Restart
- Cancel

Cancellation leaves state unchanged.

Keep the dialog interaction in the imperative/UI shell.

---

# Solution structure

Use approximately this structure:

```text
Gamebook.sln

src/
    Gamebook.Domain/
        EntryId.cs
        Entry.cs
        ReaderState.cs
        ReadingFrame.cs
        ReaderMessageBase.cs
        ReaderEffectBase.cs
        ReaderReducer.cs
        Result.cs
        Option.cs

    Gamebook.Application/
        ReaderController.cs
        IEntrySource.cs
        EffectRunner.cs

    Gamebook.Infrastructure/
        Persistence/
            GamebookDbContext.cs
            Entities/
                EntryEntity.cs
                ParagraphEntity.cs
                ChoiceEntity.cs
            Configuration/
                EntryEntityConfiguration.cs
                ParagraphEntityConfiguration.cs
                ChoiceEntityConfiguration.cs
            Migrations/
            EfEntrySource.cs
            DatabaseInitializer.cs
            SampleDataSeeder.cs

    Gamebook.Desktop/
        App.axaml
        MainWindow.axaml
        MainWindow.axaml.cs
        MainWindowViewModel.cs

tests/
    Gamebook.Domain.Tests/
    Gamebook.Application.Tests/
    Gamebook.Infrastructure.Tests/
```

This is guidance rather than an absolute file list.

Keep dependencies pointing inward.

`Gamebook.Domain` must not reference:

- Avalonia
- Entity Framework Core
- SQLite provider packages
- Microsoft.Extensions.*
- Rx
- logging libraries

`Gamebook.Application` may depend on Domain but must not depend on EF Core or Avalonia.

Infrastructure may depend on Application and Domain.

Desktop may depend on Application and Infrastructure as the composition root requires.

---

# Dependency direction

Keep the dependency direction approximately:

```text
Gamebook.Desktop
       |
       +--------------------+
       |                    |
       v                    v
Gamebook.Application   Gamebook.Infrastructure
       |                    |
       v                    |
Gamebook.Domain <-----------+
```

The domain is the innermost layer.

Persistence implementation details point toward application/domain abstractions, never the other way around.

---

# Testing strategy

The functional core should have comprehensive unit tests.

Prioritize behavior and invariants over implementation details.

At minimum test:

## Starting

- starting a game creates a transcript containing exactly the starting entry
- Back is unavailable
- Forward is unavailable

## Following links

- following a link appends the loaded entry to the trail
- the previous frame is pushed to Back
- only the new current entry's choices are active

## Back

- Back restores the exact previous ReadingFrame
- current state moves to Forward
- Back on an empty Back stack is safe

## Forward

- Forward restores the next frame
- Forward on an empty Forward stack is safe

## Branching

Given:

```text
A -> B -> C
Back
navigate to D
```

assert that:

```text
A -> B -> D
```

is current and Forward is empty.

## Restart

- Restart returns to the starting entry
- Back is empty
- Forward is empty
- transcript contains only the starting entry

## Transcript

- transcript preserves entry order
- paragraph order within each entry is preserved

## Errors

- an `EntryNotFound` result does not corrupt current reader state
- database failures do not partially update navigation history

Where useful, write property-style tests for invariants such as:

```text
Back(Forward(state)) == state
```

when both operations are valid.

Tests should not depend on Avalonia unless they specifically test UI behavior.

---

# EF Core integration testing

For persistence integration tests:

- use the real EF Core SQLite provider
- use isolated SQLite databases
- prefer a temporary database file or an in-memory SQLite database with a deliberately managed open connection
- apply migrations or otherwise exercise the real relational schema
- do NOT use the EF Core InMemory provider as a substitute for SQLite relational behavior

Test at minimum:

- migrations create the expected database
- seeding is idempotent
- a complete `Entry` can be reconstructed
- paragraph order is preserved
- choice order is preserved
- alphanumeric entry codes work
- an absent entry becomes `EntryNotFound`
- persistence/provider failures are translated at the infrastructure boundary
- choice source/target relationships are valid
- loading entries uses read-only/no-tracking semantics where appropriate

Do not mock `DbSet<T>`.

For application tests, fake `IEntrySource` instead of mocking EF Core internals.

---

# Code quality

Use:

- nullable reference types
- implicit usings where appropriate
- file-scoped namespaces
- records and record structs
- collection expressions where they improve readability
- pattern matching
- primary constructors only when they improve clarity
- cancellation tokens for asynchronous I/O
- async all the way through I/O code
- `AsNoTracking()` for reader queries
- explicit EF Core entity configuration classes

Avoid:

- unnecessary interfaces
- `BaseService`
- `BaseRepository`
- abstract classes without a domain reason
- utility/helper dumping grounds
- boolean parameters that obscure meaning
- `null` for expected optional values
- setters on domain models
- mutable collection properties on domain models
- static global application state
- long-lived `DbContext` instances
- exposing `IQueryable<T>` outside Infrastructure
- leaking EF entities outside Infrastructure
- lazy-loading proxies
- unnecessary comments that merely restate the code

Use names from the gamebook domain rather than technical generic names.

---

# Logging

Logging is optional for the first slice.

If logging is introduced:

- use `Microsoft.Extensions.Logging`
- use structured/semantic log messages
- log failures at the infrastructure/application boundary
- do not inject loggers into pure domain code
- do not use logging as a substitute for proper error values
- avoid logging full gamebook prose unless diagnostically necessary

---

# Rx

Do NOT introduce Rx in the initial implementation.

Normal navigation is request/response state transition logic, not an observable stream problem.

Rx may later be appropriate for features such as:

- debounced autosave
- filesystem/database hot reload
- timed choices
- keyboard event combinations
- merged UI event streams

Do not add it until one of these requirements exists.

---

# Implementation order

Implement this incrementally.

## Phase 1 — Domain

Create:

- strongly typed IDs
- Entry / Paragraph / Choice
- Result
- Option
- ReadingFrame
- ReaderState
- messages/effects
- pure reducer/update logic

Write unit tests first or alongside this code.

Do not create EF Core persistence or the Avalonia UI yet.

## Phase 2 — EF Core / SQLite

Create:

- EF persistence entities
- `GamebookDbContext`
- entity type configurations
- initial migration
- database initialization
- sample data seeding
- `EfEntrySource`
- integration tests

Demonstrate that an `Entry` with ordered paragraphs and choices can be reconstructed from the real SQLite provider.

Do not allow EF Core types or entities to leak into Domain or Application.

## Phase 3 — Application loop

Connect:

```text
message
-> reducer
-> effect
-> effect runner
-> IEntrySource / EF Core
-> result message
-> reducer
```

Test the workflow without Avalonia.

## Phase 4 — Avalonia

Add the desktop UI.

Bind the UI to immutable reader state.

Implement:

- transcript
- dynamic choice buttons
- Back
- Forward
- Home confirmation
- disabled navigation states
- scrolling

## Phase 5 — Cleanup

Review:

- dependency direction
- mutable state
- EF Core leakage
- DbContext lifetime
- tracking behavior
- exception boundaries
- unnecessary abstractions
- naming
- test coverage

Do not add additional architecture or frameworks during cleanup unless they solve an observed problem.

---

# First deliverable

Before changing files, inspect the repository and produce a short implementation plan containing:

1. proposed projects
2. dependency direction
3. core domain types
4. reducer/message/effect design
5. EF Core persistence model and mappings
6. DbContext lifetime strategy
7. migration and seeding strategy
8. first vertical slice
9. important architectural risks or ambiguities

Do not ask for confirmation unless a requirement is genuinely ambiguous or blocks implementation.

Then implement Phase 1 and Phase 2 first.

After they compile and all tests pass, proceed to the application loop and Avalonia UI.

Run the build and tests after each meaningful phase.

Do not leave knowingly broken intermediate code.

---

# Definition of Done

The result is complete when:

1. the solution builds cleanly
2. all automated tests pass
3. the app runs on Windows 10
4. the initial entry loads from SQLite through EF Core
5. EF Core migrations create/update the local database
6. sample data seeding is idempotent
7. paragraphs are rendered in order
8. current choices appear as buttons
9. selecting a choice appends the target entry's paragraphs
10. choices are replaced by those of the new current entry
11. Back restores the previous accumulated transcript
12. Forward restores navigation after Back
13. navigating after Back clears Forward
14. Home asks for confirmation
15. confirmed Home restarts from the initial entry
16. expected failures are represented using Result/error values
17. EF Core/provider exceptions do not leak into the domain
18. EF persistence entities do not leak outside Infrastructure
19. application queries do not expose `IQueryable<T>` outside Infrastructure
20. domain/navigation logic is independent of Avalonia and EF Core
21. domain state is immutable
22. reader queries use appropriate no-tracking behavior
23. no long-lived `DbContext` is kept in the ViewModel/application state
24. Rx is not present without an actual stream-oriented requirement
25. the README explains how to build, test, run, create/apply migrations, and locate/edit the SQLite sample content
