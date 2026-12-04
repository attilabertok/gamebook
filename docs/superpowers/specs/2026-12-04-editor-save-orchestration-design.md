# GBT-009: Editor save orchestration

## Status and goal

Approved direction for [GBT-009](../../tasks/GBT-009.md): separate save
operation coordination from window-specific focus behavior without changing
what the author sees. This slice is independent of GBT-010 through GBT-013.

## Design

Introduce an editor-owned save coordinator for the existing editability check,
editing lock, window operation tracking, save semaphore and guarded operation.
The window remains responsible for creating the next draft and selecting the
appropriate focus target. It supplies the existing save-and-follow-up action
to the coordinator; the coordinator does not reference Avalonia controls.

Preserve the order and scope of the existing
`MainWindow.SaveEntryAsync`: check editability, acquire the editing lock
before tracking and waiting for the semaphore, run save and the window's
follow-up within the guarded, tracked and serialized operation, release the
semaphore only if acquired, then release the editing lock. Swallow cancellation
only when shutdown was requested, as today. Other exceptions continue through
the existing guard. Preserve the guard's `SaveEntryAsync` operation name
explicitly when moving its call, because it currently comes from
`CallerMemberName`. Keep a single coordinator and semaphore per window.

Save, save-and-new and shortcuts must still call the same window path.
Successful save-and-new creates a draft and focuses the code field; a failed
save focuses the first error without discarding the draft. Rejected actions do
not move focus. Do not add a new shutdown check after a save: a dependency
that completes despite cancellation can currently still run the follow-up.
Do not change close, deletion, book switching, the public view-model API or
save result handling.

## Alternatives

Private method extraction alone is smaller but leaves operation policy in the
window. A new generic operation framework or a new view-model save API would
expand the scope without evidence of a shared need. Use the focused
coordinator, not a feature flag: this is an internal, behavior-preserving
refactoring.

## Verification

Before extraction, characterize the real window's save and save-and-new entry
points, focus, failure, edit lock, serialized/rejected subsequent actions and
shutdown cancellation; use deterministic delayed saves and no timing sleeps.
Preserve existing status and navigation tests. Run focused editor component
and navigation acceptance tests and a solution build. Record results in the
implementation plan; do not mark the task complete without its acceptance
checks.
