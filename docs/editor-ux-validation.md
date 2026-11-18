# Editor UX Validation

## Automated coverage

The editor UX regression tests cover session identity, save status and cancellation, stale save results, validation scope/severity filters, immutable history, workspace-specific shortcuts, inherited creation locations, search excerpts, structured field errors, choice-error reordering, character reference grouping/filtering, pending-colour decisions, mention parsing/completion/rendering/rename, and isolated playtest navigation.

Verified on 2026-11-17: 468 tests passed (74 domain, 60 application, 91 infrastructure, 243 desktop), including Revert, accessible field names, creation destinations, keyboard mention interaction, and navigation origins. The legacy-artifact verification passed before those follow-up fixes. Test execution used a 512 MB private-memory watchdog per test process and a 180-second timeout; neither threshold was triggered. The latest build succeeds with two existing nullable warnings in DatabaseFilePickerTests.

Ordinary data uses shared, locally seeded Bogus generators and AutoFixture customizations. Syntax examples, expected UI copy, and boundary cases remain explicit. The screen-sizing tests use generated working areas at 100%, 150%, and 200% scaling. Layout tests resize the actual editor relative to its available screen area, with Fluent templates loaded.

Run from the repository root:

```powershell
dotnet build Gamebook.slnx
dotnet test Gamebook.slnx
```

## Native Windows acceptance evidence

A separate copy of the built editor was exercised through Windows UI Automation against a temporary book; existing books were not opened. Environment: 96 DPI (100% scaling), 2560×1002 working area. Native screenshots were inspected at the initial content-sized window and a 960×640 physical-pixel window. Both the system/dark presentation and light theme were inspected. Light theme used an isolated acceptance host running the production editor App; no Windows theme setting was changed. The normal inspected editor used approximately 89–91 MB private memory; the twenty-choice stress case used approximately 178 MB.

Confirmed through the native UI:

- Five entries saved across two scenes. Act and Chapter were entered once; Save and new retained location and cleared code/prose.
- A Unicode character was added, and its index exposed all five explicit mentions.
- A rendered mention in draft preview opened the matching character catalogue entry.
- Open entry in that index switched to Entries and expanded/revealed the referenced entry in the tree.
- Save remained visible and exposed as a focusable control in the smaller window.
- With the temporary editor confirmed as the foreground window, native Ctrl+N prepared a blank draft and focused Entry code.
- A missing-code save preserved prose; correcting the code saved successfully. Cancelling New entry and validation scope preserved the draft.
- Draft preview included unsaved prose; playtesting the saved version excluded those changes and preserved the editor draft on return.
- Twenty wrapping choice cards, long location names, and long prose retained visible Save and operable scrolling at 960×640 in light theme.
- New entry → Save retained the location typed into a first draft, then cleared code/prose for the next entry.
- Typing @ filtered the catalogue; Down/Enter inserted the selected multiword Unicode character reference. Tab inserted a reference while retaining prose focus. Escape removed the suggestions without changing the query. No clipboard operation was used for this probe.
- A placeholder inherited the unsaved source location, required its own code, and preserved the source prose. Opening/editing it and using Back returned to the source. Target search found remembered prose; an unmatched filter cleared both the row and its selection, and Cancel preserved the source.
- A saved-version validation report explained that unsaved changes were excluded. Opening a result prompted for the draft; Cancel retained it. Save and validate persisted the draft, and opening the empty-entry result navigated to the correct placeholder. Start-entry selection was handled if required.
- Cancelling the native Open book picker retained the draft. Selecting another isolated book and then cancelling the unsaved-changes decision retained both the original database path and draft. Existing books outside the test copies were not selected.

The native accessibility tree uncovered blank names on the inner editable Act/Chapter/Scene controls. Their template inputs now receive those names, with three regression cases. Search, character-form, colour-channel, suggestion-list, and target-picker fields also have explicit accessible names; two regressions check nonempty, distinct form labels. Invalid colour text can be reverted directly; its regression first reproduced the disabled-button defect, then passed after the binding fix.

The stress check also exposed a stale next-entry destination while typing a new location. The destination now follows the draft unless a tree branch was explicitly selected. Two regressions reproduced the stale state; a third covers preservation of explicit destinations across saving. The native New entry → Save scenario confirms inheritance through the actual decision dialog.

Native keyboard acceptance found that multiline text editing consumed Enter before mention completion. Two input-pipeline cases reproduced the newline-instead-of-completion bug. Plain completion commands now run during event tunneling, before normal text editing; modified keys retain normal behavior. Four interaction cases cover Enter, Tab, Down/Enter, and Shift+Enter, followed by passing native Down/Enter, Tab, and Escape checks.

Placeholder acceptance uncovered a missing history origin: opening a target from the first saved source left Back disabled. Navigation now captures the persisted origin after the draft decision, then publishes one immutable transition only after a successful load. Two regressions first reproduced the missing-origin behavior, including saving a new draft during navigation. A pure history test checks that consecutive transitions do not duplicate their shared entry. Native target editing and Back now pass.

This evidence does not establish 150%/200% native scaling, screen-reader announcements, real IME composition, or representative-author usability. Those checks remain pending below.

## Remaining manual checks

These checks require a visible Windows desktop and representative author feedback. Automated native/headless checks do not establish screen-reader quality, IME behavior, or usability with real authors.

- [ ] Open two books in sequence; confirm title/path and draft protection, including cancelled and failed switching.
- [ ] Create a chapter and five entries across two scenes. Enter each location name once; verify Save and new entry retains location and clears prose/choices.
- [ ] Create and open a placeholder from a choice, search by prose, and return through history without losing text.
- [ ] Fail a save, correct the highlighted field, reorder choices, and verify errors remain attached to their choices.
- [ ] Preview an unsaved change; use Edit target and cancel navigation. Playtest saved content, use Back/Forward/Restart, and return with Edit this entry.
- [ ] Validate with dirty text through each scope choice. Confirm empty results, severity filters, entry navigation, start-entry explanation, and stale-report feedback.
- [ ] Add a character, enter a colour, and exercise apply/discard/cancel while selecting another character, adding/renaming, changing tabs, switching books, and closing.
- [ ] Insert multiword and Unicode character mentions by keyboard, including IME input and clipboard operations. Check literal escapes and unresolved-reference warnings.
- [ ] Rename a character referenced in several acts; verify speaker/mention counts, scene grouping, and Open entry navigation. Confirm ordinary unmarked names are not rewritten.
- [ ] Resize on small and large displays at 100%, 150%, and 200% scaling. Check both themes, long paths/identifiers, many choices, visible focus, keyboard order, and accessible names.
- [ ] Ask representative authors to complete the creation/linking/validation sequence; record completion, errors, and hesitation about active book, save target, destination, and validation scope.

## Scope notes

See [Editor responsibilities](editor-architecture.md) for the workflow, presentation-adapter, and functional-core boundaries.

Independent review identified and covered regressions for stale completion context, editor character-link navigation, and character rename synchronization. The deferred invalid-colour Revert issue is now fixed. Native acceptance evidence is recorded above; remaining accessibility, scaling, IME, and representative-author checks are still pending.

Chapters/scenes remain groups inferred from saved entry identifiers. Empty groups, bulk moves, identifier renaming, autosave, and general undo are outside this change. Character references establish the data needed for later hypertext navigation; a reader character-detail/link surface needs a separate product decision. Ordinary unmarked names are not treated as confirmed character references.
