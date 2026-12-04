# GBT-007: Humanizer for user-facing text

## Status and scope

Approved design for [GBT-007](../../tasks/GBT-007.md). Use Humanizer for
identified editor count labels and, when output equivalence is verified, the
entry-search excerpt. The reader and shared UI were checked for comparable
uses; no direct consumer was identified there.

## Dependency and boundaries

Reference `Humanizer.Core` directly from `Gamebook.Editor` and centrally manage
its version in `Directory.Packages.props`. The documented stable 3.0.10 release
supports .NET 10 and includes neutral English resources. Confirm the selected
version and license at implementation time and update third-party notices if
the repository's existing policy requires it. Do not add a dependency to
other projects without a direct use.

Use the documented English noun inflection and numeric quantity APIs. Do not
register process-global vocabulary rules or claim this localizes the UI:
Humanizer's English inflector does not translate nouns. Preserve numeric
counts, separators, wording and casing except for the grammar corrections
below. This is a focused wording correction and behavior-preserving
refactoring, not a new feature; no feature flag is proposed.

## Count wording

- In `CharacterReferencesViewModel.Summarize`, inflect `scene` and `entry`
  independently. Preserve the ` · ` separator, including `0 scenes · 0
  entries`, `1 scene · 1 entry`, and `1 scene · 2 entries`.
- In `DialogService`, format the line-count rename and delete confirmations
  for zero, one and multiple lines. The singular delete sentence says `1 line
  uses this character`; zero and plural use `use`. Preserve the remainder of
  each message and the confirmation actions and defaults.
- Format speaker-line and inline-mention counts independently in both
  `CharacterUsageCounts` rename and delete confirmations, which are the
  overloads used by `CharactersViewModel`. Preserve the existing explanations
  and ensure `1 speaker line` and `1 inline mention` are singular.
- In `ValidationResultsViewModel.Summary`, retain `No issues found`, category
  order, capitalization and ` · `. Display `1 Error` / `2 Errors` and
  `1 Warning` / `2 Warnings`; keep `Info` as the existing category label at
  any count. Do not change filters or the underlying severity values.

## Entry-search excerpt

`EntrySearchItem` normalizes whitespace and then uses at most 120 characters,
including the single `…` marker when truncated. Evaluate Humanizer's
fixed-length `Truncate` against the existing result, including empty input,
119/120/121-character boundaries, whitespace normalization, embedded Unicode
and supplementary characters at the truncation boundary. Preserve the exact
current output, full search content, matching and rename behavior. If the
selected API cannot match the existing behavior for these cases, keep the
existing implementation and record why rather than changing excerpt semantics.

## Other evaluated uses

Humanizer can humanize identifiers, collections, dates and durations. Do not
change authored story text or IDs, generated error messages, existing
`Speaking, Mentioned` punctuation, or the slash-delimited book identities and
color names. Collection formatting changes conjunctions and filters blanks;
identifier transformations can be lossy. No relevant reader or editor
date/duration/size display was identified. Revisit these capabilities only
when a concrete user-facing requirement warrants the change.

## Verification

Add focused coverage at the existing UI boundaries:

- Exercise independent zero/one/multiple scene and entry combinations.
- Verify complete visible confirmation messages for zero, one and multiple
  lines, plus mixed speaker-line/mention counts in both live confirmations.
  Exercise the real dialog service through the injected factory and a visible
  `IClassicDesktopStyleApplicationLifetime.MainWindow` owner, so the service
  actually calls `CreateConfirmation`. Preserve confirm/cancel actions,
  defaults and cancellation behavior.
- Cover empty and mixed validation summaries, including singular and plural
  errors and warnings, one and multiple Info issues, and unchanged filters.
- Characterize existing excerpts before replacement and test exact boundary,
  whitespace and Unicode outputs, unchanged search beyond the excerpt, and
  rename behavior.
- Run the relevant editor unit/component tests and the solution build with
  analyzers. Record actual verification evidence before marking GBT-007
  complete; preserve unrelated in-progress work.

## Sources

- [Humanizer inflection and quantities](https://humanizr.net/docs/scenarios/inflection-and-quantities/)
- [Humanizer truncation](https://humanizr.net/docs/scenarios/truncation-and-dehumanization/)
- [Humanizer collection formatting](https://humanizr.net/docs/scenarios/collections-and-tuples/)
- [Humanizer.Core on NuGet](https://www.nuget.org/packages/Humanizer.Core)
