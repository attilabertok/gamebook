# GBT-010: Entry preview projection

## Status and goal

Approved direction for [GBT-010](../../tasks/GBT-010.md): move the pure
conversion from current draft content to `EntryPreview` out of
`EntryEditorViewModel`. This slice is independent of GBT-009 and GBT-011
through GBT-013.

## Design

Add a small internal preview projection in the existing editor preview
namespace. It receives prose, choice drafts and a palette, parses paragraphs
with `EntryDraftParser`, preserves choice order and targets, and builds the
same speaker lines and `EntryPreview.Palette`. The view model still owns the
draft and calls this projection. Its existing `CreatePreviewAsync` continues
to load characters and translate failures; a null palette still means
`CharacterPalette.Empty`. It reads the draft only after the character load
completes, so edits made during that await are included.

The projection does not mutate drafts, load data, subscribe to events or
change dirty tracking. Empty prose, unrecognized speakers, explicit and
missing targets and formatting of parsed paragraphs retain their current
behavior. Do not change preview dialogs or reader rendering.

## Alternatives

Keeping private methods in the view model reduces code movement but does not
isolate preview transformations. A new service interface or dependency
injection registration adds no useful variability. Use a static internal
projection and no feature flag for this behavior-preserving refactoring.

## Verification

Before extraction, characterize the public preview path with unsaved text, multiple ordered
choices, empty content, known and unknown speakers, and null and explicit
palettes. Use a controlled delayed character load to verify the draft is read
after the await and cover expected character-load failure. Retain tests for
draft state and stale load/save protection. Run focused entry-editor component
tests and a solution build. Record evidence in the implementation plan before
marking the task complete.
