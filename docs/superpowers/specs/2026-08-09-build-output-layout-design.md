# Build Output Layout Design

## Goal

Keep repository source and build artifacts separate. The root-level working
layout will be `docs`, `src`, `bin`, and `obj` (in addition to Git and
solution/configuration files).

## Source Layout

Move the four test projects from `tests\` to `src\tests\`. Production projects
remain directly under `src\`.

Update `Gamebook.slnx` and relative project references so all projects continue
to resolve correctly from their new locations.

## Build Layout

Add a root `Directory.Build.props` that applies to every project. It will place
each project's build output and intermediate files under project-name-specific
directories:

```text
bin\<ProjectName>\<Configuration>\<TargetFramework>\
obj\<ProjectName>\<Configuration>\<TargetFramework>\
```

For example, `Gamebook.Domain.csproj` produces files beneath
`bin\Gamebook.Domain\` and `obj\Gamebook.Domain\`; the test project produces
files beneath `bin\Gamebook.Domain.Tests\` and
`obj\Gamebook.Domain.Tests\`.

The props file will set `BaseOutputPath`, `BaseIntermediateOutputPath`, and the
MSBuild/NuGet project-extension path consistently, so restore-generated files
also avoid project-local `obj\` directories.

## Compatibility and Validation

The change does not alter project names, target frameworks, package management,
or runtime database behavior. Existing commands continue to use
`Gamebook.slnx`.

Validation will restore, build, and test the complete solution from a clean
artifact layout. It will also confirm that project-local `bin\` and `obj\`
directories are no longer created and that the root artifact paths are ignored
by Git.
