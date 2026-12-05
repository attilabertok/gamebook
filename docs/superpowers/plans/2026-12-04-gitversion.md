# Versioned Release Workflow Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents are available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give both Gamebook apps a traceable Git-derived version and produce repeatable versioned release archives and notes.

**Architecture:** GitVersion is the single source of version policy. `GitVersion.MsBuild` applies the calculated version and source commit to the reader and editor; a separate PowerShell command publishes and archives them, while git-cliff independently generates release notes.

**Tech Stack:** .NET 10, GitVersion.MsBuild 7.0.1, GitVersion.Tool 7.0.1, PowerShell 7, Git, git-cliff.

**Spec:** [GitVersion and versioned releases](../specs/2026-12-04-gitversion-design.md).

---

## File map

| File | Responsibility |
| --- | --- |
| `GitVersion.yml` | Root GitVersion release mode, tag behavior, prerelease labels, and Conventional Commit increment rules. |
| `.config/dotnet-tools.json` | Pin the GitVersion CLI used by the disposable-history verifier and release command. |
| `Directory.Packages.props` | Centrally pin `GitVersion.MsBuild` 7.0.1. |
| `Directory.Build.props` | Apply GitVersion only to `Gamebook.Desktop` and `Gamebook.Editor`, privately. |
| `src/tests/Verify-GitVersion.ps1` | Create disposable Git histories and assert policy behavior with GitVersion.Tool. |
| `src/tests/Verify-ReleasePackaging.ps1` | Verify packaging lock collisions and immutable source-snapshot behavior with a disposable fixture. |
| `src/tests/Verify-GitCliff.ps1` | Verify git-cliff grouping, breaking changes, neutral-commit filtering, and prerelease/stable tag ranges. |
| `tools/Publish-Release.ps1` | Publish both apps and create only the two versioned ZIPs for the calculated SemVer. |
| `.gitignore` | Exclude generated root `release/` output. |
| `cliff.toml` | Keep notes grouping/filtering separate from version calculation and packaging. |
| `README.md` | Document commit rules, version inspection, release tagging, packaging, and notes generation. |
| `docs/feature-ledger.md` | Track both versioning and release-artifact features against verified acceptance evidence. |
| This plan | Record implementation decisions, commands, baseline exceptions, and final verification. |

## Accepted policy and boundaries

- Before the first release tag, the release target is `0.1.0-alpha.N`; existing history does not raise that target.
- Since the last tag, the highest applicable Conventional Commit bump applies once: `fix` is patch, `feat` is minor, and a breaking marker is minor during `0.x`. Later commits advance the numeric prerelease identifier without reapplying the target bump.
- A `vX.Y.Z` tag on HEAD is authoritative and yields stable `X.Y.Z`. The maintainer chooses when to tag `v1.0.0`; tags are never created or moved by scripts.
- Both app assemblies and publish outputs carry the same SemVer and commit for a given commit. SQLite schema versions are unrelated.
- `tools/Publish-Release.ps1` writes `Gamebook.Desktop-<SemVer>.zip` and `Gamebook.Editor-<SemVer>.zip` to `release/<SemVer>/`. Re-running replaces only those named archives. It neither generates notes nor changes tags.
- Packaging requires a clean working tree, builds from a full isolated snapshot of the captured commit, and rechecks the source branch, commit and working tree before promotion. Its per-repository/version lock is shared across Windows sessions.
- git-cliff is optional and separate. Notes group features/fixes, retain breaking changes, and omit neutral-only docs/tests/refactors where appropriate.
- Use full history and disposable repositories for GitVersion behavior tests. Never add fixture tags or commits to the Gamebook checkout.

## Chunk 1: Prove and configure GitVersion policy

### Task 1: Add a disposable-history policy verifier

**Files:**
- Create: `.config/dotnet-tools.json`
- Create: `src/tests/Verify-GitVersion.ps1`

- [x] **Step 1: Pin the matching GitVersion CLI**

Add a local tool manifest that pins `GitVersion.Tool` to `7.0.1`, matching the MSBuild package planned for the apps.

Run from the repository root:

```powershell
dotnet tool restore
dotnet tool list --local
```

Expected: tool restore succeeds and the local tool list reports `GitVersion.Tool` version `7.0.1`.

- [x] **Step 2: Write the failing fixture assertions**

Create `src/tests/Verify-GitVersion.ps1` with helpers that:

