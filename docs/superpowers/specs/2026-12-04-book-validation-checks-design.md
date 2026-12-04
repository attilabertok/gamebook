# GBT-013: Book validation checks

## Status and goal

Approved direction for [GBT-013](../../tasks/GBT-013.md): separate entry-local
checks from graph-wide checks without changing the validation contract. This
slice is independent of GBT-009 through GBT-012.

## Design

Keep `GamebookValidation.Validate` responsible for validating inputs and
constructing the maps, reachable set, inbound references and result builder.
Extract private helpers for the existing ordered per-entry pass and the
existing ordered graph pass. Preserve two passes and every append position:
choice issues, unknown mention/speaker issues, empty entry and ending issues
for all ordered entries, followed by unreachable and no-inbound issues for all
ordered entries. Preserve all IDs, severities, messages, guards, duplicate
handling and ordering comparisons.

Do not introduce a rule registry, public interfaces, new validation policy or
new data-loading behavior. This is a structural cleanup, not a feature.

## Alternatives

Extracting a separate class for each rule would make the existing fixed
rules harder to follow and add extension machinery without a recurring need.
Leaving the method unchanged avoids movement but retains two distinct passes
in one body. Use the two private helpers and no feature flag.

## Verification

Before extraction, add a mixed-issue characterization test that asserts the
exact ordered issue sequence including severity, code, message and entry ID.
Include unknown mentions and speakers, case-insensitive duplicates and
local-versus-graph ordering. Retain the configured-start exception and the
existing individual rule and reachability tests. Run
`GamebookValidationTests` and the solution build; record evidence in the plan
before marking the task complete.
