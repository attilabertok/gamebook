# Deferred Review Follow-Ups

Non-essential review findings intentionally deferred to keep current work
focused. Remove an item when it is completed.

## Editor

- Decouple `EntryEditorViewModel` from Avalonia `Window` and
  `EditorNavigationService`; keep UI navigation in `MainWindow` or a
  UI-agnostic coordinator. Deferred from the choice-workflow review because
  current behavior is correct and the refactor is not required for Task 8.
