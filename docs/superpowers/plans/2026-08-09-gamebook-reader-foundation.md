# Gamebook Reader Foundation Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the shared immutable gamebook foundation, SQLite persistence, and functional Avalonia reader application.

**Architecture:** `Gamebook.Domain` owns immutable gamebook and navigation logic. `Gamebook.Application` defines reader contracts and executes described effects; `Gamebook.Infrastructure` maps those contracts to short-lived EF Core SQLite contexts. `Gamebook.Desktop` is a thin Avalonia adapter over application state.

**Tech Stack:** .NET 10, C# with nullable reference types, Avalonia, EF Core SQLite, System.Collections.Immutable, Microsoft.Extensions.DependencyInjection, xUnit v3.

---

## File Structure

| Path | Responsibility |
| --- | --- |
| `Gamebook.sln` | Solution containing all production and test projects. |
| `src/Gamebook.Domain/*.cs` | Immutable IDs, entries, result types, reader state/messages/effects, and pure reducer. |
| `src/Gamebook.Application/*.cs` | Narrow reader persistence/start contracts, effect execution, and state controller. |
| `src/Gamebook.Infrastructure/Persistence/**` | EF entities, configurations, migrations, initialization, sample seeding, and contract implementations. |
| `src/Gamebook.Desktop/**` | Avalonia composition root, entry-picker/start dialog, reader ViewModel, and reader window. |
| `src/Gamebook.Editor/Gamebook.Editor.csproj` | Placeholder editor executable project; authoring implementation is covered by the dependent editor plan. |
| `tests/Gamebook.Domain.Tests/**` | Reducer and value-object unit tests. |
| `tests/Gamebook.Application.Tests/**` | Controller/effect tests with fakes. |
| `tests/Gamebook.Infrastructure.Tests/**` | Real isolated SQLite integration tests. |
| `tests/Gamebook.Desktop.Tests/**` | Reader ViewModel tests without Avalonia visual automation. |

## Chunk 1: Solution Bootstrap and Functional Domain

### Task 1: Create the solution and project dependency graph

**Files:**
- Create: `Gamebook.sln`
- Create: `src/Gamebook.Domain/Gamebook.Domain.csproj`
- Create: `src/Gamebook.Application/Gamebook.Application.csproj`
- Create: `src/Gamebook.Infrastructure/Gamebook.Infrastructure.csproj`
- Create: `src/Gamebook.Desktop/Gamebook.Desktop.csproj`
- Create: `src/Gamebook.Editor/Gamebook.Editor.csproj`
- Create: `tests/Gamebook.Domain.Tests/Gamebook.Domain.Tests.csproj`
- Create: `tests/Gamebook.Application.Tests/Gamebook.Application.Tests.csproj`
- Create: `tests/Gamebook.Infrastructure.Tests/Gamebook.Infrastructure.Tests.csproj`
- Create: `tests/Gamebook.Desktop.Tests/Gamebook.Desktop.Tests.csproj`

- [ ] **Step 1: Create the empty solution and .NET 10 class-library projects**

  Run:
  ```powershell
  dotnet new install Avalonia.Templates
  dotnet tool install --global dotnet-ef
  dotnet new sln --name Gamebook
  dotnet new classlib --framework net10.0 --name Gamebook.Domain --output src/Gamebook.Domain
  dotnet new classlib --framework net10.0 --name Gamebook.Application --output src/Gamebook.Application
  dotnet new classlib --framework net10.0 --name Gamebook.Infrastructure --output src/Gamebook.Infrastructure
  ```

- [ ] **Step 2: Add Avalonia desktop and xUnit v3 projects**

  Run:
  ```powershell
  dotnet new avalonia.app --name Gamebook.Desktop --output src/Gamebook.Desktop
  dotnet new avalonia.app --name Gamebook.Editor --output src/Gamebook.Editor
  dotnet new xunit --framework net10.0 --name Gamebook.Domain.Tests --output tests/Gamebook.Domain.Tests
  dotnet new xunit --framework net10.0 --name Gamebook.Application.Tests --output tests/Gamebook.Application.Tests
  dotnet new xunit --framework net10.0 --name Gamebook.Infrastructure.Tests --output tests/Gamebook.Infrastructure.Tests
  dotnet new xunit --framework net10.0 --name Gamebook.Desktop.Tests --output tests/Gamebook.Desktop.Tests
  ```
  Update every generated project to enable nullable references and implicit usings.