1. Create a unique temporary directory and initialize a full Git repository with `main` as its initial branch.
2. Set fixture-only author name/email and create commits with explicit Conventional Commit messages.
3. Run `dotnet tool run dotnet-gitversion -- --show-variable SemVer --target-path <fixture-root>` from the repository root and surface non-zero exit codes and stderr.
4. Accept an optional policy-file path. Without it, exercise GitVersion defaults; with it, copy the candidate `GitVersion.yml` into the fixture.
5. Remove only the uniquely created temporary directory in `finally`.

Assert with the candidate policy:

- Multiple pre-release feature and breaking commits still target `0.1.0-alpha.N`.
- `N` is numeric and increases on successive untagged builds.
- After tag `v0.1.0`, one fix targets `0.1.1-alpha.N`.
- After a fresh `v0.1.0`, one or more features target `0.2.0-alpha.N`; later features advance `N` without changing the target.
- Both `refactor!:` and a multiline `BREAKING CHANGE:` footer on a refactor target `0.2.0-alpha.N` after `v0.1.0`.
- A documentation-only merge after a feature preserves the pending `0.2.0` target.
- A `v0.1.0` or `v1.0.0` tag on HEAD returns that exact stable version.

- [x] **Step 3: Run the fixture against GitVersion defaults**

Run:

```powershell
pwsh -NoProfile -File .\src\tests\Verify-GitVersion.ps1
```

Expected: the policy assertions expose the first default-policy mismatch and the script reports it as a failing assertion (not a swallowed command error). Record the mismatch in this plan before configuring GitVersion.

- [x] **Step 4: Add the minimal root GitVersion configuration**

Create `GitVersion.yml` for continuous delivery with `0.1.0` as the initial target, numbered `alpha` prereleases, `v` tag prefix, tag-on-HEAD stability, and the agreed patch/minor/breaking increment rules. Configure commit-message incrementing so neutral commits cannot cancel an earlier pending bump. The fixture proves GitVersion's default labels are wrong on several branch types, so override labels/modes for built-in release, development, hotfix, support, pull-request, feature and unknown branches to keep every untagged build on `alpha.N` without changing the commit-message bump policy.

- [x] **Step 5: Run all fixture cases with the policy**

Run:

```powershell
pwsh -NoProfile -File .\src\tests\Verify-GitVersion.ps1 -PolicyFilePath .\GitVersion.yml
```

Expected: all assertions pass, including tag precedence, numeric alpha progression on `main`, feature, release, hotfix, support, pull-request and unknown branches, multiline footer parsing, and merge preservation. The fixture root is created under the system temporary directory and removed in `finally`.

- [x] **Step 6: Verify the current repository and commit the policy**

Run:

```powershell
dotnet tool run dotnet-gitversion -- --show-variable SemVer
git rev-parse HEAD
```

Expected: current untagged history reports `0.1.0-alpha.N`. Commit `GitVersion.yml`, the tool manifest, and verifier together after the fixture passes.

## Chunk 2: Embed and inspect app versions

### Task 2: Apply GitVersion to only the shipped apps

**Files:**
- Modify: `Directory.Packages.props`
- Modify: `Directory.Build.props`
- Modify: `README.md`
- Modify: `docs/feature-ledger.md`

- [x] **Step 1: Record the current assembly metadata**

Inspect the existing Desktop and Editor Debug assemblies' `AssemblyVersion`, `FileVersion`, and `AssemblyInformationalVersion` before changing build configuration. Use PowerShell reflection and record the values here so verification distinguishes the new GitVersion behavior from defaults.

- [x] **Step 2: Add the centrally managed MSBuild package**

Add `GitVersion.MsBuild` version `7.0.1` to `Directory.Packages.props`. In `Directory.Build.props`, add a conditional private `PackageReference` only when `MSBuildProjectName` is `Gamebook.Desktop` or `Gamebook.Editor`. Do not apply GitVersion to libraries or tests.

- [x] **Step 3: Build both apps and inspect embedded values**

Run:

```powershell
dotnet build .\src\Gamebook.Desktop\Gamebook.Desktop.csproj --configuration Release
dotnet build .\src\Gamebook.Editor\Gamebook.Editor.csproj --configuration Release
```

Use PowerShell reflection on `bin\Gamebook.Desktop\Release\net10.0\Gamebook.Desktop.dll` and `bin\Gamebook.Editor\Release\net10.0\Gamebook.Editor.dll`. Assert that each `AssemblyInformationalVersion` begins with the GitVersion `SemVer` followed by `+`, contains the full `git rev-parse HEAD` value, and matches the other app.

