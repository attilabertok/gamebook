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
or runtime database behavior. Existing commands continue to use
`Gamebook.slnx`.

Validation will restore, build, and test the complete solution from a clean
artifact layout:

```powershell
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
```

It will confirm root `bin\` and `obj\` contain one directory for every project,
no `bin\` or `obj\` directory is created below any project directory, and
`git check-ignore` confirms that the existing root `bin/` and `obj/` rules
ignore the artifacts.