- [ ] **Step 3: Add all projects to the solution**

  Run: `dotnet sln Gamebook.sln add src\Gamebook.Domain src\Gamebook.Application src\Gamebook.Infrastructure src\Gamebook.Desktop src\Gamebook.Editor tests\Gamebook.Domain.Tests tests\Gamebook.Application.Tests tests\Gamebook.Infrastructure.Tests tests\Gamebook.Desktop.Tests`

- [ ] **Step 4: Add references and packages**

  Run:
  ```powershell
  dotnet add src\Gamebook.Application reference src\Gamebook.Domain
  dotnet add src\Gamebook.Infrastructure reference src\Gamebook.Application src\Gamebook.Domain
  dotnet add src\Gamebook.Desktop reference src\Gamebook.Application src\Gamebook.Infrastructure
  dotnet add src\Gamebook.Editor reference src\Gamebook.Application src\Gamebook.Infrastructure
  dotnet add tests\Gamebook.Domain.Tests reference src\Gamebook.Domain
  dotnet add tests\Gamebook.Application.Tests reference src\Gamebook.Application src\Gamebook.Domain
  dotnet add tests\Gamebook.Infrastructure.Tests reference src\Gamebook.Infrastructure src\Gamebook.Application src\Gamebook.Domain
  dotnet add tests\Gamebook.Desktop.Tests reference src\Gamebook.Desktop src\Gamebook.Application src\Gamebook.Domain
  dotnet add src\Gamebook.Domain package System.Collections.Immutable
  dotnet add src\Gamebook.Infrastructure package Microsoft.EntityFrameworkCore.Sqlite
  dotnet add src\Gamebook.Infrastructure package Microsoft.EntityFrameworkCore.Design
  dotnet add src\Gamebook.Desktop package Microsoft.Extensions.DependencyInjection
  dotnet add tests\Gamebook.Infrastructure.Tests package Microsoft.EntityFrameworkCore.Sqlite
  ```
  Never add EF Core or Avalonia references to Domain/Application.

- [ ] **Step 5: Build the empty solution**

  Run: `dotnet build Gamebook.sln`

  Expected: success with all projects targeting `net10.0`.

- [ ] **Step 6: Commit**

  After a Git repository is initialized, commit the bootstrap:
  ```powershell
  git add Gamebook.sln src tests
  git commit -m "chore: bootstrap gamebook solution"
  ```

### Task 2: Define immutable values and functional result types

**Files:**
- Create: `src/Gamebook.Domain/EntryId.cs`
- Create: `src/Gamebook.Domain/Entry.cs`
- Create: `src/Gamebook.Domain/Result.cs`
- Create: `src/Gamebook.Domain/Option.cs`
- Test: `tests/Gamebook.Domain.Tests/EntryIdTests.cs`
- Test: `tests/Gamebook.Domain.Tests/ResultOptionTests.cs`

- [ ] **Step 1: Write failing value-object and result tests**

  Cover equality of each typed ID, composite `EntryId`, `Result.Success`/`Failure` mapping, and `Option.Some`/`None` matching. Include a Unicode paragraph and an alphanumeric `EntryCode("4A")`.

- [ ] **Step 2: Run the focused tests**

  Run: `dotnet test tests/Gamebook.Domain.Tests --filter "FullyQualifiedName~EntryIdTests|FullyQualifiedName~ResultOptionTests"`

  Expected: failure because the domain types do not exist.