- [x] **Step 4: Publish both apps and repeat the metadata check**

Publish each app to a distinct temporary directory with `dotnet publish --configuration Release --output <path>`. Inspect the published app assemblies with the same assertions. Remove only the unique temporary directory created by this check.

- [x] **Step 5: Verify stable-tag behavior in a disposable full clone**

After committing the app integration, make a full disposable clone of the Gamebook repository at that commit, tag the clone's HEAD `v1.0.0`, build and publish both apps there, and assert both report exact SemVer `1.0.0` plus the tagged commit ID. Copying or tagging only the policy fixture would not verify the app assemblies. Do not tag the Gamebook checkout.

- [x] **Step 6: Document the release policy**

Update the README with examples of `fix`, `feat`, scoped breaking markers and `BREAKING CHANGE:` footers; show how to inspect GitVersion and assembly metadata; explain `vX.Y.Z` tags and the maintainer-controlled 1.0 transition. State that product versions do not migrate SQLite schemas.

- [x] **Step 7: Build and test the solution**

Run:

```powershell
dotnet build Gamebook.slnx
dotnet test Gamebook.slnx --no-build
```

Expected: build succeeds. Compare suite results with the baseline recorded below; do not broaden this task into unrelated baseline failures. Update the ledger only after the release acceptance evidence is available. Commit the app integration and README separately from the policy fixture.

Task 2 verification (SDK `11.0.100`):

- Pre-change Debug baseline recorded above for both apps.
- App integration commit: `91769f7b336c691c13695491bc18ca7ac90efb0f`. The calculated SemVer was `0.1.0-alpha.228`; GitVersion reported informational version `0.1.0-alpha.228+Branch.feature-versioned-release.Sha.91769f7b336c691c13695491bc18ca7ac90efb0f`.
- `dotnet build .\src\Gamebook.Desktop\Gamebook.Desktop.csproj --configuration Release` and the matching Editor command both succeeded. The Release build assemblies had matching informational version `0.1.0-alpha.228+Branch.feature-versioned-release.Sha.91769f7b336c691c13695491bc18ca7ac90efb0f.91769f7b336c691c13695491bc18ca7ac90efb0f`. Each starts with SemVer plus `+` and contains the full commit.
- Both apps published in Release to distinct unique output directories. The two published DLLs had the same matching informational version as the build assemblies; the assertions passed.
- A `--no-local` full clone at the app integration commit was tagged `v1.0.0` only in the clone. GitVersion calculated exact SemVer `1.0.0`. Both built and published apps reported `1.0.0+Branch.feature-versioned-release.Sha.91769f7b336c691c13695491bc18ca7ac90efb0f.91769f7b336c691c13695491bc18ca7ac90efb0f`; the full clone commit was present throughout. The actual worktree remained untagged.
- `dotnet build Gamebook.slnx`: succeeded, 0 warnings and 0 errors.
- `dotnet test Gamebook.slnx --no-build`: 834 passed and 2 failed, the same two unrelated `GamebookDatabaseCreatorTests` failures as baseline. No unrelated code or tests were changed.
- Verified `GitVersion.MsBuild/7.0.1` is present in Desktop and Editor assets and absent from Domain, Infrastructure, and a unit-test project's assets.

Code-review follow-up: prevent a second SDK-added source revision (SDK `11.0.100`):

- `Directory.Build.props` sets `IncludeSourceRevisionInInformationalVersion=false` only for `Gamebook.Desktop` and `Gamebook.Editor`. `dotnet msbuild <project> -getProperty:IncludeSourceRevisionInInformationalVersion` reported `false` for both apps and `true` for Domain and Infrastructure.
- At pre-follow-up commit `f5219cf2aac38b73475cdb1c4be3b67370e0e51c`, `dotnet gitversion --show-variable SemVer` returned `0.1.0-alpha.229`, and `dotnet gitversion --show-variable InformationalVersion` returned `0.1.0-alpha.229+Branch.feature-versioned-release.Sha.f5219cf2aac38b73475cdb1c4be3b67370e0e51c`.
- Built and published both apps using `dotnet build .\src\Gamebook.<App>\Gamebook.<App>.csproj --configuration Release` and `dotnet publish .\src\Gamebook.<App>\Gamebook.<App>.csproj --configuration Release --output <unique-app-directory>`. Reflection checks ran in separate PowerShell processes against each DLL and asserted that the embedded value exactly equals GitVersion's `InformationalVersion`, starts with SemVer plus `+`, and contains the full commit exactly once.
- Desktop and Editor build/publish outputs all matched GitVersion's informational value exactly; both builds and publishes succeeded. Temporary publish output was removed.

