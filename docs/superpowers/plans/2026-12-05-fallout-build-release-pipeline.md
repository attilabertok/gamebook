# Fallout Build and Release Pipeline Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a Fallout-owned build graph and generated GitHub Actions workflows for validating Gamebook and preparing reviewed, versioned releases.

**Architecture:** A pinned Fallout .NET tool runs one C# target graph locally and in GitHub Actions. Restore/build/test/verification ship first; packaging and the tag-triggered draft release are enabled only after the existing GitVersion implementation proves the approved version and assembly-metadata contract.

**Tech Stack:** .NET SDK 10.0.115, Fallout.GlobalTool 10.5.0, GitVersion.MsBuild 7.0.1 (existing prerequisite), PowerShell, GitHub Actions, GitHub CLI, xUnit v3.

---

**Spec:** [Approved Fallout pipeline design](../specs/2026-12-05-fallout-build-release-pipeline-design.md).

**Prerequisite:** Complete Tasks 1 and 2 in [the GitVersion implementation plan](2026-12-04-gitversion.md) before enabling package or release targets. This plan replaces that plan's separate PowerShell packaging command with the Fallout `Package` target; preserve its archive names, version policy, verification requirements, and separate git-cliff evaluation.

**Repository facts:** There is no `global.json`, `.config/dotnet-tools.json`, Fallout build project, or workflow yet. At plan creation, the machine has only SDK 11.0.100 installed; install the .NET 10 SDK before adding the pin. The repository already has centralized test packages and imports `src/tests/TestProject.props` in test projects. Fallout setup should keep its build project separate from `Gamebook.slnx`; the new test project belongs in the solution.

## File map

| File | Responsibility |
| --- | --- |
| `global.json` | Pin the .NET 10 SDK used locally and by generated workflows. |
| `.config/dotnet-tools.json` | Pin and restore Fallout.GlobalTool. |
| `.fallout/build.schema.json`, `.fallout/parameters.json` | Fallout root marker and build configuration. |
| `build/_build.csproj`, `build/Build.cs` | Fallout executable and target graph. |
| `build/Directory.Build.props`, `build/Directory.Build.targets`, `build.ps1` | Isolate the Fallout build project from root MSBuild settings and bootstrap it on Windows. |
| `build/Verification/GeneratedWorkflowVerifier.cs` | Check generated workflow files and Git status, including untracked files. |
| `build/Release/*.cs` | Package metadata, validate tags, isolate publish staging, and coordinate GitHub draft releases. Keep each helper focused. |
| `src/tests/Gamebook.Build.Tests.Unit/` | Unit tests for workflow verification, tag/version rules, package staging, and release coordination. |
| `Gamebook.slnx` | Include the build test project, not the Fallout executable directly. |
| `.github/workflows/validate.yml`, `.github/workflows/release.yml` | Generated validation and release workflows; use a minimal checked-in release wrapper only if the pinned Fallout generator cannot express required GitHub settings. |
| `.gitignore` | Ignore generated root `release/` output. |
| `README.md` | Document local Fallout commands, CI behavior, draft-release review, and manual tag ownership. |
| `docs/superpowers/plans/2026-12-04-gitversion.md` | Reconcile its packaging task with the Fallout `Package` target. |
| `docs/feature-ledger.md` | Track implementation status and link this plan. |

## Chunk 1: Fallout foundation and validation CI

### Task 1: Pin the SDK and install Fallout locally

**Files:**
- Create: `global.json`
- Create: `.config/dotnet-tools.json`
- Create: Fallout scaffolding under `.fallout/` and `build/`
- Create: `build.ps1`
- Modify: `docs/feature-ledger.md`

- [ ] **Step 1: Install the pinned .NET 10 SDK**

Install SDK `10.0.115` from Microsoft's official .NET download, then verify it is available:

```powershell
dotnet --list-sdks
```

Expected: an installed `10.0.115` SDK is listed. Do not rely on the current SDK 11.0.100 for this repository's .NET 10 toolchain.

- [ ] **Step 2: Add the repository SDK pin**

