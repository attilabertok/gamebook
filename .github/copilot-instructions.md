# Copilot instructions

## Build, test, run

.NET 10 SDK, Windows, Avalonia 12 desktop apps. Run from the repository root (solution is `Gamebook.slnx`):

```powershell
dotnet build Gamebook.slnx
dotnet test Gamebook.slnx
dotnet test src\tests\Gamebook.Domain.Tests.Unit --filter "FullyQualifiedName~ReaderReducerTests"   # single class/test (xUnit v3)
dotnet run --project .\src\Gamebook.Desktop\Gamebook.Desktop.csproj   # reader
dotnet run --project .\src\Gamebook.Editor\Gamebook.Editor.csproj     # editor
powershell -ExecutionPolicy Bypass -File .\src\tests\Verify-LegacyProjectArtifacts.ps1
```

- `Directory.Build.props` redirects output to `bin\<ProjectName>\` and `obj\<ProjectName>\` at the repo root; project-local `bin`/`obj` are excluded from compilation.
- NuGet versions are centralized in `Directory.Packages.props` (no `Version` on `PackageReference`).
- StyleCop analyzers run on all projects; rules are configured in `.editorconfig` and `stylecop.json` (usings outside the namespace, final newline).
- EF migrations (target Infrastructure, startup project Desktop):
  ```powershell
  dotnet ef migrations add <Name> --project .\src\Gamebook.Infrastructure\Gamebook.Infrastructure.csproj --startup-project .\src\Gamebook.Desktop\Gamebook.Desktop.csproj --output-dir Persistence\Migrations
  ```
  Both apps call `GamebookDatabaseUpgradeService` when opening existing books. It validates the schema and backs up recognized older books beside the original before migration. Create and seed missing defaults through the startup path. Only defaults receive sample data. Runtime databases default to `data\gamebook.db` beside each executable. EF tooling uses a separate design-time database (see README).

## Architecture

Layered solution: `Domain` ← `Application` ← `Infrastructure` (EF Core + SQLite); `Desktop` (reader) and `Editor` are Avalonia apps that compose Application + Infrastructure + `UI` (shared view-model/UI helpers). `Common` is referenced by Domain and UI. Tests live under `src\tests\` and share helpers (FluentAssertions custom assertions, extensions) in `Gamebook.Testing.Common`.

The reader is an Elm-style loop:
- `ReaderReducer.Update(state, message)` in Domain is pure and returns `(ReaderState, Option<ReaderEffect>)`. Messages: `StartReading`, `FollowEntry`, `GoBack`, `GoForward`, `Restart`, `EntryLoaded`.
- `ReaderController` (Application) holds the state, serializes dispatches with a semaphore, runs effects via `ReaderEffectRunner` (which loads entries through `IEntrySource`) and feeds the completion message back into the reducer until no effect remains. On exception/cancellation the previous state is restored.
- `ReaderState` holds `Current` (a `ReadingFrame`) plus immutable `Back`/`Forward` stacks of frames. Back/forward just swap frames, so anything the UI needs to show per history position (the trail, `Selections`, `Story`) must live inside `ReadingFrame`, not in the view model.
- `ReadingFrame.Trail` is the entries visited; `Selections[i]` is the choice taken at `Trail[i]`. `Story` interleaves paragraphs with the chosen choice text and is what `MainWindow.axaml` binds to.
- `MainWindowViewModel` wraps the controller, guards actions with `Busy`, and raises property changes after each dispatch (`OnReaderStateChanged`); new bound properties must be added there.
- Speakers: prose lines may start with `[Name]: ` (parsed by `SpeakerTagParser`; `TranscriptItem.Lines` yields `StoryLine(Speaker, Text)`). Characters (`Character` = `CharacterName` + `NameColor`) are loaded through `ICharacterSource` (`EfCharacterSource`) into a shared `CharacterPalette` (`Gamebook.UI`, case-insensitive `Resolve` -> `NameColor?`). The reader view model loads the palette on start/restart (falls back to `CharacterPalette.Empty` on failure) and exposes `Story` as `StoryItemViewModel`s rendered by `StoryTextBlock`; the palette lives outside `ReadingFrame`, so back/forward keep colours. The editor preview uses the same palette. A speaker without a character is an unknown speaker: default colour in the UI and a validation warning in the editor.

Domain types validate in property setters (`ArgumentNullException`, `DomainGuards`) and use `Result<T, ReaderError>` / `Option<T>` from `Domain.Foundation` rather than exceptions or nulls for expected failures.

## Conventions

- Prefer `Match` on `Result`/`Option` over null checks; `ReadingFrame` implements value equality manually, so update `Equals` and `GetHashCode` together when adding members.
- Tests: xUnit v3 + FluentAssertions 7; reducer tests build states through `StartWith`/`FollowTo` helpers in `ReaderReducerTests`. Desktop UI tests use Avalonia.Headless.
- Docs and design specs are in `docs\` (`gamebook-copilot-spec.md`, `gamebook-editor-copilot-spec.md`, `docs\superpowers\`).
- For unfinished UI features, use the process snapshot for visibility and guard the action that handles shortcuts and direct navigation. Follow the [feature flag lifecycle](../README.md#feature-flags).
