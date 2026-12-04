# GBT-012: Character reference loading

## Status and goal

Approved direction for [GBT-012](../../tasks/GBT-012.md): separate reference
load state coordination from character editing while preserving the existing
view-model bindings. This slice is independent of GBT-009 through GBT-011 and
GBT-013.

## Design

Add an internal character-reference load coordinator that owns the index,
load state and invalidation/loaded versions. It performs the existing
asynchronous reference load, discards a result whose invalidation is observed
at the existing post-load version check, and resets loading on cancellation.
It reports state changes to the owning
view model, which continues to expose `ReferenceStatus`, `ReferenceScenes`,
`ReferenceSummary`, `HasNoReferences` and `IsReferenceIndexStale` and raise
their existing notifications.

Keep selection, filtering, grouping, error formatting, history, pending-color
prompts and `RunExclusiveAsync` in `CharactersViewModel`. The coordinator
does not start its own concurrent operation or alter the busy gate. The view
model remains responsible for mapping expected load errors to `ErrorMessage`
via a synchronous failure callback before the coordinator publishes and
notifies the failed state.
Preserve the existing ordering of state updates, cancellation checks and
notifications, including retry after cancellation and invalidation before the
post-load version check. The current version check and publication are not
atomic across threads; do not claim stronger cross-thread guarantees or add
synchronization as part of this behavior-preserving slice. Typical UI callers
operate through the UI context, but no general thread-safety contract is
established by this refactoring.

## Alternatives

Private methods alone leave the state spread across character editing and
reference loading. A separate public reference view model would change the
binding contract and notification wiring unnecessarily. Use one internal
coordinator with no feature flag for this behavior-preserving refactoring.

## Verification

Before extraction, extend the existing controlled delayed-entry-load fixture to characterize
invalidation during loading, failure, cancellation and retry, including
property notifications and busy state. Retain filter/navigation, history,
pending-color and real character view acceptance tests. Run focused
component and acceptance tests and a solution build. Record evidence in the
plan before marking the task complete.