Create `global.json` with SDK version `10.0.115`, `rollForward` set to `latestPatch`, and prerelease SDKs disabled. From the repository root, verify:

```powershell
dotnet --version
```

Expected: `10.0.115` (or a later patch in the same SDK feature band when deliberately updated).

- [ ] **Step 3: Pin Fallout.GlobalTool**

Create a local tool manifest and install Fallout 10.5.0:

```powershell
dotnet new tool-manifest
dotnet tool install --local Fallout.GlobalTool --version 10.5.0
dotnet tool restore
dotnet fallout --help
```

Expected: the manifest records exactly 10.5.0 and the Fallout CLI responds without a global tool installation.

- [ ] **Step 4: Scaffold the Fallout build project**

Run `dotnet fallout :setup` from the repository root. Keep the executable project under `build/`, retain Fallout's root/configuration files and Windows bootstrap, and do not add `_build.csproj` directly to `Gamebook.slnx`. Use Fallout's generated stop files in `build/Directory.Build.props` and `build/Directory.Build.targets` so root `Directory.Build.props` and analyzer settings do not leak into the tool project. Do not keep a generated `build.sh`; this design targets Windows only.

- [ ] **Step 5: Record implementation start and commit the toolchain**

Set the Fallout row in `docs/feature-ledger.md` to **In progress**, update `Last reviewed` to the current date, link this plan, and retain the design link. Check that the generated build project, solution, and central package files have only the intended changes. Commit the SDK pin, local tool, Fallout scaffold, and ledger update as `build: scaffold Fallout pipeline`.

### Task 2: Add focused tests for generated-workflow verification

**Files:**
- Create: `src/tests/Gamebook.Build.Tests.Unit/Gamebook.Build.Tests.Unit.csproj`
- Create: `src/tests/Gamebook.Build.Tests.Unit/GeneratedWorkflowVerifierTests.cs`
- Create: `build/Verification/GeneratedWorkflowVerifier.cs`
- Modify: `Gamebook.slnx`

- [ ] **Step 1: Add the build test project**

Create `Gamebook.Build.Tests.Unit.csproj` following `Gamebook.Domain.Tests.Unit.csproj`: import `..\TestProject.props`, set a non-conflicting `RootNamespace`, and reference `..\..\..\build\_build.csproj`. Add the test project to the `src/tests` folder in `Gamebook.slnx`; do not add the Fallout executable as a separate solution entry.

- [ ] **Step 2: Write failing workflow-verifier tests**

Use temporary Git repositories to cover clean generated files, changed tracked files, deleted expected files, missing expected files, and newly generated untracked files. The expected workflow set starts with `validate.yml`; add `release.yml` to the expected set when Task 7 generates it.

- [ ] **Step 3: Run the focused tests and confirm they fail**

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~GeneratedWorkflowVerifierTests"
```

Expected: the tests fail because the verifier does not yet exist or does not detect each dirty/untracked state.

- [ ] **Step 4: Implement the verifier**

Implement a helper that requires the expected workflow files and runs both `git diff --exit-code -- .github/workflows` and `git status --porcelain --untracked-files=all -- .github/workflows`. Surface Git command failures and non-empty status explicitly; do not treat Git errors as a clean checkout.

- [ ] **Step 5: Re-run the focused tests and commit**

Run the same `dotnet test` command. Expected: all workflow-verifier cases pass. Commit the test project, solution entry, and helper as `test(build): verify generated workflow state`.

### Task 3: Define Fallout validation targets and generate CI

**Files:**
- Modify: `build/Build.cs`
- Modify: `build/Verification/GeneratedWorkflowVerifier.cs`
- Create: `src/tests/Gamebook.Build.Tests.Unit/GeneratedWorkflowContentTests.cs`
- Create: `.github/workflows/validate.yml` (generated)
- Modify: `README.md`
- Modify: `docs/feature-ledger.md`

- [ ] **Step 1: Define the core target graph**

In `Build.cs`, define `Restore`, `Build`, `Test`, and `Verify` with explicit dependencies: `Build` depends on `Restore`, `Test` depends on `Build`, and `Verify` depends on `Test`. Use Release configuration by default; run tests without rebuilding. `Verify` also runs `powershell -ExecutionPolicy Bypass -File .\src\tests\Verify-LegacyProjectArtifacts.ps1` and the generated-workflow verifier. Propagate every nonzero exit code.

- [ ] **Step 2: Add failing assertions for validation-workflow content**

Create `GeneratedWorkflowContentTests.cs` to assert the generated validation workflow includes pull-request and `main` push triggers, `windows-latest`, SDK setup using `global.json`, `dotnet tool restore`, `dotnet fallout Verify`, `fetch-depth: 0`, and `contents: read`.

- [ ] **Step 3: Run the content tests and confirm they fail**

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~GeneratedWorkflowContentTests"
```

