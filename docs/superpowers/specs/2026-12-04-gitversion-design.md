# GitVersion and versioned releases

The reader and editor should report the same product version when built from
the same commit. Gamebook already uses Conventional Commit prefixes. This
design also defines repeatable release archives and a separate release-notes
workflow; it does not automate or create release tags.

## Approaches

Choosing every release number by hand would give the maintainer full control
but duplicate information already present in commit messages. Applying each
commit's bump in sequence would make version numbers depend heavily on how
work was split. The selected approach takes the largest applicable bump since
the last release tag once, then uses GitVersion for both app builds and a
PowerShell packaging command. git-cliff remains a separate notes generator.

Putting packaging and notes into MSBuild would tie release actions to ordinary
builds and make them less explicit. Manually maintaining versions and archives
would be simpler initially but duplicate policy and invite drift.

## Release version policy

- Treat `0.1.0` as the first release target. Builds leading up to it carry an
  `alpha` suffix and a numeric prerelease identifier.
- After a release tag, `fix` requests a patch and `feat` requests a minor.
  During `0.x`, a breaking change marked with `!` or a `BREAKING CHANGE:`
  footer also requests a minor bump. Documentation, tests and refactorings
  without a breaking marker do not request a bump.
- For example, after `v0.1.0`, a fix makes the next candidate
  `0.1.1-alpha.N`. Adding a feature changes the target to `0.2.0-alpha.N`.
  Further features before the next release advance the prerelease number
  while the target stays at `0.2.0`. Here `N` is the build's numeric
  prerelease identifier.
- A maintainer tags a release commit with `vX.Y.Z`. A build of that commit
  reports `X.Y.Z`. The maintainer chooses when to tag `v1.0.0` and adopt
  post-1.0 breaking-change rules.

## Build integration

Pin `GitVersion.MsBuild` centrally and apply it only to the reader and editor.
Shared build configuration supplies both applications the calculated SemVer
and source commit in ordinary builds and publishes. Each app built from the
same commit must embed matching values. Product versions and SQLite migration
history serve separate purposes.

## Release archives

Provide a repeatable PowerShell command that publishes both apps in Release
configuration and creates `Gamebook.Desktop-<SemVer>.zip` and
`Gamebook.Editor-<SemVer>.zip` under `release/<SemVer>/`. The command uses the
version from the current Git history and requires a clean working tree,
including no untracked files, so packaged artifacts correspond to the reported
commit. It does not create or move tags and does not generate release notes.
It builds from an isolated snapshot of that commit and rechecks the source
branch, commit and working tree before promotion. Re-running it for the same
version replaces only the two named archives. Promotion is serialized across
Windows sessions per repository and version; the existing named archive pair
is backed up and restored if either replacement or its validation fails.
Unrelated files in the release directory are preserved. Generated release
output is ignored by Git.

## Release notes

Evaluate git-cliff against the existing Conventional Commit history and a
disposable range between tags. Keep version calculation in GitVersion and
notes generation independent of packaging. Configure notes to group user-
relevant features and fixes, include breaking changes, and omit neutral-only
documentation, test, and refactor commits where appropriate. Document the
tool recommendation, configuration boundary, and a concise command to
generate notes.

## Error handling and verification

Fail packaging explicitly if version calculation, either publish, archive
creation, archive validation, or archive placement fails; do not produce
success-shaped partial releases. Always release the promotion lock and restore
the caller's working directory, preserving the primary failure if cleanup
also fails. Test GitVersion rules against disposable full Git histories,
including untagged existing history, multiple features, breaking markers,
neutral merges, post-release fixes, and stable tags. Verify both built and
published assemblies contain the expected SemVer and commit. Exercise the
archive command for prerelease and tagged stable commits, dirty working trees,
lock collisions, and failed promotion rollback; confirm the archives contain
the corresponding publish outputs. Release tags belong to the maintainer.
