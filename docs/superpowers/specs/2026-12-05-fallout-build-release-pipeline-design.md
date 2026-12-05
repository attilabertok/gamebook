# Fallout build and release pipeline

## Context

Gamebook has a .NET 10 solution with two Avalonia desktop applications, a
solution-wide test suite, StyleCop analysis, and a PowerShell check for legacy
project-local build artifacts. Development and release commands are currently
documented, but the repository has no GitHub Actions workflows.

The existing release design selects GitVersion as the version authority,
proposes `0.1.0-alpha.N` prereleases and maintainer-created `vX.Y.Z` tags, and
specifies separate versioned ZIPs for the reader and editor. That work remains
planned. This design adds a shared build and release pipeline without replacing
or reimplementing that version policy. The existing GitVersion implementation
plan is a prerequisite for packaging and release: its history fixture and
assembly metadata checks must pass before enabling the tag workflow.

[Fallout](https://github.com/Fallout-build/Fallout) is a .NET build
orchestrator. Its GitHub Actions integration generates workflow YAML from
declared build targets. The generated workflows install the .NET SDK, restore
the pinned Fallout tool, and invoke those same targets used locally.

## Goals

- Define restore, build, test, verification, packaging, and release operations
  once as a Fallout target graph.
- Use the same target graph for local commands and GitHub Actions.
- Validate changes on pull requests and on pushes to `main`.
- On a maintainer-created stable version tag, build the existing reader and
  editor ZIPs and create a draft GitHub Release for human review.
- Preserve GitVersion as the sole source of application and artifact versions.
- Keep generated workflow files checked in and reproducible from the Fallout
  build definition.

## Non-goals

- Creating, moving, or selecting release tags automatically.
- Publishing NuGet packages or adding another release channel.
- Introducing a cross-platform release matrix, installer, signing, or
  self-contained deployment policy.
- Generating release notes as part of packaging or release publication.
- Changing the existing GitVersion bump rules or the planned archive naming
  and directory layout.

## Approaches considered

1. **Fallout for local commands only.** Keep GitHub Actions handwritten.
   This limits adoption, but duplicates orchestration and allows local and CI
   steps to drift.
2. **Fallout target graph with generated GitHub Actions (selected).** Local
   and CI execution share target definitions; generated workflow files are
   checked in. This gives one build definition while retaining GitHub Actions
   as the hosted runner.
3. **Fallout plus a broader cross-platform and fully automated release
   system.** This could expand platform coverage and automate more release
   steps, but exceeds the current release decisions and adds runner,
   distribution, and maintenance requirements.

## Design

### Build definition and targets

Add a repository-local Fallout tool manifest pinned to an explicit
`Fallout.GlobalTool` version, a build project under `build/`, the Fallout
root/configuration files, and a thin PowerShell bootstrap for local use.
Developers may also restore the local tool and invoke `dotnet fallout`
directly. A shell bootstrap is unnecessary for the Windows-only pipeline.
Pin the .NET 10 SDK in the repository's `global.json`; GitHub Actions should
use that file rather than selecting an independent SDK version.

The build project owns a small, explicit target graph:

| Target | Responsibility |
| --- | --- |
| `Restore` | Restore `Gamebook.slnx` and the Fallout build project as required. |
| `Build` | Compile the solution in Release configuration by default, including analyzers. |
| `Test` | Run the complete solution test suite without rebuilding, after a successful build. |
| `Verify` | Run `src/tests/Verify-LegacyProjectArtifacts.ps1` and verify generated workflows are current. |
| `Package` | Publish both desktop applications in Release configuration and create the two versioned ZIPs under `release/<SemVer>/`. |
| `Release` | Require a valid stable `vX.Y.Z` tag, run build/test/verification, package both apps, and create or update a draft GitHub Release with the ZIPs. |

Target dependencies define execution order. Local invocation and CI must not
maintain separate command sequences or duplicate version/archive logic.
`Package` remains usable locally and must not create or alter Git tags.
The graph has explicit edges: `Build` depends on `Restore`, `Test` depends on
`Build`, `Verify` depends on `Test`, `Package` depends on `Build`, and
`Release` depends on both `Verify` and `Package`.

The validation workflow invokes `dotnet fallout Verify`. Fallout regenerates
the declared GitHub Actions workflows as part of processing that build
invocation; `Verify` then checks the result. It requires both expected files,
`.github/workflows/validate.yml` and `.github/workflows/release.yml`, to exist
and compares them with the checked-in versions using
`git diff --exit-code -- .github/workflows`. It also requires
`git status --porcelain --untracked-files=all -- .github/workflows` to be
empty. The diff catches modified or deleted tracked files; the status check
catches untracked generated files. Missing expected files fail explicitly.

`Package` takes no version or commit arguments: it reads the calculated
SemVer and source commit from the existing GitVersion build metadata and the
checked-out Git commit. `Release` takes no user-supplied parameters either.
It reads the GitHub Actions context (`Ref`, `Sha`, `Repository`, and `Token`)
through Fallout's `GitHubActions` integration and requires
`GITHUB_ACTIONS=true`. It fails before side effects if that context or the
required token is unavailable, or if `Ref` is not a tag ref. Thus invoking
`Release` locally or from a pull-request workflow fails closed; local users
use `Package`.

`Release` delegates release operations through a small `IReleasePublisher`
interface. The CI implementation uses the GitHub CLI (`gh`) to inspect,
create, and upload draft releases; unit tests use a fake publisher and do not
call GitHub. The tag workflow enables Fallout's GitHub token integration and
passes the token to `gh` through the `GH_TOKEN` process environment; the value
is never written to logs or files. The hosted Windows runner must provide
`gh`; if it is unavailable or authentication fails, the target fails before
creating or modifying a release. Each `gh` operation has a ten-minute process
timeout and fails on a nonzero exit code. Mutating operations are not
automatically retried; a workflow rerun reconciles the draft and assets.

### Continuous integration

Fallout generates and commits a validation workflow for pull requests and
pushes to `main`. It runs on `windows-latest` with the pinned .NET 10 SDK and
executes `Verify`, which depends on restore, build, and the full test suite.
The first implementation should use a single Windows runner; platform
expansion is intentionally deferred.

Both workflows must check out the complete Git history and tags
(`fetch-depth: 0`) before invoking Fallout. GitVersion uses that history to calculate
versions; a shallow checkout can yield incorrect or incomplete release
metadata. The validation workflow grants `contents: read`; the release
workflow grants `contents: write` only to its tag-triggered job.

Fallout also generates the tag-triggered release workflow where its GitHub
Actions generator can express the required `v*` event and permissions. If the
generator cannot represent a required trigger or permission, a minimal,
checked-in GitHub Actions wrapper may invoke `dotnet fallout Release`; it must
not duplicate build, version, or packaging logic.
The release workflow serializes runs by tag ref and does not cancel an
in-progress release; concurrent retries for the same tag must not race draft
creation or asset replacement.

Workflow YAML is generated from the Fallout declarations and committed. After
changing those declarations, run `dotnet fallout Verify` to regenerate the
files and check them against the repository. CI checks the generated files
and repository status after regeneration, preventing drift between the C#
build definition and checked-in workflows.

The generated workflow files are `.github/workflows/validate.yml` and
`.github/workflows/release.yml`. The validation workflow invokes
`dotnet fallout Verify`; the tag workflow invokes `dotnet fallout Release`.
The generated-workflow check runs both
`git diff --exit-code -- .github/workflows` and
`git status --porcelain --untracked-files=all -- .github/workflows` after
regeneration, plus explicit existence checks for the two expected files.

### Versioned archives and draft release

`Package` consumes the SemVer calculated by the existing GitVersion
integration. It publishes the reader and editor in Release configuration and
creates:

- `release/<SemVer>/Gamebook.Desktop-<SemVer>.zip`
- `release/<SemVer>/Gamebook.Editor-<SemVer>.zip`

The package contents follow the existing release design; this pipeline does
not introduce a runtime identifier, self-contained deployment, or installer.
See the [existing archive layout and naming requirements](2026-12-04-gitversion-design.md#release-archives).
Generated `release/` output remains ignored by Git.
Each publish uses a newly created, unique temporary staging directory for that
application, outside the final release directory. Archives are built only
from those fresh outputs, never by zipping an existing publish folder. Resolve
and validate each unique child path beneath `Path.GetTempPath()` before
creating files. Once the staging operation begins, a `finally` block removes
only that child if it exists; cleanup errors are reported without silently
replacing a primary publish or archive failure. The temporary directory used
to download draft assets for hash verification follows the same containment
and cleanup rules. If cleanup is the only failure, the target fails; if a
publish/archive operation already failed, report both errors and preserve the
original failure as primary.

The release target is CI-only; local packaging uses `Package` and needs no
GitHub credentials. The tag must match the canonical stable SemVer grammar
`\Av(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\z`: exactly three
numeric components, no leading zero except the value zero, and no prerelease
or build metadata. The workflow ref must be `refs/tags/<tag>`. Resolve the
tag with `git rev-parse --verify "refs/tags/<tag>^{commit}"` so both annotated
and lightweight tags are dereferenced, then require that commit to equal
`GitHubActions.Sha`. GitVersion's SemVer must exactly equal the tag without
the leading `v`. This keeps stable release tags and calculated application
versions in agreement.

After validation and packaging succeed, `Release` creates a **draft** GitHub
Release containing both ZIPs. It looks up releases by the exact tag name. If
there is more than one matching release, it fails without changing any of
them. If exactly one published release exists, it fails without modifying
it. If exactly one draft exists, rerunning the target replaces only the two
expected ZIP assets and leaves other draft assets untouched. If none exists,
it creates a draft. A failed upload is reported as failure; the draft may
remain incomplete, including if only one upload succeeded. A retry uploads
both expected ZIPs again with replacement enabled for those names, then
downloads both assets and compares their SHA-256 hashes with the just-built
ZIPs before succeeding. Downloaded verification copies are removed after the
comparison. A failed list/create/upload/download operation leaves any draft
in place, reports the command and exit status without exposing the token, and
fails the target. There are no hidden retries; rerunning the serialized
workflow repeats reconciliation. It does not delete unrelated draft assets or
publish the draft.
A narrowly scoped `contents: write` GitHub token is available only to the
tag-triggered release job; pull-request validation runs with read-only
permissions and never receives release credentials. The maintainer reviews
and publishes the draft and controls all tags. The draft body starts empty;
the maintainer supplies or reviews release notes before publishing.

For this pipeline, both applications must expose the exact same
`AssemblyInformationalVersion` value, formed as
`<GitVersion.SemVer>+<full commit object ID from git rev-parse HEAD>`. The
build metadata is exactly the full commit object ID: no branch name or other
suffix is allowed. Archive verification reads the attribute from each
published application assembly and compares the prerelease/core SemVer and
commit components byte-for-byte with GitVersion and `git rev-parse HEAD`.
This makes explicit the metadata representation consumed by packaging. No
additional archive manifest is introduced.

Release notes remain separate from packaging. The existing git-cliff
evaluation and command recommendation stay independent; this pipeline does
not generate or attach notes automatically.

## Failure handling and safety

- Fail the target graph immediately when a required restore, build, test,
  verification, publish, or archive step fails.
- Do not create a draft until both application archives have been produced and
  checked.
- Validate that each archive contains the corresponding publish output and
  that both applications and filenames carry the same SemVer; inspect each
  assembly's `AssemblyInformationalVersion` for the same SemVer and source
  commit. Confirm no files from an earlier publish can enter either archive.
- Never create or move a tag from a build target. Reject non-stable or
  mismatched release refs before performing release side effects.
- Keep workflow permissions minimal. Only the tag-specific release job gets
  `contents: write`; normal CI uses read-only repository permissions.
- Re-running local packaging for the same version follows the existing design:
  replace only the two named ZIPs. A published GitHub Release is immutable to
  the target; an existing published release causes a clear failure.

## Implementation order

The GitVersion implementation plan is a prerequisite for packaging and
release. Fallout's local and CI restore/build/test/verification targets may be
implemented first, but `Package` and the tag-triggered release workflow remain
disabled until GitVersion's history fixture and exact assembly
SemVer/commit-metadata checks pass.

## Verification

The implementation plan should verify:

- Fallout can restore and run the target graph locally on the documented
  Windows/.NET 10 setup.
- The generated validation and tag workflows match the intended triggers,
  runner, SDK, target invocation, artifact paths, and permissions.
- The `Verify` command regenerates workflows, then fails on modified, deleted,
  missing, or untracked workflow files.
- The validation target runs the full solution tests and the legacy-artifact
  verification script; failures in either fail CI.
- Both release archives contain the correct application publish output and
  expose exactly `<GitVersion.SemVer>+<full commit object ID>` through each
  app's `AssemblyInformationalVersion`.
- GitVersion fixture coverage continues to verify prerelease bumps and stable
  tag behavior independently of Fallout.
- Release policy tests cover canonical and noncanonical tag strings, stable
  version mismatch, and annotated and lightweight tag resolution against the
  `GitHubActions.Sha` commit. A fake `IReleasePublisher` exercises create,
  draft-update, duplicate, published, partial-upload, and retry paths without
  creating a real GitHub Release. Release execution requires GitHub Actions
  tag/ref/SHA context and its scoped token; packaging remains usable locally
  without release parameters or credentials.
- Temporary staging uses unique child paths under the system temp directory.
  Resolve and validate each before creating files; once the staging operation
  begins, `finally` removes only that child if it exists. Cleanup errors are
  reported and do not silently replace a primary publish/archive failure.
- Failure cases include version/tag mismatch, failed publish, missing or
  malformed archive output, and attempted replacement of an already-published
  release, as well as reruns against an existing draft with missing or stale
  expected assets. Concurrent release runs for one tag must serialize without
  cancelling an in-progress run.

## References

- [Fallout repository](https://github.com/Fallout-build/Fallout)
- [Fallout build setup](https://docs.fallout.build/docs/getting-started/setup/)
- [Fallout GitHub Actions integration](https://docs.fallout.build/docs/cicd/github-actions/)
- [Existing GitVersion and release design](2026-12-04-gitversion-design.md)
- [Existing GitVersion implementation plan](../plans/2026-12-04-gitversion.md)
- [Versioned archive requirements](2026-12-04-gitversion-design.md#release-archives)
