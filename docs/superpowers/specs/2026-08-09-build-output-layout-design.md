# Build Output Layout Design

## Goal

Keep repository source and build artifacts separate. The root-level working
layout will be `docs`, `src`, `bin`, and `obj` (in addition to Git and
solution/configuration files).

## Source Layout

Move the four test projects from `tests\` to `src\tests\`. Production projects
remain directly under `src\`.

Update all four paths in `Gamebook.slnx`, and replace its `/tests/` logical
folder with `/src/tests/`. Each moved test project's production project
references changes from `..\..\src\Gamebook.*\...` to
`..\..\Gamebook.*\...`; no production project references change.

## Build Layout

Add a root `Directory.Build.props` that applies to every project. Before
MSBuild/NuGet derives the extension path, it will define these root-relative
properties:

```text
BaseOutputPath = <repo>\bin\<ProjectName>\
BaseIntermediateOutputPath = <repo>\obj\<ProjectName>\
MSBuildProjectExtensionsPath = BaseIntermediateOutputPath
```

The SDK retains its normal configuration and target-framework folders under
each base path. NuGet restore files, which do not use those folders, remain
directly under `obj\<ProjectName>\`. For example,
`Gamebook.Domain.csproj` produces files beneath `bin\Gamebook.Domain\` and
`obj\Gamebook.Domain\`; `Gamebook.Domain.Tests.csproj` uses
`bin\Gamebook.Domain.Tests\` and `obj\Gamebook.Domain.Tests\`.

The property values use `MSBuildThisFileDirectory` and
`MSBuildProjectName`, not relative paths from individual projects. This keeps
outputs unique by project name and ensures restore-generated files do not
recreate project-local `obj\` directories.

## Compatibility and Validation

The change does not alter project names, target frameworks, package management,
or solution commands. Existing commands continue to use `Gamebook.slnx`.

## Database Location and Migration

Both desktop applications will use the shared repository-root database:

```text
<repository>\data\gamebook.db
```

A small shared path resolver will walk upward from `AppContext.BaseDirectory`
until it finds `Gamebook.slnx`; that directory is the repository root. If the
marker is absent, the application is a published install and uses the existing
executable-relative `data\gamebook.db` path. This keeps deployment
self-contained while making repository builds stable across redirected output
directories.

Before normal migrations or sample seeding, startup will migrate a legacy
executable-relative database when the repository-root destination does not
already exist. It will inspect the former Reader and Editor output locations
below `src\Gamebook.Desktop\bin\` and `src\Gamebook.Editor\bin\` for valid
`data\gamebook.db` files. If more than one valid candidate exists, it uses the
most recently modified one; an equal timestamp resolves deterministically to
the Reader path. A valid candidate is readable by SQLite and passes
`PRAGMA integrity_check`.

Reader and Editor startup share a repository-specific cross-process migration
and initialization lock. The lock covers legacy discovery, migration fallback,
EF migrations, and sample seeding, even when the root destination already
exists. It waits for a bounded 30 seconds; an abandoned lock is acquired and
initialization continues, while a timeout becomes a clear startup error rather
than a concurrent fallback initialization.

The lock holder opens the selected legacy source through SQLite and uses the
SQLite backup API to create a consistent staged snapshot. This includes data
that is currently in a WAL without copying `-wal` or `-shm` files. The staged
database must pass `PRAGMA integrity_check` before it is atomically published
to `data\gamebook.db`. Staging occurs in a sibling directory on the same
volume as `data\`; publishing uses an atomic no-replace rename, so a competing
process cannot overwrite a database it did not create. An existing destination
always wins, making migration one-time and non-destructive. An existing `data\`
directory without
`gamebook.db` is not a destination: it is retained and receives the published
database file.

If no candidate is valid, the source cannot be backed up, staging validation
fails, or publish fails, migration is skipped. The legacy source is left
untouched and normal initialization creates and seeds a new repository-root
database while still holding the initialization lock. Failed staging data is
removed. Startup must record or present a clear warning that the legacy data
was not migrated.

The runtime-created root `data\` directory is ignored by Git.

Validation will restore, build, and test the complete solution from a clean
artifact layout:

```powershell
if (Test-Path .\bin) { Remove-Item -Recurse -Force .\bin }
if (Test-Path .\obj) { Remove-Item -Recurse -Force .\obj }
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
```

The migration test runs before cleanup: it creates legacy database fixtures,
starts the application, and verifies the new root database has the expected
data. A separate clean-output validation then runs in an environment without
legacy project-local artifacts. Before running its cleanup commands, inspect
the resolved root `bin\` and `obj\` directories and remove only those two
build-artifact directories.

The validation will confirm the exact nine project directories exist directly
below both root output directories:

```text
Gamebook.Application
Gamebook.Desktop
Gamebook.Domain
Gamebook.Editor
Gamebook.Infrastructure
Gamebook.Application.Tests
Gamebook.Desktop.Tests
Gamebook.Domain.Tests
Gamebook.Infrastructure.Tests
```

It will verify no `bin\` or `obj\` directory exists below any project directory
under `src\`, and run:

```powershell
git check-ignore -q bin\Gamebook.Domain
git check-ignore -q obj\Gamebook.Domain
git check-ignore -q data\gamebook.db
```

Tests cover repository-root resolution, a missing repository marker,
destination-wins behavior, newest-candidate and timestamp-tie selection,
consistent WAL-backed backup migration, concurrent startup and lock timeout,
staging/publish failures, migration fallback to normal initialization, and
preservation of the legacy source. They also cover markerless published-install
resolution to the executable-relative database path. File system, clock, lock,
SQLite-backup/publish operations will have injectable seams for deterministic
failure tests.

`README.md` and the solution design's deployment/database guidance will be
updated to explain the repository-root development path and migration behavior,
and the executable-relative published-install fallback.
