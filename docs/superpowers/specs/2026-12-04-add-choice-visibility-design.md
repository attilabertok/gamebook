# GBT-008: Keep Add choice visible

## Status and goal

Approved design for [GBT-008](../../tasks/GBT-008.md). Keep **Add choice**
beside **Choices** while authors scroll through a long choice list, without
losing access to story text or the entry footer.

## Layout

Retain the existing stacked reading order. Divide the entry editor into an
upper region for identity, location, story text, mention suggestions and
associated errors; a **Choices** heading with **Add choice**; and a lower
region containing the choices. Give the upper region and choices list
separate, bounded vertical scroll areas. The choices heading stays outside
the list's scroll content; the existing `MainWindow` entry footer remains
outside both regions.

Allocate available height responsively rather than fixing the list height or
introducing a user-adjustable splitter. Ensure the empty list still leaves
the heading and button usable. When space is too small to show all regions
at once, allow the containing area to scroll as needed; the heading must
remain visible while scrolling the choices list itself. Verify real viewport
bounds, not merely visibility properties, and maintain keyboard access to
all controls. Do not promise that every region fits simultaneously at every
window size.

Preserve the existing choice template, target picker and open-target
behavior, move/remove controls, focus of field errors, prose help and
mention completion. Save, preview, playtest and delete remain reachable in
the existing footer. No changes to storage, draft contents or choice order
are required.

## Add, reveal and focus

The existing add handler appends one `ChoiceDraftViewModel`. After layout
realizes its matching `ChoiceTextBox`, bring that control into view within
the choice viewport and focus it for typing. Mouse and keyboard activation
follow the same path. A subsequent add remains possible without scrolling
the choices list back to its beginning.

Queued focus work must verify that the view is attached, the same editor
and choice remain current and the choice still belongs to the collection.
If the entry changes, the choice is removed or the window closes before
realization, do not focus an unrelated control. Preserve the existing
field-error navigation across the new scroll boundaries.

## Temporary feature flag

Register an editor-owned temporary flag in the existing feature registry.
Capture the editor's process feature definition snapshot and resolve the
setting before composing the layout; a book switch retains the captured
setting. With the flag off, keep the current layout and add behavior. With
it on, use the new layout and reveal/focus behavior. Avoid bypasses through
direct calls or alternate UI entry points. Keep storage, validation,
book-switch and unsaved-draft behavior unchanged in both states.
Document the flag's name and how to enable it for an editor launch while
it exists.

Verify off and on through the real editor entry point and action. Once the
new layout meets all checks, remove the flag, its conditional branches,
old layout and opt-in instructions together; retain permanent behavior
tests. Do not mark the task complete before that retirement and verification.

## Acceptance and verification

- Start with an empty list; add and type in the first choice via mouse and
  keyboard. With many choices, test top, middle and bottom list offsets and
  assert heading/button bounds remain within the visible choice region.
- Add at each offset; check exactly one appended choice, its text box fully
  revealed and focused, and the ability to add again without first scrolling
  the list. Cover delayed realization, removal, entry changes and closing.
- Check upper-field and choice error navigation, story editing, mention
  completion, choice targets, moving/removing choices, unsaved drafts and
  footer actions. Confirm normal resizing and keyboard traversal.
- Use Avalonia.Headless component tests for layout/scroll geometry and
  interaction, with desktop acceptance coverage through the actual editor
  window. Set explicit client sizes and verify actual bounds: exercise
  640×480 compact and 960×640 wide, plus the existing 320×240 constrained
  case. Verify resizing, and at constrained sizes use any outer scroll needed
  to reach the heading, upper fields and footer before interacting; after
  scrolling the choice list, the heading must remain visible.
- Run the relevant focused tests, solution build and test suite. Perform
  native Windows checks in compact and wide windows, including mouse,
  keyboard, list scrolling and footer access. Record evidence and any
  unavailable checks rather than claiming completion.

## Alternatives

A fixed-height choices list is simpler but wastes space in taller windows.
Side-by-side responsive columns change the established reading order.
A draggable splitter adds interaction, persistence and accessibility costs.
The approved responsive stacked layout preserves the existing workflow.