Expected: tests fail because `.github/workflows/validate.yml` has not been generated yet.

- [ ] **Step 4: Add the GitHub Actions declaration and generate CI**

Add Fallout GitHub Actions configuration for pull requests and pushes to `main`, running on `windows-latest` and invoking `dotnet fallout Verify`. Configure checkout with `fetch-depth: 0`, use `global.json` for SDK setup, and grant only `contents: read`. Generate `.github/workflows/validate.yml` by invoking the Fallout build after changing the attribute.

- [ ] **Step 5: Run target and workflow assertions**

Run the focused generated-workflow tests, then run `dotnet fallout Build` a second time and confirm the generated YAML is unchanged. Expected: content assertions pass and verifier tests cover modified, deleted, missing, and untracked files. Do not expect the clean-worktree check to pass until the new workflow is committed.

- [ ] **Step 6: Document local commands and commit validation CI**

Add concise Fallout setup and target commands to the README build section. Keep existing test and legacy-artifact commands. Commit the target graph, generated workflow, tests, and README change as `build: add Fallout validation workflow`.

- [ ] **Step 7: Verify the committed validation workflow**

After the workflow is committed, run `dotnet fallout Verify`. Expected: the full solution tests and legacy-artifact check pass, both workflow Git checks are clean, and no generated file is untracked.

## Chunk 2: GitVersion integration and versioned packaging

### Task 4: Reconcile the existing GitVersion plan before packaging

**Files:**
- Modify: `docs/superpowers/plans/2026-12-04-gitversion.md`
- Modify only if required by the prerequisite: `Directory.Build.props`, `Directory.Packages.props`, `Gamebook.slnx`, `src/Gamebook.Desktop/Gamebook.Desktop.csproj`, `src/Gamebook.Editor/Gamebook.Editor.csproj`

- [ ] **Step 1: Complete and verify the existing GitVersion prerequisites**

Complete Tasks 1 and 2 of `docs/superpowers/plans/2026-12-04-gitversion.md` before implementing package/release targets. Run its Git-history fixture, then:

```powershell
dotnet build .\Gamebook.slnx --configuration Release
dotnet test .\Gamebook.slnx --configuration Release --no-build
```

Expected: the fixture passes, the current untagged checkout calculates the planned alpha SemVer, and both app assemblies expose the same `<GitVersion.SemVer>+<full commit object ID>` value.

- [ ] **Step 2: Align the prior GitVersion plan with this design**

Update Task 2 in the GitVersion plan to require the exact `<GitVersion.SemVer>+<full commit object ID>` assembly value. Update Task 3 to make this plan's Fallout `Package` target the sole packaging implementation. Preserve archive paths/names and acceptance checks; remove the separate PowerShell packaging-command requirement. Keep Task 4's git-cliff evaluation independent.

- [ ] **Step 3: Commit the plan reconciliation**

Review the two plans together to confirm version policy, source metadata, archive naming, and release-note boundaries agree. Commit the GitVersion-plan edit as `docs: route release packaging through Fallout`.

### Task 5: Build and verify versioned archives

**Files:**
- Create: `build/Release/PackageArtifacts.cs`
- Create: `build/Release/PublishWorkspace.cs`
- Create: `src/tests/Gamebook.Build.Tests.Unit/PackageArtifactsTests.cs`
- Create: `src/tests/Gamebook.Build.Tests.Unit/PublishWorkspaceTests.cs`
- Modify: `build/Build.cs`
- Modify: `.gitignore`