## Chunk 3: Produce versioned release archives

### Task 3: Add the repeatable packaging command

**Files:**
- Create: `tools/Publish-Release.ps1`
- Create: `src/tests/Verify-ReleasePackaging.ps1`
- Modify: `.gitignore`
- Modify: `README.md`
- Modify: `docs/superpowers/specs/2026-12-04-gitversion-design.md`

- [x] **Step 1: Implement version discovery and preflight checks**

The script must run from any current directory by resolving the repository root from `$PSScriptRoot`. Require `git status --porcelain --untracked-files=all` to be empty before publishing so artifacts correspond to the reported commit. Require a cleanly calculated GitVersion result and use its `SemVer`; fail before publishing if the working directory is not a Git checkout or version calculation fails. Do not infer the version from a project file or manually supplied value.

- [x] **Step 2: Publish into isolated temporary directories**

Publish Desktop and Editor in Release configuration to separate, uniquely named temporary output folders. Check `$LASTEXITCODE` after every native command and throw a project-specific error on failure. Do not continue to archive the other app after a publish failure.

- [x] **Step 3: Create only the two versioned archives**

Create `release\<SemVer>` under the repository root. Compress each publish folder's contents to a non-empty, valid ZIP before promotion. Serialize promotion per repository/version. Back up the existing named pair and restore it if either final placement or validation fails; if a name had no prior archive, remove any newly created file on rollback. Re-running may replace those two archive files only; preserve unrelated files. Clean only the script's unique temporary publish directory in `finally`, restore the caller's working directory, and retain primary failures while surfacing cleanup or rollback errors.

Capture the clean commit and branch, build from a full isolated clone checked out at that commit, calculate SemVer for that snapshot, and recheck the original branch, commit and working tree before promotion. Use a named mutex shared across Windows sessions.

- [x] **Step 4: Ignore and exercise generated output**

Add `/release/` to the root `.gitignore`. Run the script on the current alpha history and assert:

- Both named ZIPs exist under `release\<SemVer>`.
- Each ZIP contains the matching app's published executable, assemblies, runtime files, and copied content.
- Both archives' app assemblies contain the calculated SemVer and current full commit ID.
- Re-running replaces the named ZIPs without removing an unrelated sentinel file in the same version directory.
- A failed publish or archive operation exits non-zero and does not report a successful release.
- Dirty tracked or untracked work fails before publishing and creates no release output.
- A second archive-placement failure restores the prior pair, preserves a sibling sentinel, emits no success message, and cleans temporary files.
- A same-version lock collision fails clearly without modifying release output.

- [x] **Step 5: Exercise a tagged stable package**

Run the packaging script from a disposable full clone tagged `v1.0.0`. Assert its output directory and archive names use exactly `1.0.0`; the tag remains unchanged. Never create or move tags from `Publish-Release.ps1`.

- [x] **Step 6: Document the packaging command**

Document the invocation, expected output paths, Release configuration, and the fact that packaging does not create tags or release notes. Commit the packaging script, ignore rule, and documentation together.

**Task 3 verification record**

