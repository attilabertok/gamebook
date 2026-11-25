# Repository Guidelines

## Project Structure & Module Organization

Gamebook is a .NET 10 solution with Avalonia reader and editor applications. Production projects live under `src/`: `Gamebook.Domain` contains domain types and the pure reader reducer; `Gamebook.Application` coordinates use cases; `Gamebook.Infrastructure` provides EF Core/SQLite persistence. `Gamebook.Desktop` and `Gamebook.Editor` compose the applications, and `Gamebook.UI` contains shared UI helpers. Shared logging lives in `Common/`.

Tests live in `src/tests/`, with reusable assertions in `GameBook.Testing.Common`. Avalonia views use `.axaml` files beside their code. Design specifications and backlog items live in `docs/`. Build output paths are controlled by `Directory.Build.props` files; keep generated `bin/` and `obj/` content out of commits.

## Build, Test, and Development Commands

Use Windows with the .NET 10 SDK. Run from the repository root:

```powershell
dotnet restore Gamebook.slnx     # Restore dependencies
dotnet build Gamebook.slnx       # Compile and run analyzers
dotnet test Gamebook.slnx        # Run the test suite
dotnet run --project src/Gamebook.Desktop   # Launch reader
dotnet run --project src/Gamebook.Editor    # Launch editor
```

Run `powershell -ExecutionPolicy Bypass -File ./src/tests/Verify-LegacyProjectArtifacts.ps1` when changing build layout or compilation exclusions.

## Coding Style & Naming Conventions

Follow existing C# style: four-space indentation, file-scoped namespaces, PascalCase types and members, and camelCase parameters and locals. Keep using directives outside namespaces and include a final newline. Follow StyleCop rules in `.editorconfig` and `stylecop.json`. Manage dependency versions centrally in `Directory.Packages.props`.

Keep domain logic independent of UI and persistence. Use existing `Result`/`Option` types for expected failures and keep reducer transitions pure.

## Testing Guidelines

Use xUnit v3 and FluentAssertions; desktop tests use Avalonia.Headless. Name test classes/files `<Subject>Tests`. Add regression coverage in the relevant layer for behavior changes. No numeric coverage threshold is specified. Filter tests with `dotnet test Gamebook.slnx --filter "FullyQualifiedName~ReaderReducerTests"`.

## Commit & Pull Request Guidelines

Recent commits use `feat(reader): ...`, `fix(editor): ...`, and `docs: ...`. Follow that concise, imperative style. In pull requests, describe the behavior change, link relevant issues, and report validation commands/results. Include screenshots for visible reader/editor changes and explain database migration implications.

Evaluate maintained libraries before building shared infrastructure. Use a suitable package when it meets the requirements. Commit verified changes in focused units and preserve unrelated work in the checkout.

## Database Configuration

Both apps use `data/gamebook.db` beside their executable. Startup creates a missing default database and seeds an empty default after successful preparation. User-selected books never receive sample data. EF tooling uses a separate design-time database.

Route existing default and selected books through `GamebookDatabaseUpgradeService`. It checks migration history and schema, opens current books without a backup, and rejects newer or unrecognized schemas. For a supported older book, it takes exclusive access and retains a verified sibling backup (for example, `story.db.pre-upgrade.bak`) before migrating in place.

Selecting the active file again keeps the current session. Before switching books, the editor resolves unsaved-work prompts. Activate the replacement only after preparation and validation succeed so a failure preserves the active book and pending drafts. See the [upgrade and recovery instructions](README.md#upgrades-and-recovery).