- [ ] **Step 1: Write failing package and staging tests**

Cover both archive names under `release/<SemVer>/`, inclusion of the correct app publish output, extraction of each final ZIP and inspection of its app assembly's `AssemblyInformationalVersion`, identical version/commit metadata, isolation from files left by earlier publishes, cleanup-only failure reporting, and cleanup failure alongside a publish/archive failure. Assert the primary operation failure remains primary and both errors are reported.

- [ ] **Step 2: Run the focused tests and confirm they fail**

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~PackageArtifactsTests|FullyQualifiedName~PublishWorkspaceTests"
```

Expected: the cases fail before the package/staging helpers exist.

- [ ] **Step 3: Implement safe publish staging and archive creation**

Create unique app-specific staging children beneath `Path.GetTempPath()`, validate each resolved path is strictly below that root, and publish into empty directories. Use a `finally` block to clean up only those children. Report cleanup errors; if another operation already failed, report both while preserving the original failure. Create the two ZIPs from fresh publish outputs only.

- [ ] **Step 4: Implement the Fallout `Package` target**

Read SemVer and the full source commit from the verified GitVersion build metadata and current checkout. Publish Desktop and Editor in Release configuration; write only the two planned ZIP names beneath `release/<SemVer>/`. Verify each app's `AssemblyInformationalVersion` exactly matches `<GitVersion.SemVer>+<full commit object ID>`. Do not create or modify tags.

- [ ] **Step 5: Ignore generated output and run package tests**

Add root `release/` to `.gitignore` (avoid duplicate rules if already added by the prerequisite plan). Run the focused test command from Step 2. Expected: all package and cleanup cases pass.

- [ ] **Step 6: Exercise local packaging and commit**

Run `dotnet fallout Package` on the full-history checkout. Verify both archives exist under the expected SemVer directory, extract each into a temporary directory, and inspect its entries for the matching application outputs. The focused package tests must also extract each final ZIP and assert that the contained app assembly's `AssemblyInformationalVersion` equals GitVersion SemVer plus the full commit ID. Commit package helpers, tests, target, and ignore rule as `build: package versioned desktop archives`.

### Task 6: Validate release tags and coordinate draft publishing

**Files:**
- Create: `build/Release/ReleaseTagValidator.cs`
- Create: `build/Release/GitTagResolver.cs`
- Create: `build/Release/IReleasePublisher.cs`
- Create: `build/Release/IGitHubCliRunner.cs`
- Create: `build/Release/GitHubCliRunner.cs`
- Create: `build/Release/GitHubCliReleasePublisher.cs`
- Create: `build/Release/ReleaseCoordinator.cs`
- Create: `src/tests/Gamebook.Build.Tests.Unit/ReleaseTagValidatorTests.cs`
- Create: `src/tests/Gamebook.Build.Tests.Unit/GitTagResolverTests.cs`
- Create: `src/tests/Gamebook.Build.Tests.Unit/ReleaseCoordinatorTests.cs`
- Create: `src/tests/Gamebook.Build.Tests.Unit/GitHubCliReleasePublisherTests.cs`
- Modify: `build/Build.cs`

- [ ] **Step 1: Test the canonical stable-tag rule first**

Add tests that accept `v0.1.0` and `v1.0.0`, and reject leading-zero components, missing components, negative values, prerelease/build metadata, missing `v`, whitespace, and malformed refs. Use the exact grammar from the spec: `\Av(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\z`.

- [ ] **Step 2: Run the tag tests and confirm they fail**

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~ReleaseTagValidatorTests"
```

Expected: the tests fail until the validator exists.

- [ ] **Step 3: Write failing annotated/lightweight tag-resolution tests**

Create temporary Git repositories with both annotated and lightweight tags and assert that resolving `refs/tags/<tag>^{commit}` returns the commit ID expected from `GitHubActions.Sha`. Include a tag that points at a different commit and a missing tag.

- [ ] **Step 4: Run resolver tests and confirm they fail**

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~GitTagResolverTests"
```

Expected: tests fail because tag resolution is not implemented.

- [ ] **Step 5: Implement tag resolution and run focused tests**

Implement resolution using `git rev-parse --verify "refs/tags/<tag>^{commit}"`; propagate Git errors and mismatches. Run the resolver test command from Step 4. Expected: annotated and lightweight tags pass; missing and mismatched tags fail explicitly.

- [ ] **Step 6: Write failing release-coordinator tests**

Add `IReleasePublisher` and fake-publisher tests for no existing release, one draft, preservation of unrelated draft assets, one published release, duplicate matches, missing/stale expected assets, one failed upload followed by retry, downloaded-asset hash mismatch, and cleanup of downloaded verification assets after success and failure. No unit test may make a real GitHub request.

- [ ] **Step 7: Run coordinator tests and confirm they fail**

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~ReleaseCoordinatorTests"
```

Expected: tests fail because the coordinator does not yet exist.

- [ ] **Step 8: Write failing CLI adapter boundary tests**

Use a fake `IGitHubCliRunner` to assert the token is present only in the child environment, absent from arguments/log output/persisted files, and that timeout and nonzero-exit results become explicit failures. Run:

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~GitHubCliReleasePublisherTests"
```

Expected: tests fail because the adapter boundary is not implemented.

- [ ] **Step 9: Implement release coordination and safe GitHub CLI operations**

Require `GITHUB_ACTIONS=true`, a non-PR tag ref, the validated tag/SHA/GitVersion match, `GitHubActions.Repository`, and a nonempty Fallout token before side effects. Use `IReleasePublisher` for the coordinator and the tested `IGitHubCliRunner` seam for `gh`. Pass the token only through the child process's `GH_TOKEN` environment; never log or persist it. Bound each invocation to ten minutes, surface nonzero exits/timeouts without secrets, and do not automatically retry mutations. Re-download assets into a unique, containment-validated temp child and clean it in `finally`; report cleanup errors while preserving any primary failure. Update only the two expected ZIP assets, verify SHA-256 for both, and preserve unrelated draft assets.

- [ ] **Step 10: Run all focused release tests**

```powershell
dotnet test .\src\tests\Gamebook.Build.Tests.Unit\Gamebook.Build.Tests.Unit.csproj --configuration Release --filter "FullyQualifiedName~ReleaseTagValidatorTests|FullyQualifiedName~GitTagResolverTests|FullyQualifiedName~ReleaseCoordinatorTests|FullyQualifiedName~GitHubCliReleasePublisherTests"
```

Expected: canonical tag cases, tag/SHA checks, draft reconciliation, partial-upload retry, unrelated asset preservation, SHA verification, token redaction, timeout, and error propagation all pass without real GitHub access.

- [ ] **Step 11: Commit tested release coordination**

Commit tag validation/resolution, publisher/coordinator, CLI runner, and their tests as `build: coordinate tagged draft releases`. Staging helpers remain in the package commit from Task 5.

## Chunk 3: Tag workflow, documentation, and acceptance

### Task 7: Generate and verify the tagged-release workflow

**Files:**
- Modify: `build/Build.cs`
- Modify: `build/Verification/GeneratedWorkflowVerifier.cs`
- Create: `.github/workflows/release.yml` (generated, or minimal wrapper if required)
- Modify: `.github/workflows/validate.yml` (regenerated)
- Modify: `src/tests/Gamebook.Build.Tests.Unit/GeneratedWorkflowVerifierTests.cs`
- Modify: `src/tests/Gamebook.Build.Tests.Unit/GeneratedWorkflowContentTests.cs`

- [ ] **Step 1: Add the Fallout `Release` target**

Make `Release` depend on `Verify` and `Package`. Before any release side effect, require `GITHUB_ACTIONS=true`, a non-PR event, `GitHubActions.Repository`, a `refs/tags/<tag>` ref matching `\Av(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\z`, the dereferenced tag commit to equal `GitHubActions.Sha`, GitVersion SemVer to equal the tag without `v`, and a nonempty token. Missing context or any mismatch fails closed. Do not add a target that creates or moves tags.

- [ ] **Step 2: Confirm the GitVersion activation gate**

Before generating or enabling `.github/workflows/release.yml`, verify Tasks 1 and 2 of the GitVersion plan passed: the history fixture succeeds, the checkout calculates the planned prerelease version, and both built and published apps expose the exact SemVer-plus-full-commit metadata. Until then, do not invoke `Package`, generate the tag-triggered workflow, or grant any job `contents: write`. Record the passing commands/results; proceed only after all three checks pass.

- [ ] **Step 3: Generate the stable-tag workflow after the gate**

Configure a `v*` tag trigger, full-history checkout, `windows-latest`, the pinned SDK, and `dotnet fallout Release`. Set `contents: write` only on the release job, enable Fallout's GitHub token context there, and serialize runs with `group: release-${{ github.ref }}` and `cancel-in-progress: false`. If Fallout 10.5.0 cannot express the trigger, permissions, or concurrency, use a minimal checked-in wrapper that only invokes the Fallout target.

- [ ] **Step 4: Expand generated-workflow verification to both files**

Add `.github/workflows/release.yml` to the verifier's expected file set and update the verifier and content tests for both generated files. Regenerate with `dotnet fallout Build`; confirm both files exist. Do not run the clean-worktree `Verify` target until after the generated files are committed.

- [ ] **Step 5: Inspect generated workflow assertions**

Run the workflow-content tests. Assert validation has pull-request/`main` triggers and `contents: read`; release has only `v*` tag triggers, `contents: write`, `fetch-depth: 0`, the correct SDK/tool setup and target, and exact per-tag non-cancelling concurrency. Record SHA-256 hashes of both generated YAML files, run `dotnet fallout Build` a second time, and confirm the hashes are unchanged. The clean-worktree check is expected to pass only after commit.

- [ ] **Step 6: Commit generated workflows**

Commit `Build.cs`, verifier updates, generated workflow files, and tests as `ci: add Fallout release workflow`.

- [ ] **Step 7: Verify both committed workflows**

Run `dotnet fallout Verify` after committing. Expected: both workflow files exist, their generated output has no tracked or untracked changes, the full test suite and legacy-artifact check pass, and the target exits successfully.

### Task 8: Document operation and finish acceptance

**Files:**
- Modify: `README.md`
- Modify: `docs/feature-ledger.md`

- [ ] **Step 1: Document local build targets**

Document local tool restore, `dotnet fallout Verify`, and `dotnet fallout Package`. State that CI validates pull requests and `main`; stable tags are maintainer-created; tag pushes create drafts rather than published releases; reviewers supply/approve release notes before publishing.

- [ ] **Step 2: Run the complete validation commands**

```powershell
dotnet tool restore
dotnet fallout Verify
```

Expected: tool restore and `Verify` pass; `Verify` runs the Release build, full solution tests, legacy-artifact check, and generated-workflow checks, leaving no workflow diff or untracked workflow file.

- [ ] **Step 3: Verify archives and release safeguards**

After Task 7 Step 2's prerequisite evidence is recorded, run `dotnet fallout Package`; extract both archives and verify contents, SemVer, exact assembly metadata, SHA-256, and clean staging cleanup. Run fake-publisher tests for draft creation, one-draft replacement, preservation of unrelated assets, duplicate and published-release rejection, stale/missing expected assets, partial upload, retry reconciliation, and downloaded-asset hash mismatch. Use disposable annotated/lightweight tag repositories to test tag dereferencing and SHA comparison; do not create or push a real Git tag or GitHub Release during verification.

- [ ] **Step 4: Update feature tracking and commit documentation**

Update `docs/feature-ledger.md` with the implementation plan link, set `Last reviewed` to the current date, and update the status. Mark the pipeline **Complete** only after all acceptance checks above pass; otherwise leave **In progress** and record the failing check. Commit the README and ledger changes as `docs: document Fallout pipeline`.
