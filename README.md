# Gamebook

## Prerequisites

- Windows desktop environment.
- .NET 10 SDK.
- Avalonia desktop workloads are consumed through NuGet; no separate IDE-specific setup is required to build from the CLI.

All projects in this solution currently target `net10.0`, and the reader/editor are Avalonia desktop apps (`WinExe`).

## Build and test

All project source, including tests, lives under `src\`; generated artifacts are written to `bin\<ProjectName>\...` and `obj\<ProjectName>\...` at the repository root.

Run these commands from the repository root:

```powershell
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx
dotnet test Gamebook.slnx
```

Test results go to `TestResults/` at the repository root, including when you run a single test project. Use `dotnet test --logger trx` to save a report.

The PowerShell 7 runner saves TRX reports in a separate `TestResults/<run-id>/` folder for each invocation. It defaults to 512 MB per owned process and a 180-second timeout. Allow extra time for the full solution.

```powershell
pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1 -TimeoutSeconds 420
pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1 -Target src/tests/Gamebook.Desktop.Tests.Acceptance -Filter FullyQualifiedName~ReaderViewport
pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1 -Filter 'Category=Unit'
```

Choose the project under `src/tests` by the behavior you want to test.

| Level | Projects | What belongs there |
| --- | --- | --- |
| Unit | `Gamebook.Domain.Tests.Unit`, `Gamebook.Application.Tests.Unit`, `Gamebook.Infrastructure.Tests.Unit`, `Gamebook.Desktop.Tests.Unit` | Pure logic, isolated policies and view-model state |
| Component | `Gamebook.Infrastructure.Tests.Component`, `Gamebook.Application.Tests.Component`, `Gamebook.Desktop.Tests.Component` | SQLite storage, application services with their collaborators, and individual headless controls |
| Acceptance | `Gamebook.Desktop.Tests.Acceptance` | User workflows such as selecting a book or following a choice |

Run one project directly with `dotnet test src/tests/Gamebook.Application.Tests.Unit`. To run a level across the solution, use the `Category` filter. Each test assembly declares its level once. Desktop component and acceptance projects each register their Avalonia headless host.

Place unit tests in the same feature folder as the production type. In the desktop test projects, reader features sit at the project root, editor features under `Editor/`, and shared UI features under `UI/`. Group component and acceptance tests by the workflow they exercise. Scenarios that cover both apps, such as opening a book, share one feature folder.

Name new tests `Should_ExpectedAction[_When_InitialCondition]`. Use `[GamebookAutoData]` or `[GamebookInlineAutoData(...)]` with `[Theory]` to generate incidental data or construct the subject. Keep grammar, ordering, and error inputs explicit when they determine the outcome. See the [test conventions and examples](docs/superpowers/specs/2026-11-26-test-conventions-design.md).

For unit tests, keep shared setup in `SubjectTests.cs` on a public partial class. In `SubjectTests.Member.cs`, declare a public nested class for the tested member that derives from `SubjectTests`. Put its facts and theories there so xUnit discovers each case once. Check the layout with `pwsh -NoProfile -File src/tests/Verify-UnitTestStructure.ps1`. [Example for ParseParagraphs](src/tests/Gamebook.Application.Tests.Unit/Authoring/Entries/EntryDraftParserTests.ParseParagraphs.cs)

The runner rejects filters that execute no tests. Shared UI responsibilities and reader UX evidence are described in [shared UI architecture](docs/shared-ui-architecture.md) and [reader validation](docs/reader-ux-validation.md).

To validate that stale legacy project-local `bin` or `obj` sources cannot re-enter compilation:

```powershell
powershell -ExecutionPolicy Bypass -File .\src\tests\Verify-LegacyProjectArtifacts.ps1
```

## Product versions

The reader and editor use GitVersion to derive one product version from Git
history. Use Conventional Commit messages to request version changes:

```text
fix(reader): correct back navigation
feat(editor): add entry search
feat(reader)!: change the saved-book format
```

Breaking changes can also use a multiline footer:

```text
refactor(storage): replace the entry persistence contract

