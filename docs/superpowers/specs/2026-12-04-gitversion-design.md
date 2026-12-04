# GitVersion for Gamebook builds

The reader and editor should report the same product version when built from
the same commit. Gamebook already uses Conventional Commit prefixes. The
requested policy keeps commit-message bumps throughout initial development.

## Approaches

Choosing every release number by hand would give the maintainer full control
but duplicate information already present in commit messages. Applying each
commit's bump in sequence would make version numbers depend heavily on how
work was split. The proposed approach takes the largest applicable bump since
the last release tag and uses it once to calculate the next release candidate.

## Proposed release policy

- Treat `0.1.0` as the first release target. Builds leading up to it carry an
  `alpha` suffix and a numeric prerelease identifier.
- After a release tag, `fix` requests a patch and `feat` requests a minor.
  During `0.x`, a breaking change marked with `!` or a `BREAKING CHANGE:`
  footer also requests a minor. Documentation, tests and refactorings without
  a breaking marker do not request a bump.
- For example, after `v0.1.0`, a fix makes the next candidate
  `0.1.1-alpha.N`. Adding a feature changes the target to `0.2.0-alpha.N`.
  Further features before the next release advance the prerelease number
  while the target stays at `0.2.0`. Here `N` is the build's numeric
  prerelease identifier.
- A maintainer tags a release commit with `vX.Y.Z`. A build of that commit
  reports `X.Y.Z`. The maintainer chooses when to tag `v1.0.0` and adopt
  post-1.0 breaking-change rules.

## Integration and verification

Use the shared .NET build configuration and a centrally pinned GitVersion
dependency so ordinary builds and publishes embed the calculated version and
source commit in both applications. Document how to inspect a build and tag a
release. Product versions and SQLite migration history serve separate purposes.

Verify the first-release target and the examples above against disposable Git
history, including multiple features, a breaking change and a tagged release.
Check the product version and commit in both compiled applications. Release
tags belong to the maintainer.
