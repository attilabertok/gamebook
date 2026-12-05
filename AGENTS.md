# Repository Guidelines

## Project Structure & Module Organization

Gamebook is a .NET 10 solution with Avalonia reader and editor applications. Production projects live under `src/`: `Gamebook.Domain` contains domain types and the pure reader reducer; `Gamebook.Application` coordinates use cases; `Gamebook.Infrastructure` provides EF Core/SQLite persistence. `Gamebook.Desktop` and `Gamebook.Editor` compose the applications, and `Gamebook.UI` contains shared UI helpers. Shared logging lives in `src/Common/`.

Bug reports and their screenshots live in `docs/bugs/`. Reports use the bug ID as the filename, for example `GBB-001.md`.

Tests live in `src/tests/`, with reusable assertions in `Gamebook.Testing.Common`. Avalonia views use `.axaml` files beside their code. Design specifications and backlog items live in `docs/`. Root `Directory.Build.props` places all project outputs, including tests, in root `bin/<ProjectName>/` and `obj/<ProjectName>/`; `src/tests/Directory.Build.props` imports it and adds shared test packages. Keep generated output out of commits.

## Feature Tracking

When planning or implementing a feature, consult `docs/feature-ledger.md`. Add or update its entry as work is planned, starts, becomes blocked, or completes; use the ledger's status definitions, update its review date, and link to the relevant plan, issue, or evidence. Mark a feature complete only after its acceptance checks are verified. Preserve unrelated entries and keep detailed checklists in the plan or issue.

## Feature Flags

Use a feature flag for new feature development whenever possible. Keep existing behavior intact with the flag off, and put the new behavior behind the flag. Test both the existing behavior with the flag off and the new feature with it enabled, including UI entry points and actions. Once the implementation is complete and test evidence verifies it works, remove the obsolete behavior and the flag together, retaining tests for the permanent behavior. Follow the [feature flag lifecycle](README.md#feature-flags).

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

End the name of every abstract class and abstract record with `Base`, as in `ViewModelBase<T>` and `ReaderMessageBase`.

Keep domain logic independent of UI and persistence. Use existing `Result`/`Option` types for expected failures and keep reducer transitions pure.

For new view models, reuse `Gamebook.UI.ViewModels.ViewModelBase<T>` when appropriate; it derives from CommunityToolkit.Mvvm `ObservableObject` and centralizes property-change logging. Preserve existing notification and operation-lifetime behavior when changing view models.

## Testing Guidelines

Use xUnit v3 and FluentAssertions; desktop tests use Avalonia.Headless. Name test classes/files `<Subject>Tests`. Add regression coverage in the relevant layer for behavior changes. No numeric coverage threshold is specified. Filter tests with `dotnet test Gamebook.slnx --filter "FullyQualifiedName~ReaderReducerTests"`.

## Commit & Pull Request Guidelines

Recent commits use `feat(reader): ...`, `fix(editor): ...`, and `docs: ...`. Follow that concise, imperative style. In pull requests, describe the behavior change, link relevant issues, and report validation commands/results. Include screenshots for visible reader/editor changes and explain database migration implications.

Evaluate maintained libraries before building shared infrastructure. Use a suitable package when it meets the requirements. Commit verified changes in focused units and preserve unrelated work in the checkout.

## Database Configuration

Both apps use `data/gamebook.db` beside their executable. Startup creates a missing default database and seeds an empty default after successful preparation. User-selected books never receive sample data. EF tooling uses a separate design-time database.

Route existing default and selected books through `GamebookDatabaseUpgradeService`. It checks migration history and schema, opens current books without a backup, and rejects newer or unrecognized schemas. For a supported older book, it takes exclusive access and retains a verified sibling backup (for example, `story.db.pre-upgrade.bak`) before migrating in place.

Selecting the active file again keeps the current session. Before switching books, the editor resolves unsaved-work prompts. Activate the replacement only after preparation and validation succeed so a failure preserves the active book and pending drafts. See the [upgrade and recovery instructions](README.md#upgrades-and-recovery).