BREAKING CHANGE: custom entry sources must implement the new contract.
```

Inspect the calculated version and the complete informational value with the
local GitVersion tool:

```powershell
dotnet tool restore
dotnet gitversion --show-variable SemVer
dotnet gitversion --show-variable InformationalVersion
```

After a Release build, inspect the embedded assembly metadata with PowerShell:

```powershell
$path = '.\bin\Gamebook.Desktop\Release\net10.0\Gamebook.Desktop.dll'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $path))
$assembly.GetCustomAttributes([Reflection.AssemblyInformationalVersionAttribute], $false).InformationalVersion
```

The assembly informational version includes the calculated SemVer and source
commit. The reader and editor built from the same commit should report matching
values. Maintainers publish releases by tagging the chosen release commit
`vX.Y.Z`; a build of that tag reports the exact stable `X.Y.Z`. The transition
to `v1.0.0` is maintainer-controlled. Product versions are independent of the
SQLite schema version and do not trigger database migrations.

Package both applications from any working directory with:

```powershell
pwsh -NoProfile -File .\tools\Publish-Release.ps1
```

When running outside the repository root, pass the script's full path; it
resolves the repository root from its own location.

The command calculates `SemVer` with the repository's local GitVersion tool,
checks out the clean commit into an isolated temporary snapshot, publishes
Desktop and Editor from that snapshot in Release configuration, and writes
`release\<SemVer>\Gamebook.Desktop-<SemVer>.zip` and
`release\<SemVer>\Gamebook.Editor-<SemVer>.zip`. Re-running replaces only those
two archives. Packaging does not create or move Git tags and does not generate
release notes; notes are handled separately.

Packaging requires a clean working tree, including no untracked files, so the
published binaries correspond to the reported commit. It rechecks the source
branch, commit, and working tree before promotion. Promotion is locked across
Windows sessions per repository and version. If either archive cannot be placed
or validated, the previous named archive pair is restored (or newly created
names are removed); other files in the version directory are left untouched.

## Release notes

Release notes are generated separately from app versioning and packaging with
[git-cliff](https://git-cliff.org/). The configuration was evaluated with
git-cliff 2.14.2; install using the
[official instructions](https://git-cliff.org/docs/installation/) and verify
the installed version with `git-cliff --version`.

The root `cliff.toml` groups features, fixes, performance changes, and breaking
changes while omitting neutral documentation, test, refactor, and maintenance
commits. Generate notes for an explicit tag range:

```powershell
git-cliff v0.1.0..v0.2.0 --config .\cliff.toml
```

git-cliff does not calculate Gamebook versions, create or move tags, or run as
part of release packaging.

## Run the desktop apps

### Reader

```powershell
dotnet run --project .\src\Gamebook.Desktop\Gamebook.Desktop.csproj
```

The reader opens its default book and asks which entry to start from. Cancel or press Escape to leave the reader open. You can then choose a starting entry again, open another book with Ctrl+O, or use File → Recent books.

### Editor

```powershell
dotnet run --project .\src\Gamebook.Editor\Gamebook.Editor.csproj
```

The editor starts against its default database and provides entry authoring controls.
Use **Actions → Validate book** to analyze the complete persisted entry graph. If no
start entry has been configured, the editor opens the searchable entry picker
and saves the selected start before it runs validation. Results show severity,
code, message, and related entry; use **Open** or double-click a result to
navigate to its entry. Normal unsaved-draft protection still applies.

### Speakers and characters

Prose can attribute a line to a speaker with a `[Name]: text` prefix at the start
of a line; lines without a tag are narration. The **Characters** tab of the editor
manages the character list (name and colour), stored in the database. The editor
preview and the reader render the `[Name]:` tag in the character's colour (names
match case-insensitively). A speaker with no matching character is shown in the
default text colour, and validation reports an unknown-speaker warning for it. The
reader reloads the characters whenever reading starts or restarts, so editor changes
appear after Home/restart.

Use `@[Mira]` in prose or a choice to mention a character. Use
`@[Mira](the captain)` to display an alias while retaining Mira as the target
for colours and navigation. In prose, validation, references and renames also
use the bracketed name; choice labels are not included in those operations.
Alias text must be non-empty, single-line and contain no parentheses;
whitespace is preserved.
Escape a mention with `@@[Mira]` or `@@[Mira](the captain)` to display it
literally. Malformed aliases remain literal instead of creating partial references.

## Feature flags

The reader and editor each read registered `GAMEBOOK_FEATURE_<NAME>` variables once at startup. Flags default to off in Debug and Release. Both apps accept `true` or `false` in any letter case, ignoring surrounding whitespace. A malformed setting disables that flag and logs its name. Unregistered variables have no effect. A running app keeps its settings when you switch books. Restart it from the configured shell to pick up changes.

The editor temporarily registers `CHOICE_LAYOUT` for the GBT-008 rollout. Enable the responsive choice editor from PowerShell, then launch or restart the editor from the same shell:

```powershell
$env:GAMEBOOK_FEATURE_CHOICE_LAYOUT = 'true'
dotnet run --project .\src\Gamebook.Editor
# To restore the default for later launches
Remove-Item Env:\GAMEBOOK_FEATURE_CHOICE_LAYOUT
```

The following example will enable `BOOK_METADATA` **once the metadata feature registers it**. Use the same shell to launch either app.

```powershell
$env:GAMEBOOK_FEATURE_BOOK_METADATA = 'true'
dotnet run --project .\src\Gamebook.Editor
# To restore the default for later launches
Remove-Item Env:\GAMEBOOK_FEATURE_BOOK_METADATA
```

Follow these steps when adding a temporary feature. The [worked example](src/tests/Gamebook.Desktop.Tests.Component/FeatureFlags/FeatureFlagGatingTests.cs) shows the same flag controlling a button, keyboard shortcut, and navigation action.

1. Add an uppercase snake-case name to `FeatureFlagRegistry.Definitions`. Record its owner, purpose, and removal condition beside the registration. [Feature registry](src/Gamebook.UI/FeatureFlags/FeatureFlagRegistry.cs)
2. Inject `Microsoft.FeatureManagement.IVariantFeatureManager` and await `IsEnabledAsync(name, cancellationToken)` when initializing the feature. Use the result for visibility, command availability, and the action invoked by shortcuts and direct navigation. Check it before side effects or dialogs. Both apps register the Microsoft manager against the same startup definitions throughout a session. [Microsoft feature management reference](https://learn.microsoft.com/en-us/azure/azure-app-configuration/feature-management-dotnet-reference)
3. Test both states through visible controls, shortcuts and direct calls. Check saved-book compatibility in both states. Keep required schema validation, backups and migrations active in both apps. Flags control UI availability and provide no authorization boundary.
4. Once the feature is ready for everyone, remove the registration, conditional branches, and opt-in instructions together. Keep tests for the permanent behavior.

## Editor authoring workflow

- Select an act, chapter, or scene in the entry tree to choose the location for new entries. The destination is shown above the tree; selecting a branch leaves the current draft open.
- **New entry** reuses that location. **New chapter…** keeps the act; **New scene…** keeps the act and chapter. Choose existing names from the location suggestions or type new ones. New groups appear after their first entry is saved.
- **Save and new entry** saves the draft and prepares another entry in the same location. Entry codes remain explicit; prose and choices are not copied.
- Use the top toolbar to navigate or create entries, chapters and scenes. The bottom of the entry pane contains Save, Save and new entry, Preview, Playtest and Delete entry. Delete asks for confirmation. The command rows scroll on narrow windows.
- The status line shows the active database, validation status and save feedback. In Entries, use `Ctrl+S` to save and `Ctrl+N` for a new entry. In Characters, `Ctrl+N` focuses the new character name. `Alt+Left` and `Alt+Right` revisit selections in the current workspace. `Ctrl+O` opens a book from either tab.
- Search entries by location, code, or prose. Filter for placeholders or entries in the latest validation report. A stale report is labelled and can be refreshed through **Validate book**.
- **Preview entry** renders the current draft, including unsaved changes. Its **Edit target** actions explicitly leave preview and navigate through the draft guard. **Playtest from here** uses a saved snapshot and keeps story navigation inside the playtest window; **Edit this entry** returns to authoring. Playtesting does not change the configured start entry.
- In a target picker, use **Select target** for a saved entry or **Create and use placeholder** below the new target fields. Both require explicit activation; pressing Enter while editing placeholder fields does not select an existing entry.
- Validation checks saved content. A dirty draft offers **Save and validate**, **Validate saved version**, and **Cancel**. Empty reports explicitly say **No issues found**.

### Inline character references and scene index

In prose, type `@` and select a character with the keyboard or chooser. The stored reference is `@[Character Name]`, so names can contain spaces. `Enter`/`Tab` inserts a selected suggestion; `Escape` dismisses it. Use **Insert character reference (@)** to discover the feature. A plain `@` and ordinary email addresses remain text; `@@[Name]` displays a literal `@[Name]`. Open **Story text help** beside the prose field to consult the syntax while you write.

The reader and previews show the readable character name. Speaker tags (`[Name]:`) and inline references are indexed separately. In **Characters**, select a character and open **References** to see saved entries grouped by act, chapter and scene. Choose **Open entry** to navigate there. Use Refresh when the index is marked stale. Edit the character's name and colour under **Properties**.

Renaming a character rewrites explicit speaker tags and inline references in one transaction; ordinary narration is unchanged. Deleting a character retains story text, with validation warnings for unresolved references. Choose a character colour from the **Named colour** dropdown (names and swatches), or enter a custom colour with hex, RGB, or the picker. Character colours have an explicit **Apply colour** / **Revert colour** workflow; leaving pending colour edits offers apply, discard, or cancel.

## Selecting a database for the current session

Use **File → Open book…** or **Ctrl+O** in either app to select a local `*.db` file for this session.
The reader requires a valid configured start entry. The editor can open an
empty book. **File → New book…** in the editor creates an empty book at an unused
path. Sample stories are added only to default startup databases.

Both apps automatically upgrade books whose migration history and schema match
a supported older version. Selecting the active book again keeps the current
session. When switching books, the editor asks about unsaved work before the
destination can change. If opening fails, the current book stays open.

**File → Recent books** lists the last five distinct books successfully opened
in that app, newest first. Creating a book in the editor also adds it to the
editor's list. The reader and editor keep separate histories under
`%LOCALAPPDATA%\Gamebook` and still start with their default databases.
Open suggests the folder of that app's most recent book when the native
picker supports it. If a listed book has moved or is unavailable, selecting
it shows the usual opening error and keeps the history intact. Use
**File → Open book…** to select the book at its new location.

### Upgrades and recovery

For an older book, the app takes exclusive access, saves a verified SQLite
backup beside the original, then upgrades the original in place. For
`story.db`, the first backup is `story.db.pre-upgrade.bak`. Later backups use
`story.db.pre-upgrade.1.bak`, `story.db.pre-upgrade.2.bak`, and so on.
The app retains these copies, including after a successful upgrade.
Current books open without a backup. Newer, foreign, and unrecognized
schemas are rejected.

If another process has the book open, close it and retry. If backup creation
fails, check the folder permissions and free space. If migration or validation
fails after the backup, the error identifies the book and its recovery copy.
A migration may have changed part of the original.

To recover, close **both** the reader and editor. Copy the reported backup
to a **new** `.db` filename in a writable folder, keeping the original, its
SQLite sidecar files, and the backup together for investigation. Open the new
copy with a version that supports its schema. Opening it in the current app
will attempt the upgrade again.

## Database location and startup behavior

`Gamebook.Desktop` resolves the SQLite database from the desktop app base directory with:

```csharp
Path.Combine(AppContext.BaseDirectory, "data", "gamebook.db")
```

That means the reader uses `data\gamebook.db` beside its built or published executable directory. The current deployment assumption is that desktop executables that need the shared gamebook data are distributed from the same base directory layout so they point at the same `data\gamebook.db`. During local development, separate `dotnet run` commands use each project's own output directory, so sharing only happens when the executables are deployed together.

At startup, both apps create the default database if it is missing. An
existing default book goes through the same schema checks and backup procedure
as a selected book. After successful preparation, `SampleDataSeeder` adds the
sample story only when the default has no entries. The reader’s startup picker
can set a starting entry for a default book that lacks one.

## How gamebook data maps to the database

The infrastructure stores gamebook content in four tables:

- `Entries`: one row per domain `Entry`, keyed by `Act`, `Chapter`, `Scene`, and `Code`.
- `Paragraphs`: ordered paragraph rows for an entry, keyed by `Act`, `Chapter`, `Scene`, `EntryCode`, and `Ordinal`.
- `Choices`: ordered outgoing choices for an entry, keyed by `SourceAct`, `SourceChapter`, `SourceScene`, `SourceEntryCode`, and `Ordinal`, with target entry columns (`TargetAct`, `TargetChapter`, `TargetScene`, `TargetEntryCode`).
- `GamebookConfiguration`: singleton configuration row (`Id = 1`) holding the configured start entry in nullable `StartAct`, `StartChapter`, `StartScene`, and `StartEntryCode` columns. Those four columns are treated as all-null or all-populated together.

`EfEntrySource` reconstructs a domain `Entry` by loading one `Entries` row plus its related `Paragraphs` and outgoing `Choices`, ordered by `Ordinal`.

In the editor, prose is entered as multiline text: one or more blank lines
become paragraph boundaries, while text within a paragraph is preserved.
Each choice row maps to one ordered `Choices` record: its label becomes
`Text`, and its selected target becomes the four `Target*` identity columns.
The editor uses a database selected for the current session only; restarting
the app returns to its default database unless **Open…** is selected again.

## Start entry selection and restart behavior

When the reader opens, it loads all available entry IDs and shows an entry picker dialog. If a persisted configured start exists in `GamebookConfiguration` and is still present in the available entry list, that entry is preselected; otherwise the first available entry is selected.

When the user confirms startup, the selected entry is saved as the configured start before the reader loads it. If that initial load fails, the previous configured start is restored. Later, `Restart` uses the currently persisted start entry; if no persisted start exists, it falls back to the entry that originally started the current session.

## Application logging

Reader and editor send structured diagnostics to local Seq at `http://localhost:5341`.
The default level is Information; set `$env:GAMEBOOK_LOG_LEVEL = 'Debug'` before
launch for operation diagnostics, or `'Verbose'` for Trace events. Logging omits
authored content, raw database paths and exception messages.