- [ ] **Step 3: Implement the smallest immutable domain surface**

  Define readonly record structs for IDs; sealed records for:
  ```csharp
  public sealed record Paragraph(string Text);
  public sealed record Choice(string Text, EntryId Target);
  public sealed record Entry(
      EntryId Id,
      ImmutableArray<Paragraph> Paragraphs,
      ImmutableArray<Choice> Choices);
  ```
  Implement only `Success`, `Failure`, `Map`, `Bind`, and `Match` on `Result<T,TError>` and the analogous `Some`, `None`, `Map`, `Bind`, `Match` on `Option<T>`.

- [ ] **Step 4: Run focused tests**

  Run the command from Step 2.

  Expected: pass.

- [ ] **Step 5: Commit**

  ```powershell
  git add src/Gamebook.Domain tests/Gamebook.Domain.Tests
  git commit -m "feat: add immutable gamebook domain values"
  ```

### Task 3: Implement and test the pure reader reducer

**Files:**
- Create: `src/Gamebook.Domain/ReadingFrame.cs`
- Create: `src/Gamebook.Domain/ReaderState.cs`
- Create: `src/Gamebook.Domain/ReaderMessage.cs`
- Create: `src/Gamebook.Domain/ReaderEffect.cs`
- Create: `src/Gamebook.Domain/ReaderError.cs`
- Create: `src/Gamebook.Domain/ReaderReducer.cs`
- Test: `tests/Gamebook.Domain.Tests/ReaderReducerTests.cs`

- [ ] **Step 1: Write failing reducer tests**

  Cover initial entry load, `A -> B -> C`, Back, Forward, Back then `D` clearing Forward, empty Back/Forward safety, Restart clearing history, transcript ordering, and an `EntryNotFound` load result preserving the prior state.

- [ ] **Step 2: Run reducer tests**

  Run: `dotnet test tests/Gamebook.Domain.Tests --filter FullyQualifiedName~ReaderReducerTests`

  Expected: failure because the reader state/reducer does not exist.

- [ ] **Step 3: Implement state, messages, effects, and reducer**

  Model `ReadingFrame` as an immutable entry trail. Model `ReaderState` with current frame plus immutable Back/Forward stacks. `Update` must only return a new state and an optional `LoadEntry(EntryId)` effect; it must not perform I/O. Keep pending-load handling explicit so a load failure cannot alter history.

- [ ] **Step 4: Run reducer tests**

  Run the command from Step 2.

  Expected: pass.

- [ ] **Step 5: Commit**

  ```powershell
  git add src/Gamebook.Domain tests/Gamebook.Domain.Tests
  git commit -m "feat: add pure reader navigation reducer"
  ```

## Chunk 2: SQLite Infrastructure and Reader Application Loop

