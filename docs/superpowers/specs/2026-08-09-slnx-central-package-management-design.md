# Solution Format and Central Package Management Design

## Goal

Replace the legacy `Gamebook.sln` solution file with `Gamebook.slnx` and make
the repository use NuGet Central Package Management.

## Solution format

`Gamebook.slnx` becomes the only solution file at the repository root. It
contains the same source and test projects as the existing solution. The
legacy `.sln` file is removed.

Maintained usage documentation, including `README.md`, is updated to reference
`Gamebook.slnx`. Earlier specifications and implementation plans are
historical records and retain their original `.sln` references.

## Package management

Add root `Directory.Packages.props` with:

```xml
<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
```

It declares one `PackageVersion` per direct package currently used by the
repository. Every project keeps its own `PackageReference` entries, including
conditional metadata such as `PrivateAssets` and `IncludeAssets`, but no
project supplies a `Version` attribute.

The direct `SQLitePCLRaw.bundle_e_sqlite3` reference remains centrally pinned.
It deliberately overrides EF Core's vulnerable transitive native SQLite
dependency and must not be removed.

## Validation

Restore/build/test using `Gamebook.slnx`. Confirm that no `PackageReference`
retains a `Version` attribute and that vulnerability scanning reports no
vulnerable direct or transitive packages.
