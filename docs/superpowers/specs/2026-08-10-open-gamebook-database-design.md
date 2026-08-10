# Open Gamebook Database Design

## Goal

Let Reader and Editor open a user-selected SQLite gamebook database for the
current session while retaining Open and New Database actions to change it.

## Database Selection

Database selection is session-only. Every fresh application launch uses the
existing default database location; Open and New Database never persist a path
or modify the selected database with application metadata.

## Open Workflow

Each main window exposes an **Open…** toolbar action. Avalonia's native file
picker (`Window.StorageProvider`) filters local SQLite database files (`*.db`).
Unavailable storage providers, cancellation, and non-local selected files leave
the current session unchanged.

The Editor also exposes **New Database…** through a save-file picker. It creates
only a new destination, applies all EF migrations and required infrastructure
records, and does not add sample story entries. If the selected destination
already exists, it displays an error that the database already exists and asks
the user to choose a new name; it never migrates or overwrites that file.

For Open and New, the application first initializes and validates a candidate
composition root. Only after that succeeds does it cancel/await current window
work and hand off the active root. Candidate or handoff failure disposes the
candidate and preserves the active root. Reader then returns to its entry-picker startup flow for a
database with a valid configured start. It rejects an entry-empty database or
one without a valid configured start, preserving its active database and
displaying an actionable message. Editor reloads its tree and editor state.

## Validation and Safety

Open validation opens the chosen file through SQLite, verifies it is a readable
and writable SQLite database with the current gamebook schema, and rejects
files requiring migrations or files newer than the supported schema. A valid
schema with no entries is openable in Editor; Reader requires a configured
start entry and rejects a missing or dangling start. It never
migrates, seeds, copies, or replaces an opened file. New Database is the only
workflow that applies migrations; it leaves story entries empty while creating
required schema/configuration data.

Switching databases is serialized with window operations. The current
composition root is disposed only after its outstanding work is cancelled and
awaited; on replacement failure the existing active root remains usable. The
Reader's initial `Opened` picker must run only once and must not reappear during
a database handoff; the Editor uses its existing dirty-draft confirmation
before replacing a database.

## Testing and Documentation

Tests cover invalid/missing paths, picker cancellation/unavailability/non-local
files, validation failure preservation, schema/newer-file rejection, New
Database migrations without sample entries, Reader empty,
missing-start, and dangling-start rejection plus one-time picker behavior,
Editor empty-database loading/dirty confirmation,
New Database existing-destination error without migration or overwrite, and composition
disposal/replacement safety. The README documents session-only Open and New
Database behavior and the supported `.db` filter.
