# Editor Responsibilities

Keep each method at one level of abstraction: authoring workflows name user actions; adapters implement UI and storage mechanics. Extract a collaborator when responsibilities differ, rather than wrapping every statement.

## Authoring workflows

`MainWindow` handles commands, operation lifetime, and workspace transitions. `EditorAuthoringActions` coordinates preview, validation, and playtesting through view models and `IDialogService`. `SavedContentWorkflow` implements the shared saved-versus-draft decision. Workflows return typed navigation intents instead of manipulating controls.

## Presentation adapters

`DialogService` selects the appropriate dialog through `IEditorDialogFactory`. Its factory delegates neutral window creation/sizing to `Gamebook.UI.Dialogs`; shared message/confirmation controls and `DialogHost` own common presentation and cancellation mechanics. Authoring-specific preview/playtest/save decisions remain in the editor. `PreviewParagraphRenderer` maps editor line models into the shared palette-aware story renderer. See [shared UI architecture](shared-ui-architecture.md).

`EntryTreeSelection` owns tree selection synchronization, expansion, and reveal. `EntryEditorView` owns focus and text-input mechanics. View models expose authoring state and semantic operations without constructing controls.

## Functional core

Keep parsing, reference indexing, history transitions, creation contexts, search projections, and mention insertion pure. Use immutable records and existing `Result`/`Option` types for outcomes. UI effects belong in the adapters around those functions.

The next-entry destination is derived from the current draft location unless an explicit tree selection is present. Keep that selection as an optional override; do not cache another independently writable copy of the typed location. Saving preserves the override, and preparing/loading an entry resumes following its location.

Navigation captures the current persisted entry after the save/discard/cancel decision. Only a successful target load publishes the pure history transition containing origin and target; recording the current entry twice is a no-op. This keeps a newly saved first entry reachable through Back without changing history on cancellation or failure.

`CharacterReferenceRename` is the shared operation for rewriting explicit speaker and mention references. Persistence applies it transactionally. The editor applies the same operation to the open draft, its saved baseline, and search projections, preserving unrelated edits and dirty state.

## Change guidelines

- Keep control construction out of authoring workflows.
- Give conditions and operations names that explain their intent.
- Use enums for behavior choices and flags for combined capabilities.
- Prefer content sizing, scrolling, and available-screen constraints.
- Verify observable behavior with generated ordinary data; reserve literals for grammar, boundaries, and expected UI text.
