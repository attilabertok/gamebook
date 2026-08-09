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
marker is absent, application startup reports a clear configuration error and
does not create a database in an arbitrary location.

Before normal migrations or sample seeding, startup will migrate a legacy
executable-relative database when the repository-root destination does not
already exist. It will inspect the former Reader and Editor output locations
below `src\Gamebook.Desktop\bin\` and `src\Gamebook.Editor\bin\` for valid
`data\gamebook.db` files. If more than one valid candidate exists, it uses the
most recently modified one. It copies the database and any present SQLite
`-wal` and `-shm` sidecar files to the new location. An existing destination
always wins, making migration one-time and non-destructive.

The runtime-created root `data\` directory is ignored by Git.

Validation will restore, build, and test the complete solution from a clean
artifact layout:

```powershell
Remove-Item -Recurse -Force .\bin
Remove-Item -Recurse -Force .\obj
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
```

Before running the cleanup commands, inspect the resolved root `bin\` and
`obj\` directories and remove only those two build-artifact directories.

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
