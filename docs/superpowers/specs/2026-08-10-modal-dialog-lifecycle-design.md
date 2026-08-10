# Modal Dialog Lifecycle Design

## Goal

Give Reader and Editor the same safe modal-dialog cancellation behavior.

## Behavior

Cancellation requests a dialog close on the Avalonia UI thread, but does not
complete the awaiting operation until the modal `ShowDialog` task or modeless
close event has actually completed. This prevents window shutdown from
disposing services while a dialog remains open.

Normal dialog results, faults, and user cancellation remain unchanged.

## Structure

Move the common await/cancellation state machine into a shared UI helper used
by Reader's dialog host and Editor's modal dialog helper. Reader adopts the
Editor completion semantics; no screens or application-specific dialog content
are shared in this change.

## Validation

Headless tests cover cancellation requesting a close, shutdown remaining
pending until queued UI close executes, normal user results, faults, and
user-cancel results in both applications.