- SDK: .NET SDK 11.0.100 (publishing the solution's `net10.0` applications).
- Alpha: `pwsh -NoProfile -File D:\dev\gamebook\.worktrees\versioning\tools\Publish-Release.ps1`, launched with the current directory set to the system temp directory. GitVersion returned `0.1.0-alpha.230`; both expected archives were created and contained their app executable, assembly, dependency/runtime config, runtime files, and published license content. Child-process metadata inspection confirmed both informational versions exactly matched `0.1.0-alpha.230+Branch.feature-versioned-release.Sha.ae734ec46d22e0227692d0197c722f6856c1903b`, with the SemVer and full SHA each present once.
- Repeatability: reran the command with `release\0.1.0-alpha.230\task3-sentinel.txt` present; both named archives were replaced and the sentinel survived.
- Failure handling: in a disposable full clone, temporarily removed the Desktop project file and ran the command. It exited 1 with the Desktop-specific failure, produced no success message, and created no release artifacts.
- Archive-failure follow-up: in a disposable clone, a harness made `Compress-Archive` return without creating ZIPs. The script reported an actionable Desktop archive-creation failure, exited nonzero, emitted no success message, created no release output, and removed its temp publish directory. A second harness made `Move-Item` return without placing archives; the explicit final-placement check failed with no ZIP output or success message, and the temp publish directory was removed.
- Stable: full disposable clone tagged `v1.0.0`; archives were named exactly `Gamebook.Desktop-1.0.0.zip` and `Gamebook.Editor-1.0.0.zip` under `release\1.0.0`. Both assemblies reported `1.0.0+Branch.feature-versioned-release.Sha.ae734ec46d22e0227692d0197c722f6856c1903b`; the tag remained on the clone's HEAD and actual checkout tags were unchanged. Clone and verification folders were removed.
- The packaging command never creates/moves tags or generates notes. Git-cliff evaluation remains in Task 4.

**Reliability review follow-up verification**

- Clean alpha: the committed clean checkout packaged `0.1.0-alpha.234` at `d0d33753273a385af66a432b3eb25043763c1c2a`; both archives had valid contents and matching informational metadata. A rerun replaced the prior pair and preserved a sibling sentinel.
- Clean stable: a disposable full clone of that commit tagged `v1.0.0` produced exactly the two `1.0.0` archives; both informational versions matched tagged commit `d0d33753273a385af66a432b3eb25043763c1c2a`, and the tag/actual checkout tags remained unchanged.
- Dirty preflight: an untracked-file clone failed with the commit-correspondence message before publishing; no release directory or script temp directory was created.
- Lock collision: holding the matching repository/version mutex made the clean clone fail clearly before publishing; no artifacts or temp directory remained.
- Regression harness: `pwsh -NoProfile -File .\src\tests\Verify-ReleasePackaging.ps1` verifies dirty preflight, cross-process same-version lock collision, persistent source-edit and branch-movement rejection before promotion, and that a temporary source edit during Desktop publish cannot affect the Editor archive built from the immutable snapshot.
- Second-placement rollback: injected Editor placement failure exited nonzero with no success message. SHA-256 checks confirmed both prior archives were restored byte-for-byte; a second run with no prior archives confirmed newly created ZIPs were removed. The sibling sentinel remained, temp directories were removed, and the mutex was released.
- Cleanup failures: a harness injected a Desktop publish failure plus failures in temp removal and `Pop-Location`. The output retained the publish error and surfaced both cleanup errors; both cleanup paths ran and the mutex was released. The harness removed its deliberately retained temp directory.
- Final snapshot verification at `bb6e9d2693eccf648e18110febb77911d0b3bfa6`: the clean checkout packaged `0.1.0-alpha.236`; both archives' informational versions were exactly `0.1.0-alpha.236+Branch.feature-versioned-release.Sha.bb6e9d2693eccf648e18110febb77911d0b3bfa6`. A disposable full clone of the same commit, tagged `v1.0.0`, packaged exact `1.0.0` archives with matching commit metadata in both apps. The clone and extracted assemblies were removed.

## Chunk 4: Evaluate and document git-cliff

### Task 4: Keep notes generation independent

**Files:**
- Create: `cliff.toml`
- Create: `src/tests/Verify-GitCliff.ps1`
- Modify: `README.md`

- [x] **Step 1: Evaluate existing commit history**

Run `git-cliff --version`, then generate notes over the existing untagged history (the implementation checkout has no release tags) using the proposed configuration. Record the exact tool version and inspect whether feature, fix, breaking-change, and neutral commit behavior matches the approved policy.

- [x] **Step 2: Verify a disposable tag range**

Use a disposable repository with at least two tags, a feature, a fix, a breaking refactor, and docs/tests-only commits. Generate notes for an explicit `<from>..<to>` range and verify user-relevant grouping, breaking-change inclusion, neutral-commit omission, and prerelease/stable tag handling.

- [x] **Step 3: Add only the required notes configuration**

Add `cliff.toml` with Conventional Commit parsing and the agreed grouping/filtering. Do not configure it to calculate or mutate product versions, create tags, or run from the packaging script.

- [x] **Step 4: Document recommendation and command**

Add the recommended git-cliff version/install reference, rationale, configuration boundary, and a concise command such as `git-cliff <from>..<to> --config cliff.toml`. State that notes are generated separately from archives. Commit configuration and README as a focused unit.

**Task 4 verification record**

- `git-cliff --version`: 2.14.2. The README links to official installation guidance and documents `git-cliff <from>..<to> --config .\cliff.toml`.
- `git-cliff --unreleased --config .\cliff.toml` produced Features and Bug Fixes from the existing untagged history before the Task 4 commit. It skipped four non-Conventional commits (the initial commit, a merge commit, and two historical commit subjects without a type); documentation, tests, refactors, and maintenance-only commits were omitted.
- After Task 4 commit `6e280ea`, rerunning against the current history still produced only Features and Bug Fixes; documentation, test, refactor, and maintenance-only commits remained omitted.
- `pwsh -NoProfile -File .\src\tests\Verify-GitCliff.ps1` passed with a disposable history tagged `v0.1.0`, `v0.2.0-rc.1`, and `v0.2.0`. The explicit prerelease range included feature/fix/performance/revert groups and both `!`-marked and footer breaking changes while omitting neutral docs/test/refactor commits. The prerelease-to-stable range emitted the stable version heading and only its own feature/fix commits.

## Final acceptance and feature-ledger updates

- [x] Run `pwsh -NoProfile -File .\src\tests\Verify-GitVersion.ps1 -PolicyFilePath .\GitVersion.yml`; Task 1 verification record contains the passing run.
- [x] Run `dotnet build Gamebook.slnx` and `dotnet test Gamebook.slnx --no-build`; Task 2 records the successful build and test results against baseline.
- [x] Run `tools\Publish-Release.ps1` for the current alpha and a disposable stable tag; Task 3 records archive contents and assembly metadata verification.
- [x] Verify `cliff.toml` against the real history and disposable tag range; Task 4 verification record contains the passing runs.
- [x] Update both versioning entries in `docs/feature-ledger.md` to Complete after all corresponding acceptance checks passed. The ledger review date is 2026-12-05 and both entries link to this plan.
- [x] Commit the final verification record and ledger update. Retain the worktree until the branch is integrated or the user requests cleanup.

## Baseline and verification record

Baseline worktree: `.worktrees/versioning`, branch `feature/versioned-release`, created from design commit `5181e17`.

Baseline command: `dotnet test Gamebook.slnx` with .NET SDK `11.0.100`.

Baseline result: projects built successfully; 834 tests passed and 2 failed in `Gamebook.Infrastructure.Tests.Component`, both in `GamebookDatabaseCreatorTests` (`Create_builds_a_migrated_editor_database_with_configuration_and_no_sample_entries` and `Create_removes_private_temp_artifacts_when_initialization_fails_after_migration`). The failures reproduce before release implementation and are outside this task; do not modify their behavior as part of versioning work.

Task 2 Debug assembly baseline, recorded before changing build configuration with .NET SDK `11.0.100`:

| App | AssemblyVersion | AssemblyFileVersion | AssemblyInformationalVersion |
| --- | --- | --- | --- |
| Desktop | `1.0.0.0` | `1.0.0.0` | `1.0.0+773cb5f8da525089a6fcd976a0eb0ee1fe6d21bb` |
| Editor | `1.0.0.0` | `1.0.0.0` | `1.0.0+773cb5f8da525089a6fcd976a0eb0ee1fe6d21bb` |

Task 1 default-policy check: `pwsh -NoProfile -File .\src\tests\Verify-GitVersion.ps1` failed at the first untagged feature: expected `0.1.0-alpha.N`, got `0.0.1-2`.

Task 1 verification:
- `dotnet tool restore` and `dotnet tool list --local`: succeeded; `gitversion.tool` is `7.0.1`.
- `pwsh -NoProfile -File .\src\tests\Verify-GitVersion.ps1 -PolicyFilePath .\GitVersion.yml`: passed all policy assertions, including feature-branch tag precedence and numeric progression. Feature-branch overrides are necessary because GitVersion's default feature mode is `ManualDeployment` and its tagged-commit increment prevention is disabled.
- An invalid disposable policy produced a nonzero GitVersion failure and left no fixture directory behind.
- `dotnet tool run dotnet-gitversion -- --show-variable SemVer` with `DO_NOT_TRACK=1`: `0.1.0-alpha.225` on untagged commit `1de432c17931169fbeeb5f01349ff2e5d0e437a3` (before the Task 1 commit).

Final verification: pending implementation.
