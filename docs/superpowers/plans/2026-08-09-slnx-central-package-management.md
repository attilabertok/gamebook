# SLNX and Central Package Management Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the legacy solution file with `Gamebook.slnx` and centrally manage all direct NuGet package versions.

**Architecture:** `Gamebook.slnx` remains a solution membership manifest only. Root `Directory.Packages.props` becomes the single source of direct package versions; individual projects retain package ownership and package-specific metadata without version attributes.

**Tech Stack:** .NET 10 SDK, MSBuild `.slnx`, NuGet Central Package Management.

---

## File Structure

| Path | Responsibility |
| --- | --- |
| `Gamebook.slnx` | Source/test project membership in the modern solution format. |
| `Directory.Packages.props` | Central Package Management switch and all direct package versions. |
| `src/**/*.csproj`, `tests/**/*.csproj` | Package references and project-specific metadata, with no `Version` attributes. |
| `README.md` | Maintained build/test/run instructions referencing `Gamebook.slnx`. |

## Chunk 1: Solution and Package Migration

### Task 1: Convert solution format and centralize package versions

**Files:**
- Create: `Gamebook.slnx`
- Create: `Directory.Packages.props`
- Delete: `Gamebook.sln`
- Modify: `src/Gamebook.Infrastructure/Gamebook.Infrastructure.csproj`
- Modify: `src/Gamebook.Desktop/Gamebook.Desktop.csproj`
- Modify: `src/Gamebook.Editor/Gamebook.Editor.csproj`
- Modify: `tests/Gamebook.Domain.Tests/Gamebook.Domain.Tests.csproj`
- Modify: `tests/Gamebook.Application.Tests/Gamebook.Application.Tests.csproj`
- Modify: `tests/Gamebook.Infrastructure.Tests/Gamebook.Infrastructure.Tests.csproj`
- Modify: `tests/Gamebook.Desktop.Tests/Gamebook.Desktop.Tests.csproj`
- Modify: `README.md`

- [ ] **Step 1: Generate the modern solution file from the existing solution membership**

  Run:
  ```powershell
  dotnet sln Gamebook.sln migrate
  ```

  If the installed SDK uses a different `.slnx` migration command, use its
  documented equivalent. Confirm `Gamebook.slnx` contains the same five source
  and four test projects, then remove `Gamebook.sln`.

- [ ] **Step 2: Create the central package version manifest**

  Create root `Directory.Packages.props`:
  ```xml
  <Project>
    <PropertyGroup>
      <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
    </PropertyGroup>
    <ItemGroup>
      <PackageVersion Include="Avalonia" Version="12.1.1" />
      <PackageVersion Include="Avalonia.Desktop" Version="12.1.1" />
      <PackageVersion Include="Avalonia.Fonts.Inter" Version="12.1.1" />
      <PackageVersion Include="Avalonia.Themes.Fluent" Version="12.1.1" />
      <PackageVersion Include="AvaloniaUI.DiagnosticsSupport" Version="2.2.3" />
      <PackageVersion Include="coverlet.collector" Version="6.0.4" />
      <PackageVersion Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.10" />
      <PackageVersion Include="Microsoft.EntityFrameworkCore.Sqlite" Version="10.0.10" />
      <PackageVersion Include="Microsoft.Extensions.DependencyInjection" Version="10.0.10" />
      <PackageVersion Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
      <PackageVersion Include="SQLitePCLRaw.bundle_e_sqlite3" Version="2.1.12" />
      <PackageVersion Include="xunit.runner.visualstudio" Version="3.1.5" />
      <PackageVersion Include="xunit.v3" Version="3.2.2" />
    </ItemGroup>
  </Project>
  ```

- [ ] **Step 3: Remove project-level versions without changing ownership metadata**

  Delete every `Version="..."` from direct `PackageReference` elements.
  Preserve all `IncludeAssets`, `PrivateAssets`, and configuration-conditioned
  properties. Retain `SQLitePCLRaw.bundle_e_sqlite3` as a direct reference in
  Infrastructure and Infrastructure.Tests so the known-safe native SQLite
  bundle remains pinned centrally.

- [ ] **Step 4: Update maintained usage documentation**

  Replace references to `Gamebook.sln` in `README.md` with `Gamebook.slnx`.
  Do not rewrite historical references in older specs/plans.

- [ ] **Step 5: Restore and verify the migration**

  Run:
  ```powershell
  dotnet restore Gamebook.slnx
  dotnet build Gamebook.slnx --no-restore
  dotnet test Gamebook.slnx --no-build
  dotnet list Gamebook.slnx package --vulnerable --include-transitive
  ```

  Expected: restore/build/test succeed; the vulnerability scan reports no
  vulnerable packages.

- [ ] **Step 6: Confirm package-version centralization**

  Run:
  ```powershell
  if (rg 'PackageReference.*Version=' src tests) {
    throw 'Project-level package versions remain.'
  }
  ```

  Expected: no output and no exception.

- [ ] **Step 7: Commit**

  ```powershell
  git add Gamebook.slnx Directory.Packages.props README.md src tests
  git rm Gamebook.sln
  git commit -m "build: centralize package versions"
  ```