Keep event definitions, logger state and context preparation in `X.Logging.cs`
beside the class's business code. See [the logging review and event catalog](docs/semantic-logging-review.md)
for privacy rules, event ownership and verification commands.

## Creating and applying EF Core migrations

Run migration commands from the repository root and target the Infrastructure project while using the Desktop project as the startup project. These commands assume the `dotnet ef` tool is available:

```powershell
dotnet ef migrations add <MigrationName> `
  --project .\src\Gamebook.Infrastructure\Gamebook.Infrastructure.csproj `
  --startup-project .\src\Gamebook.Desktop\Gamebook.Desktop.csproj `
  --output-dir Persistence\Migrations
```

```powershell
dotnet ef database update `
  --project .\src\Gamebook.Infrastructure\Gamebook.Infrastructure.csproj `
  --startup-project .\src\Gamebook.Desktop\Gamebook.Desktop.csproj
```

Migrations live under `src\Gamebook.Infrastructure\Persistence\Migrations`. The infrastructure project also contains a design-time `GamebookDbContextFactory` for EF tooling.

The EF CLI tooling path is separate from the reader runtime database path: `GamebookDbContextFactory` points design-time operations at `Persistence\gamebook.design.db` under the tooling base directory, while the running reader uses `data\gamebook.db` under the desktop app base directory.
