# GBT-011: Character rename rewriting

## Status and goal

Approved direction for [GBT-011](../../tasks/GBT-011.md): separate paragraph
rewrite and length checking from EF rename orchestration. This slice is
independent of GBT-009, GBT-010, GBT-012 and GBT-013.

## Design

Extract a private helper in `EfAuthoringPersistence` that processes the
already-loaded tracked paragraphs in their existing enumeration order. Apply
`CharacterReferenceRename` once per paragraph, keep the same reference count,
length limit and `InvalidCharacter` message, and update tracked text exactly
as before. Return the count or the existing error through an appropriate
result; do not introduce a new public contract.

The caller continues to own the same `GamebookDbContext`, immediate SQLite
transaction, initial existence/duplicate checks, paragraph query,
`SaveChangesAsync`, character update, commit and exception translation.
An error before commit leaves persisted paragraph and character data unchanged
when the transaction is disposed. Cancellation is propagated as before; do
not claim cancellation after a successful commit can undo it. Preserve the
existing SQLite name comparison and uniqueness behavior.

## Alternatives

Splitting the store into entry and character interfaces would affect callers,
transactions and composition without being needed here. A pure rewrite plan
would require an additional intermediate collection and could alter ordering
or mutation timing. A private helper preserves the existing boundary with the
least change. No feature flag is needed for an internal, behavior-preserving
refactoring.

## Verification

Before extraction, retain the real SQLite component cases in `EfGamebookStoreTests` for speaker
and mention rewrites, literal escapes, duplicates, case-only names, missing
characters and overflow rollback. Add deterministic characterization for
both failure and cancellation after paragraph writes and before commit, using
the existing EF interceptor/factory pattern; do not use timing sleeps.
Verify both paragraphs and character rows using a fresh context. Run focused
authoring component tests and a solution build; record results in the plan.