### Task 4: Add EF persistence entities and configurations

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/Entities/EntryEntity.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Entities/ParagraphEntity.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Entities/ChoiceEntity.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Entities/GamebookConfigurationEntity.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Configuration/EntryEntityConfiguration.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Configuration/ParagraphEntityConfiguration.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Configuration/ChoiceEntityConfiguration.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Configuration/GamebookConfigurationEntityConfiguration.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/GamebookDbContext.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/GamebookDbContextFactory.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Migrations/InitialCreate.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/Migrations/GamebookDbContextModelSnapshot.cs`
- Test: `tests/Gamebook.Infrastructure.Tests/SchemaTests.cs`

- [ ] **Step 1: Write a failing relational-schema test**

  Using a temporary SQLite file and real `GamebookDbContext`, assert that a target entry may be referenced by a choice and that attempting to save a missing target fails at the database boundary.

- [ ] **Step 2: Run the schema test**

  Run: `dotnet test tests/Gamebook.Infrastructure.Tests --filter FullyQualifiedName~SchemaTests`

  Expected: failure because `GamebookDbContext` does not exist.

- [ ] **Step 3: Implement entities and explicit configurations**

  Configure composite primary keys, non-null fields, ordinal keys, source/target choice relationships, and the optional composite configured-start relationship. Use no attributes on Domain types. Give the configuration entity a singleton primary key and restrict deletion of its configured entry.

- [ ] **Step 4: Run the schema test**

  Run the command from Step 2.

  Expected: pass.

- [ ] **Step 5: Create and apply the initial migration**

  Implement `IDesignTimeDbContextFactory<GamebookDbContext>` in Infrastructure, then run:
  ```powershell
  dotnet ef migrations add InitialCreate --project src\Gamebook.Infrastructure --startup-project src\Gamebook.Desktop --output-dir Persistence\Migrations
  dotnet ef database update --project src\Gamebook.Infrastructure --startup-project src\Gamebook.Desktop
  ```
  Verify the listed migration files create Entries, Paragraphs, Choices, and GamebookConfiguration tables.

- [ ] **Step 6: Commit**

  ```powershell
  git add src/Gamebook.Infrastructure tests/Gamebook.Infrastructure.Tests
  git commit -m "feat: add gamebook SQLite schema"
  ```

### Task 5: Implement reader persistence contracts and initialization

**Files:**
- Create: `src/Gamebook.Application/IEntrySource.cs`
- Create: `src/Gamebook.Application/IGamebookStartEntryStore.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/EfEntrySource.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/EfGamebookStartEntryStore.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/DatabaseInitializer.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/SampleDataSeeder.cs`
- Test: `tests/Gamebook.Infrastructure.Tests/EfEntrySourceTests.cs`
- Test: `tests/Gamebook.Infrastructure.Tests/StartEntryStoreTests.cs`

- [ ] **Step 1: Write failing integration tests**

  Test entry reconstruction with ordered Unicode paragraphs and ordered choices, absent entry mapped to `EntryNotFound`, ordered `GetEntryIds` results containing `4A`, no configured start, start-entry save/load, migration application, idempotent sample seeding, and provider-failure translation.

- [ ] **Step 2: Run the focused integration tests**

  Run: `dotnet test tests/Gamebook.Infrastructure.Tests --filter "FullyQualifiedName~EfEntrySourceTests|FullyQualifiedName~StartEntryStoreTests"`

  Expected: failure because contracts and implementations do not exist.

- [ ] **Step 3: Implement contracts and EF implementations**

  Create a fresh context per call from `IDbContextFactory<GamebookDbContext>`. Use `AsNoTracking()` to load complete aggregates and map EF data explicitly to immutable Domain records. Catch expected provider/database exceptions only at this boundary and return `ReaderError.DatabaseFailure`.

- [ ] **Step 4: Implement migration startup and sample data**

  `DatabaseInitializer` applies pending migrations. `SampleDataSeeder` inserts the documented branch topology only when no entries exist and never changes existing rows.

- [ ] **Step 5: Run focused integration tests**

  Run the command from Step 2.

  Expected: pass.

- [ ] **Step 6: Commit**

  ```powershell
  git add src/Gamebook.Application src/Gamebook.Infrastructure tests/Gamebook.Infrastructure.Tests
  git commit -m "feat: load gamebook entries from SQLite"
  ```

### Task 6: Connect effects to the reader controller

**Files:**
- Create: `src/Gamebook.Application/ReaderController.cs`
- Create: `src/Gamebook.Application/ReaderEffectRunner.cs`
- Test: `tests/Gamebook.Application.Tests/ReaderControllerTests.cs`

- [ ] **Step 1: Write failing controller tests with a fake `IEntrySource`**

  Test that an initial/start selection dispatches a load effect, that a successful load updates state, and that a failed load preserves prior navigation history.

- [ ] **Step 2: Run controller tests**

  Run: `dotnet test tests/Gamebook.Application.Tests --filter FullyQualifiedName~ReaderControllerTests`

  Expected: failure because the controller does not exist.

- [ ] **Step 3: Implement the controller and effect runner**

  The controller owns immutable current `ReaderState`, dispatches messages through `ReaderReducer`, runs only described effects through `IEntrySource`, then dispatches result messages. It must not depend on Avalonia or EF Core.

- [ ] **Step 4: Run controller tests**

  Run the command from Step 2.

  Expected: pass.

- [ ] **Step 5: Commit**

  ```powershell
  git add src/Gamebook.Application tests/Gamebook.Application.Tests
  git commit -m "feat: add reader application effect loop"
  ```

## Chunk 3: Avalonia Reader and Documentation

### Task 7: Build the reader ViewModel and main window

**Files:**
- Create: `src/Gamebook.Desktop/ViewModels/MainWindowViewModel.cs`
- Create: `src/Gamebook.Desktop/ViewModels/EntryPickerViewModel.cs`
- Create: `src/Gamebook.Desktop/Views/EntryPickerDialog.axaml`
- Create: `src/Gamebook.Desktop/Views/EntryPickerDialog.axaml.cs`
- Modify: `src/Gamebook.Desktop/MainWindow.axaml`
- Modify: `src/Gamebook.Desktop/MainWindow.axaml.cs`
- Modify: `src/Gamebook.Desktop/App.axaml.cs`
- Test: `tests/Gamebook.Desktop.Tests/ReaderViewModelBehaviorTests.cs`

- [ ] **Step 1: Write failing composition and ViewModel tests**

  Verify state-derived Back/Forward enabled flags, visible current choices, transcript order, launch-time preselection of the persisted start, persistence of a newly selected start, and Restart reloading that persisted start after UI confirmation.

- [ ] **Step 2: Run the ViewModel test**

  Run: `dotnet test tests/Gamebook.Desktop.Tests --filter FullyQualifiedName~ReaderViewModelBehaviorTests`

  Expected: failure because the ViewModel does not exist.

- [ ] **Step 3: Implement application startup composition**

  In `App.axaml.cs`, resolve the database path as `Path.Combine(AppContext.BaseDirectory, "data", "gamebook.db")`, create its parent directory, register `IDbContextFactory<GamebookDbContext>` for that path, register reader contracts/controller, call `DatabaseInitializer` and `SampleDataSeeder`, and construct the main window through DI. No ViewModel may own a context.

- [ ] **Step 4: Implement the ViewModel**

  Expose immutable-state-derived transcript and choice collections, commands that dispatch controller messages, and no direct `DbContext` access. Load picker IDs, preselect the persisted start when present, and persist the chosen start through `IGamebookStartEntryStore`.

- [ ] **Step 5: Implement declarative Avalonia views**

  Bind toolbar Back, Forward, and Home commands. Render transcript paragraphs with wrapping `TextBlock`s inside a scrollable `ItemsControl`; render current choices as dynamic buttons. Show an ending indicator when choices are absent. Keep Home confirmation in the UI shell and dispatch Restart only after confirmation.

- [ ] **Step 6: Run focused tests and build**

  Run:
  ```powershell
  dotnet test tests/Gamebook.Desktop.Tests --filter FullyQualifiedName~ReaderViewModelBehaviorTests
  dotnet build Gamebook.sln
  ```

  Expected: both commands pass.

- [ ] **Step 7: Commit**

  ```powershell
  git add src/Gamebook.Desktop tests/Gamebook.Desktop.Tests
  git commit -m "feat: add Avalonia gamebook reader"
  ```

### Task 8: Document and validate the reader slice

**Files:**
- Create: `README.md`

- [ ] **Step 1: Document build, test, run, migration, and database location**

  Describe the two-executable deployment assumption, `data\gamebook.db`, migration startup, idempotent sample data, and EF migration commands.

- [ ] **Step 2: Run the full suite**

  Run: `dotnet test Gamebook.sln`

  Expected: all Domain, Application, and Infrastructure tests pass.

- [ ] **Step 3: Run the desktop application manually**

  Run: `dotnet run --project src/Gamebook.Desktop`

  Expected: entry picker opens, selecting an entry renders its prose and choices, and Back/Forward/Home behave as specified.

- [ ] **Step 4: Commit**

  ```powershell
  git add README.md
  git commit -m "docs: document reader setup and database"
  ```
