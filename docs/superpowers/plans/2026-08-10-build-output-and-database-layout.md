# Build Output and Database Layout Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move all project sources beneath `src`, redirect build artifacts to root `bin`/`obj` directories, and preserve a shared development database through a safe repository-root migration.

**Architecture:** A root `Directory.Build.props` gives each project a unique root output and intermediate base path. Infrastructure owns database path resolution and a single cross-process initialization coordinator; Desktop and Editor composition consume those services rather than deriving paths themselves. Repository builds resolve `data\gamebook.db` from the `Gamebook.slnx` root, while markerless published installs retain executable-relative storage.

**Tech Stack:** .NET 10, MSBuild SDK properties, EF Core SQLite, Microsoft.Data.Sqlite backup API, Avalonia, xUnit v3.

---

## File Structure

| Path | Responsibility |
| --- | --- |
| `Directory.Build.props` | Applies root `bin`/`obj` output bases to every project before NuGet/MSBuild extension-path derivation. |
| `Gamebook.slnx` | Lists all projects under the new `src`/`src/tests` layout. |
| `src/tests/*/*.csproj` | Retains each test project after its physical move and corrects only its production project references. |
| `src/Gamebook.Infrastructure/Persistence/DatabaseLocation.cs` | Immutable resolved runtime database path and optional repository root. |
| `src/Gamebook.Infrastructure/Persistence/DatabaseLocationResolver.cs` | Finds `Gamebook.slnx` above a base directory or selects the published-install fallback. |
| `src/Gamebook.Infrastructure/Persistence/DatabaseInitializationCoordinator.cs` | Holds the initialization lock, runs legacy backup migration, EF migration, and sample seeding in order. |
| `src/Gamebook.Infrastructure/Persistence/LegacyDatabaseMigrator.cs` | Discovers legacy database candidates, creates/validates a SQLite backup snapshot, and atomically publishes it. |
| `src/Gamebook.Infrastructure/Persistence/DatabaseMigrationAbstractions.cs` | Narrow injectable filesystem, clock, lock, and backup/publish seams for deterministic failure tests. |
| `src/Gamebook.Desktop/DesktopComposition.cs` | Registers/resolves database location and delegates initialization to the coordinator. |
| `src/Gamebook.Editor/EditorComposition.cs` | Mirrors the Desktop composition database registration/initialization changes. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/*Tests.cs` | Tests resolver, candidate choice, backup/publish, fallback, and lock behavior without touching the repository database. |
| `src/tests/Gamebook.Desktop.Tests/*StartupCompositionTests.cs` | Verifies Reader/Editor use resolved development and published database paths and initialization behavior. |
| `README.md` | Documents the source/output layout and development/published database behavior. |
| `docs/superpowers/specs/2026-08-09-gamebook-solution-design.md` | Replaces obsolete executable-relative-only deployment/database guidance. |

## Chunk 1: Source and Build Artifact Layout

### Task 1: Move test projects and centralize build output paths

**Files:**
- Create: `Directory.Build.props`
- Modify: `Gamebook.slnx`
- Modify: `.gitignore`
- Move: `tests/Gamebook.Application.Tests/` → `src/tests/Gamebook.Application.Tests/`
- Move: `tests/Gamebook.Desktop.Tests/` → `src/tests/Gamebook.Desktop.Tests/`
- Move: `tests/Gamebook.Domain.Tests/` → `src/tests/Gamebook.Domain.Tests/`
- Move: `tests/Gamebook.Infrastructure.Tests/` → `src/tests/Gamebook.Infrastructure.Tests/`
- Modify: all four moved `*.csproj` files
- Modify: `README.md`

- [ ] **Step 1: Establish the pre-change artifact baseline**

Run the solution restore/build/test commands from the repository root and
record the current test count. Inspect the existing root `.gitignore` rules
for `bin/`, `obj/`, and `data/`. Retain existing `bin/` and `obj/` entries,
and add the missing exact root `data/` rule so the runtime database is never
tracked.

```powershell
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
git check-ignore -q bin
git check-ignore -q obj
```

Expected: restore, build, and tests succeed; both artifact roots are ignored.

- [ ] **Step 2: Move all test project directories with Git**

Use `git mv` for the four complete project directories, creating `src\tests`
first. Preserve each test source file and project name exactly; do not rewrite
test namespaces merely because their files moved.

```powershell
New-Item -ItemType Directory -Path src\tests
git mv tests\Gamebook.Application.Tests src\tests\Gamebook.Application.Tests
git mv tests\Gamebook.Desktop.Tests src\tests\Gamebook.Desktop.Tests
git mv tests\Gamebook.Domain.Tests src\tests\Gamebook.Domain.Tests
git mv tests\Gamebook.Infrastructure.Tests src\tests\Gamebook.Infrastructure.Tests
```

- [ ] **Step 3: Update solution and moved project references**

In `Gamebook.slnx`, replace the `/tests/` solution folder with `/src/tests/`
and list the four moved project paths beneath it. In every moved test project,
replace each `..\..\src\Gamebook.*\...` reference with
`..\..\Gamebook.*\...`; retain the same referenced projects and package
references.

- [ ] **Step 4: Add the failing clean-layout verification command**

After inspecting and deleting only the known project-local `bin` and `obj`
directories left by the baseline build or carried by the moves, run restore and
verify it still creates a project-local `obj` directory. This demonstrates the
missing root `Directory.Build.props` behavior before adding it.

```powershell
if (Test-Path .\src\Gamebook.Application\bin) { Remove-Item -Recurse -Force .\src\Gamebook.Application\bin }
if (Test-Path .\src\Gamebook.Application\obj) { Remove-Item -Recurse -Force .\src\Gamebook.Application\obj }
if (Test-Path .\src\Gamebook.Desktop\bin) { Remove-Item -Recurse -Force .\src\Gamebook.Desktop\bin }
if (Test-Path .\src\Gamebook.Desktop\obj) { Remove-Item -Recurse -Force .\src\Gamebook.Desktop\obj }
if (Test-Path .\src\Gamebook.Domain\bin) { Remove-Item -Recurse -Force .\src\Gamebook.Domain\bin }
if (Test-Path .\src\Gamebook.Domain\obj) { Remove-Item -Recurse -Force .\src\Gamebook.Domain\obj }
if (Test-Path .\src\Gamebook.Editor\bin) { Remove-Item -Recurse -Force .\src\Gamebook.Editor\bin }
if (Test-Path .\src\Gamebook.Editor\obj) { Remove-Item -Recurse -Force .\src\Gamebook.Editor\obj }
if (Test-Path .\src\Gamebook.Infrastructure\bin) { Remove-Item -Recurse -Force .\src\Gamebook.Infrastructure\bin }
if (Test-Path .\src\Gamebook.Infrastructure\obj) { Remove-Item -Recurse -Force .\src\Gamebook.Infrastructure\obj }
if (Test-Path .\src\tests\Gamebook.Application.Tests\bin) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Application.Tests\bin }
if (Test-Path .\src\tests\Gamebook.Application.Tests\obj) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Application.Tests\obj }
if (Test-Path .\src\tests\Gamebook.Desktop.Tests\bin) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Desktop.Tests\bin }
if (Test-Path .\src\tests\Gamebook.Desktop.Tests\obj) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Desktop.Tests\obj }
if (Test-Path .\src\tests\Gamebook.Domain.Tests\bin) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Domain.Tests\bin }
if (Test-Path .\src\tests\Gamebook.Domain.Tests\obj) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Domain.Tests\obj }
if (Test-Path .\src\tests\Gamebook.Infrastructure.Tests\bin) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Infrastructure.Tests\bin }
if (Test-Path .\src\tests\Gamebook.Infrastructure.Tests\obj) { Remove-Item -Recurse -Force .\src\tests\Gamebook.Infrastructure.Tests\obj }
dotnet restore Gamebook.slnx
Test-Path src\Gamebook.Domain\obj
```

Expected: the final assertion is `True`.

- [ ] **Step 5: Add root `Directory.Build.props`**

Set the three properties in a root `<PropertyGroup>` using the directory that
contains the props file and the unique MSBuild project name:

```xml
<BaseOutputPath>$(MSBuildThisFileDirectory)bin\$(MSBuildProjectName)\</BaseOutputPath>
<BaseIntermediateOutputPath>$(MSBuildThisFileDirectory)obj\$(MSBuildProjectName)\</BaseIntermediateOutputPath>
<MSBuildProjectExtensionsPath>$(BaseIntermediateOutputPath)</MSBuildProjectExtensionsPath>
```

Keep the properties unconditional so every solution project, including tests,
uses the same layout. Do not set `OutputPath` or `IntermediateOutputPath`
directly; the SDK must append configuration and target framework directories.

- [ ] **Step 6: Validate the moved solution and redirected artifacts**

After inspecting the specifically resolved root `bin\` and `obj\` paths,
remove only those two artifact directories if present. Also inspect and remove
only the known project-local artifact directories created in Step 4. Restore,
build, and test the solution, then assert all nine direct child project
directories exist under both roots and no `bin`/`obj` directory exists under a
project beneath `src`.

```powershell
if (Test-Path .\bin) { Remove-Item -Recurse -Force .\bin }
if (Test-Path .\obj) { Remove-Item -Recurse -Force .\obj }
# Repeat Step 4's fixed list of 18 inspected project-local artifact deletions.
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
$expectedProjects = @(
  'Gamebook.Application', 'Gamebook.Desktop', 'Gamebook.Domain',
  'Gamebook.Editor', 'Gamebook.Infrastructure', 'Gamebook.Application.Tests',
  'Gamebook.Desktop.Tests', 'Gamebook.Domain.Tests', 'Gamebook.Infrastructure.Tests')
foreach ($root in '.\bin', '.\obj') {
  $actual = Get-ChildItem -Path $root -Directory | Select-Object -ExpandProperty Name
  if (Compare-Object $expectedProjects $actual) { throw "$root does not contain exactly the expected project directories." }
}
$localArtifacts = Get-ChildItem -Path .\src -Recurse -Directory -Force |
  Where-Object { $_.Name -in 'bin', 'obj' }
if ($localArtifacts) { throw "Project-local artifacts remain: $($localArtifacts.FullName -join ', ')" }
git check-ignore -q bin\Gamebook.Domain
git check-ignore -q obj\Gamebook.Domain
```

Expected: all tests pass, all nine project-named artifact directories exist,
and no project-local build-artifact directory is recreated.

- [ ] **Step 7: Update source-layout instructions and commit**

Add this literal README build-layout note: “All project source, including
tests, lives under `src\`; generated artifacts are written to
`bin\<ProjectName>\...` and `obj\<ProjectName>\...` at the repository root.”
Keep normal solution commands unchanged. Inspect the staged diff before
committing only the moved test directories, solution/reference updates, root
build configuration, and this README edit.

```powershell
git add .gitignore Directory.Build.props Gamebook.slnx README.md `
  src\tests\Gamebook.Application.Tests `
  src\tests\Gamebook.Desktop.Tests `
  src\tests\Gamebook.Domain.Tests `
  src\tests\Gamebook.Infrastructure.Tests
$allowedStagedPaths = '.gitignore', 'Directory.Build.props', 'Gamebook.slnx', 'README.md', 'src/tests/'
$unexpectedStagedPath = git diff --cached --name-only |
  Where-Object { $_ -notin $allowedStagedPaths -and -not $_.StartsWith('src/tests/') }
if ($unexpectedStagedPath) { throw "Unexpected staged paths: $($unexpectedStagedPath -join ', ')" }
git diff --cached --check
git diff --cached --stat
git commit -m "build: centralize project artifacts"
```

## Chunk 2: Runtime Database Location Resolution

### Task 2: Add a testable development/published database path resolver

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/DatabaseLocation.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/DatabaseLocationResolver.cs`
- Test: `src/tests/Gamebook.Infrastructure.Tests/Persistence/DatabaseLocationResolverTests.cs`

- [ ] **Step 1: Write failing resolver tests**

Cover all deterministic inputs with temporary directory trees:

1. A base directory below a parent containing `Gamebook.slnx` resolves to
   `<repository>\data\gamebook.db` and reports that repository root.
2. A base directory that itself contains `Gamebook.slnx` resolves to that
   directory's `data\gamebook.db`.
3. A markerless base directory resolves to the normalized absolute
   `<baseDirectory>\data\gamebook.db` and reports no repository root.
4. The nearest ancestor marker wins when nested marker directories exist.
5. `Resolve` creates no `data` directory or file for either result.
6. Whitespace or null-like invalid base directory input is rejected according
   to existing argument-guard conventions.

- [ ] **Step 2: Run the focused test to verify failure**

```powershell
dotnet test Gamebook.slnx --filter FullyQualifiedName~DatabaseLocationResolverTests
```

Expected: failure because the resolver and location value do not exist.

- [ ] **Step 3: Implement the immutable location value and resolver**

Public `DatabaseLocation` and `DatabaseLocationResolver` types expose an absolute `DatabasePath` plus an optional
`RepositoryRoot`. `DatabaseLocationResolver.Resolve(string baseDirectory)`
normalizes the base directory, walks parent directories looking only for
`Gamebook.slnx`, and returns the repository `data\gamebook.db` when found.
When it reaches the filesystem root without the marker, it returns the
published-install fallback under the supplied base directory. It must not
create any directory or database.

- [ ] **Step 4: Run focused resolver tests**

Run the Step 2 command.

Expected: all resolver cases pass without filesystem writes outside each test
temporary directory.

- [ ] **Step 5: Commit**

```powershell
git add src\Gamebook.Infrastructure src\tests\Gamebook.Infrastructure.Tests
git commit -m "feat: resolve development database location"
```

## Chunk 3: Safe Legacy Database Migration and Startup Integration

### Task 3: Add deterministic, atomic legacy-database migration

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/DatabaseMigrationAbstractions.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/LegacyDatabaseMigrator.cs`
- Test: `src/tests/Gamebook.Infrastructure.Tests/Persistence/LegacyDatabaseMigratorTests.cs`

- [ ] **Step 1: Write failing migration tests using injectable seams**

Use isolated temporary repository roots and fake clock/lock/filesystem/backup
seams. Cover:

1. A destination `data\gamebook.db` skips discovery and preserves its content.
2. A single valid legacy Reader candidate is backed up to the root destination.
3. Newest modification time wins across Reader and Editor candidates; equal
   timestamps choose Reader deterministically.
4. A WAL-backed source is migrated through the SQLite backup API and the
   destination opens with the source data, without raw sidecar copying.
5. Invalid SQLite candidates are ignored; no valid candidate causes no publish.
6. A backup, integrity-check, or no-replace publish failure removes staging,
   preserves legacy files, and reports a nonfatal migration warning/result.
7. An existing `data\` directory without `gamebook.db` accepts a migrated
   database.
8. A competing destination created before publication wins and remains
   unchanged.

- [ ] **Step 2: Run focused migration tests to verify failure**

```powershell
dotnet test Gamebook.slnx --filter FullyQualifiedName~LegacyDatabaseMigratorTests
```

Expected: failure because migration services and abstractions do not exist.

- [ ] **Step 3: Implement narrow migration seams**

Keep filesystem, clock, initialization-lock, SQLite-backup/publish, migrator,
initializer, seeder, and warning-sink operations behind small Infrastructure-only
interfaces. Production adapters use real `Directory`/`File`,
`TimeProvider.System`, a repository-path-derived named mutex, Microsoft.Data.Sqlite,
the existing initializer/seeder, and a surfaced startup-warning sink. Test fakes
model failures, ordering, warnings, and timestamps without sleeps, process-wide
mutexes, or repository files.

- [ ] **Step 4: Implement discovery, validation, backup, and publish**

Only migration in a resolved repository location may inspect legacy paths:
`src\Gamebook.Desktop\bin\**\data\gamebook.db` and
`src\Gamebook.Editor\bin\**\data\gamebook.db`. Validate candidates by opening
SQLite and executing `PRAGMA integrity_check` and require its exact `ok` result. Choose by descending
last-write time, Reader-before-Editor tie order, then normalized full-path
ordinal order as the final deterministic tie-breaker.

Create the staged database in a sibling directory on the destination volume.
Use SQLite `BackupDatabase` from the selected source into staging, verify
`PRAGMA integrity_check` on staging, then atomically perform a no-replace move
of only `gamebook.db` to `data\gamebook.db`. Never copy `-wal`/`-shm` files.
Clean staging in `finally`; return a typed migration outcome containing either
the selected source or a warning, never a broad swallowed exception.

- [ ] **Step 5: Run focused migration tests**

Run the Step 2 command.

Expected: every choice, failure, and preservation case passes.

- [ ] **Step 6: Commit**

```powershell
git add src\Gamebook.Infrastructure src\tests\Gamebook.Infrastructure.Tests
git commit -m "feat: migrate legacy gamebook databases"
```

### Task 4: Coordinate migration, EF migrations, and seeding across applications

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/DatabaseInitializationCoordinator.cs`
- Modify: `src/Gamebook.Infrastructure/Persistence/DatabaseInitializer.cs`
- Modify: `src/Gamebook.Desktop/DesktopComposition.cs`
- Modify: `src/Gamebook.Editor/EditorComposition.cs`
- Modify: `src/tests/Gamebook.Infrastructure.Tests/Persistence/DatabaseInitializationCoordinatorTests.cs`
- Modify: `src/tests/Gamebook.Desktop.Tests/DesktopStartupCompositionTests.cs`
- Modify: `src/tests/Gamebook.Desktop.Tests/Editor/EditorStartupCompositionTests.cs`

- [ ] **Step 1: Write failing coordinator and composition tests**

Test that the coordinator:

1. Acquires one repository-specific initialization lock before legacy migration,
   EF migration, and seeding, then releases it after all three complete.
2. Treats an abandoned mutex acquisition as acquired, but turns a 30-second
   lock timeout into a surfaced startup failure without performing fallback
   initialization.
3. Continues with EF migration/seeding after no-candidate, backup,
   staging-validation, or publish nonfatal migration warnings, sends each
   warning to the warning sink, and leaves the legacy source intact.
4. Uses repository-root data in Desktop and Editor when their supplied base
   directories have a `Gamebook.slnx` ancestor.
5. Uses executable-relative data for markerless published-style base
   directories in both applications.
6. Starts Reader and Editor concurrently against one repository root and proves
   their shared lock serializes migrator, initializer, and seeder phases.

- [ ] **Step 2: Run focused tests to verify failure**

```powershell
dotnet test Gamebook.slnx --filter "FullyQualifiedName~DatabaseInitializationCoordinatorTests|FullyQualifiedName~DesktopStartupCompositionTests|FullyQualifiedName~EditorStartupCompositionTests"
```

Expected: new coordinator-specific tests fail because compositions initialize
the factory directly and do not share the lock/migration workflow.

- [ ] **Step 3: Implement the initialization coordinator**

Move orchestration responsibility out of the two composition roots. The
coordinator receives the resolved `DatabaseLocation`, migration service,
`DatabaseInitializer`, `SampleDataSeeder`, and warning sink. It obtains the lock with a
30-second timeout, runs legacy migration only for a repository location whose
destination is missing, records a warning outcome, then calls existing EF
migration and seed services while still holding the lock. It sends every
nonfatal migration warning to the startup-warning sink. It releases the lock
in `finally`; lock timeout remains an explicit exception so the existing
startup-result windows display the failure.

- [ ] **Step 4: Register and consume the shared services**

Desktop and Editor composition resolve the location from their supplied base
directory before configuring `AddDbContextFactory`, create its data directory,
and register the same Infrastructure resolver/migrator/coordinator services.
Their `InitializeDatabase` methods call the coordinator rather than invoking
`DatabaseInitializer` and `SampleDataSeeder` separately. Preserve all existing
service lifetimes and startup failure/disposal behavior.

- [ ] **Step 5: Run focused tests, then the full solution**

```powershell
dotnet test Gamebook.slnx --filter "FullyQualifiedName~DatabaseInitializationCoordinatorTests|FullyQualifiedName~DesktopStartupCompositionTests|FullyQualifiedName~EditorStartupCompositionTests"
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
```

Expected: focused tests and entire suite pass; Reader and Editor use the same
repository-root database during a repository build and retain published
fallback behavior.

- [ ] **Step 6: Commit**

```powershell
git add src\Gamebook.Infrastructure src\Gamebook.Desktop src\Gamebook.Editor src\tests
git commit -m "feat: coordinate shared database startup"
```

## Chunk 4: Documentation and End-to-End Verification

### Task 5: Document the layout and verify the migration and clean build

**Files:**
- Modify: `README.md`
- Modify: `docs/superpowers/specs/2026-08-09-gamebook-solution-design.md`

- [ ] **Step 1: Update runtime and development documentation**

Document:

1. Production and test sources both live under `src\`, with test projects in
   `src\tests\`.
2. Root `bin\<ProjectName>\...` and `obj\<ProjectName>\...` artifact layout.
3. Repository builds share `<repository>\data\gamebook.db`; first startup
   migrates the newest valid old Reader/Editor development database once.
4. Migration uses a SQLite snapshot, never overwrites an existing destination,
   and falls back to a new seeded database while retaining the legacy file if
   migration cannot complete.
5. Published installs, which have no `Gamebook.slnx`, store data beside their
   executable under `data\gamebook.db`.
6. EF tooling remains separate and continues to use the design-time factory.

- [ ] **Step 2: Perform isolated application-level legacy migration verification**

Use a temporary repository-shaped test fixture (not the developer's real
database) with `Gamebook.slnx`, a legacy Reader or Editor database under the
old source output layout, and a built application base directory below that
marker. Start the normal Reader application composition against the fixture,
then assert the root database contains the expected entries and the legacy
fixture remains intact.

- [ ] **Step 3: Perform clean artifact verification**

Inspect root `bin\` and `obj\`; if present, delete only those resolved
directories. In an environment without the old project-local fixture
artifacts, run:

```powershell
if (Test-Path .\bin) { Remove-Item -Recurse -Force .\bin }
if (Test-Path .\obj) { Remove-Item -Recurse -Force .\obj }
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
git check-ignore -q bin\Gamebook.Domain
git check-ignore -q obj\Gamebook.Domain
git check-ignore -q data\gamebook.db
```

Assert exactly nine project-name directories are direct children of each root
artifact directory and no directory named `bin` or `obj` exists beneath any
`src\**\*.csproj` project directory.

- [ ] **Step 4: Run bounded desktop smoke checks**

Start the Reader at
`.\bin\Gamebook.Desktop\Debug\net10.0\Gamebook.Desktop.exe` and the Editor at
`.\bin\Gamebook.Editor\Debug\net10.0\Gamebook.Editor.exe` with
`Start-Process -PassThru`. After eight seconds, fail if either exact process
has exited; otherwise confirm `<repository>\data\gamebook.db` exists and use a
read-only SQLite connection to verify it contains the same seeded/migrated
entry count visible to both apps. Stop only the two captured process IDs.

- [ ] **Step 5: Commit**

```powershell
git add README.md docs\superpowers\specs\2026-08-09-gamebook-solution-design.md
git commit -m "docs: describe shared database layout"
```
