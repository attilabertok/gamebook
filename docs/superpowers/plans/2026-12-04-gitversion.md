# GitVersion implementation plan

> Implement with the Superpowers executing-plans or subagent-driven-development skill. Track each step below.

**Goal** — Give Gamebook builds a traceable version, starting at `0.1.0-alpha.N` and keeping the transition to `1.0.0` under maintainer control.

**Architecture** — Define release rules once in the repository. Use GitVersion through MSBuild so the reader and editor pick up the same rules during ordinary builds and publishes.

**Tech stack** — Windows, .NET 10, Git, PowerShell and [GitVersion.MsBuild 7.0.1](https://www.nuget.org/packages/GitVersion.MsBuild/7.0.1).

**Spec** — [Approved release policy](../specs/2026-12-04-gitversion-design.md).

**Release-notes tool recommendation** — Evaluate [git-cliff](https://git-cliff.org/) as the commit-history-based release-notes generator. It supports Conventional Commits and custom commit parsers; it formats notes but does not replace GitVersion as the source of version numbers.

## Global constraints

- Use full Git history. Create test commits and tags in a disposable repository.
- Take the largest commit-message bump since the last release tag once. Before 1.0, a breaking change requests a minor bump.
- Version the reader and editor at build time. Keep package versions in `Directory.Packages.props`.
- Use GitVersion's `SemVer` for release folder and artifact names so prereleases follow the `0.1.0-alpha.N` policy and stable artifacts match their `vX.Y.Z` tag.
- Keep generated artifacts under the root `release/` folder and out of source control.

## Review focus

| Case | Expected result |
| --- | --- |
| Existing features and breaking changes before the first tag | First milestone stays at `0.1.0-alpha.N`. |
| Fix followed by several features after `v0.1.0` | Target moves from `0.1.1` to `0.2.0` once. Later commits advance the alpha number. |
| Scoped breaking marker or multiline breaking footer on a refactor | Each independently requests a minor bump during `0.x`. |
| A documentation-only merge after a feature | The merge preserves the feature's pending minor bump. |
| Tagging the current commit and rebuilding | Both apps report the tag's release version and the same commit, including in publish output. |

## Task 1 — Prove the version policy against Git history

- [ ] Add `src/tests/Verify-GitVersion.ps1`. Build a disposable repository on `main` and calculate versions with the matching GitVersion executable. Assert the cases above, including the stable tag `v0.1.0`, a subsequent independent fix, and an explicitly tagged `v1.0.0`. Use a numeric pattern for the alpha suffix and check it increases across successive feature commits.
- [ ] Run the fixture against GitVersion defaults and capture the first policy mismatch.
- [ ] Add root `GitVersion.yml`. Configure continuous delivery with numbered alpha builds, tag-based version calculation, and the agreed patch/minor message rules. Verify that neutral commits cannot cancel an earlier bump and that a tag on HEAD wins.
- [ ] Re-run the fixture and calculate the version from Gamebook's existing untagged history. Expect the full fixture to pass and the checkout to report `0.1.0-alpha.N`. Commit the policy and fixture together.

## Task 2 — Embed and verify the version in the applications

- [ ] Inspect each app's current product version to establish the build check. Pin `GitVersion.MsBuild` in `Directory.Packages.props` and reference it privately for `Gamebook.Desktop` and `Gamebook.Editor` in `Directory.Build.props`.
- [ ] Run `dotnet build Gamebook.slnx` and `dotnet test Gamebook.slnx --no-build`. Publish each app in Release. Compare the informational version in both built and published app assemblies with the calculated SemVer and `git rev-parse HEAD`. Repeat the tag check in a disposable full clone.
- [ ] Document inspection, commit examples, release tags and the transition at 1.0 in the README. Record the SDK, commands, test results and observed product versions here. Update the feature ledger after the checks pass and commit the integration.

## Task 3 — Create versioned release artifacts

- [ ] Add a repeatable PowerShell release command that publishes the reader and editor in Release configuration, then writes versioned archives to `release/<SemVer>/` (for example, `Gamebook.Desktop-0.1.0-alpha.N.zip` and `Gamebook.Editor-0.1.0-alpha.N.zip`). Use the version calculated from the current commit; do not create or move Git tags as part of packaging.
- [ ] Ignore the generated root `release/` directory in Git. Verify the command produces both archives, their contents are the corresponding app publish outputs, and the embedded SemVer and source commit match GitVersion and `git rev-parse HEAD`. Exercise both an alpha build and a tagged stable release in disposable history.

## Task 4 — Validate the release-notes tool recommendation

- [ ] Test git-cliff against the repository's existing Conventional Commit messages and a disposable range between release tags. Confirm it groups the relevant changes, omits commits the project policy considers non-release-worthy where configured, and handles prerelease and stable tags.
- [ ] Record the recommendation, rationale, configuration boundary, and a concise command for compiling notes in the README or release instructions. Keep version calculation in GitVersion and do not add release-note generation to the packaging command unless separately requested.
