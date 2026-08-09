# Open Gamebook Database Design

## Goal

Let Reader and Editor open a user-selected SQLite gamebook database and
remember that selection across launches while retaining an Open action to
change it.

## Database Selection

Both applications share one per-user JSON preference under LocalAppData. The
preference contains the absolute path of the last successfully opened
`.db` file; it is separate from gamebook data and never writes application
metadata into the selected database.

At startup, an application uses the remembered path when it exists and passes
database validation. Otherwise it uses the existing default database location.
An invalid/missing remembered database produces an actionable startup message
and leaves the preference unchanged.

## Open Workflow

Each main window exposes an **Open…** toolbar action. Avalonia's native file
picker filters SQLite database files (`*.db`) while allowing the user to select
another matching file. The application validates the selection before
persisting it.

On success, the application persists the new preference and recreates its
database-backed composition root against the selected path. Reader returns to
its entry-picker startup flow; Editor reloads its entry tree and editor state.
Failed validation or user cancellation preserves the currently active
database/session and preference.

## Validation and Safety

Validation opens the chosen file through SQLite, verifies it is a readable
SQLite database, and confirms the gamebook schema is compatible by applying
the existing EF migrations before startup. The selected file must be writable
because migrations and authoring may update it. No database is copied or
silently replaced.

Switching databases is serialized with window operations. The current
composition root is disposed only after its outstanding work is cancelled and
awaited; on replacement failure the existing active root remains usable.

## Testing and Documentation

Tests cover preference load/save, invalid/missing paths, picker cancellation,
validation failure preservation, successful persistence, Reader re-entry to
entry selection, Editor reload, and composition disposal/replacement safety.
The README documents selection persistence, the supported `.db` filter, and
how to reset the LocalAppData preference.
