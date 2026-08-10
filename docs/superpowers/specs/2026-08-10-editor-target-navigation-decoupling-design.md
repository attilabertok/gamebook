# Editor Target Navigation Decoupling Design

`EntryEditorViewModel` will own only mutable choice/draft state and expose a
UI-neutral target-open intent carrying `EntryId`. `MainWindow` will handle that
intent and invoke the existing dirty-guarded navigation service.

This preserves target-open behavior while removing Avalonia `Window` and
`EditorNavigationService` dependencies from the ViewModel. Focused tests cover
intent emission and MainWindow-handled navigation; the deferred backlog item is
removed once complete.
