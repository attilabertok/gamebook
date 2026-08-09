# Open Gamebook Database Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let Reader and Editor open remembered SQLite gamebook databases; let Editor create empty migrated databases safely.

**Architecture:** Infrastructure owns LocalAppData preference storage and strict database validation. Desktop windows own native Avalonia picker interactions and only replace their active composition after a candidate database is accepted. New Editor databases apply migrations but deliberately bypass sample seeding.

**Tech Stack:** .NET 10, Avalonia StorageProvider, EF Core SQLite, Microsoft.Data.Sqlite, xUnit v3.

---

## Chunk 1: Database Selection Services

### Task 1: Add shared database-preference persistence

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/DatabaseSelectionPreferenceStore.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/IDatabaseSelectionPreferenceStore.cs`
- Test: `src/tests/Gamebook.Infrastructure.Tests/Persistence/DatabaseSelectionPreferenceStoreTests.cs`

- [ ] **Step 1: Write failing preference-store tests**

Cover missing preference, successful save/load of an absolute `.db` path,
corrupt JSON deletion/fallback, inaccessible preference deletion/fallback,
atomic replacement, and concurrent writer serialization. Use a temporary
LocalAppData-equivalent root through an injectable path/lock abstraction.

- [ ] **Step 2: Run focused tests**

Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~DatabaseSelectionPreferenceStoreTests`

Expected: fail because the store does not exist.

- [ ] **Step 3: Implement versioned LocalAppData persistence**

Persist `{ "version": 1, "databasePath": "..." }` at
`%LocalAppData%\Gamebook\database-selection.v1.json`. Write a same-directory
temporary file, atomically replace the preference, and guard write/read-repair
with a per-user named mutex. Delete corrupt/unreadable preference files and
return no selection; never throw a success-shaped fallback.

- [ ] **Step 4: Run focused tests and commit**

Run the Step 2 command.

```powershell
git add src\Gamebook.Infrastructure src\tests\Gamebook.Infrastructure.Tests
git commit -m "feat: persist selected gamebook database"
```

### Task 2: Validate existing databases and create empty editor databases

**Files:**
- Create: `src/Gamebook.Infrastructure/Persistence/GamebookDatabaseValidator.cs`
- Create: `src/Gamebook.Infrastructure/Persistence/GamebookDatabaseCreator.cs`
- Test: `src/tests/Gamebook.Infrastructure.Tests/Persistence/GamebookDatabaseValidatorTests.cs`
- Test: `src/tests/Gamebook.Infrastructure.Tests/Persistence/GamebookDatabaseCreatorTests.cs`

- [ ] **Step 1: Write failing validator and creator tests**

Test readable/writable current-schema validation, invalid SQLite rejection,
pending migration rejection, newer-schema rejection, Editor acceptance of a
schema-valid entry-empty database, and Reader rejection of entry-empty,
missing-start, and dangling-start databases. Test New Database applies
migrations and required configuration data without sample entries, and refuses
an existing destination without opening, migrating, or overwriting it.

- [ ] **Step 2: Run focused tests**

Run: `dotnet test Gamebook.slnx --filter "FullyQualifiedName~GamebookDatabaseValidatorTests|FullyQualifiedName~GamebookDatabaseCreatorTests"`

Expected: fail because validator and creator do not exist.

- [ ] **Step 3: Implement strict validation and creation**

Use a short-lived SQLite/EF context. Existing-file validation must never call
`Migrate` or `SampleDataSeeder`; compare pending/applied migrations and reject
unsupported schema states. Reader validation additionally requires a configured
start that exists in Entries. Creator must use create-new file semantics,
migrate, ensure required configuration records, omit sample entries, and clean
only its incomplete newly-created file on failure.

- [ ] **Step 4: Run focused tests and commit**

```powershell
git add src\Gamebook.Infrastructure src\tests\Gamebook.Infrastructure.Tests
git commit -m "feat: validate and create gamebook databases"
```

## Chunk 2: Reader and Editor Database Switching

### Task 3: Add picker and candidate-root replacement infrastructure

**Files:**
- Create: `src/Gamebook.Desktop/Services/DatabaseFilePicker.cs`
- Create: `src/Gamebook.Desktop/Services/DatabaseSwitchCoordinator.cs`
- Create: `src/Gamebook.Editor/Services/DatabaseFilePicker.cs`
- Create: `src/Gamebook.Editor/Services/DatabaseSwitchCoordinator.cs`
- Modify: `src/Gamebook.Desktop/DesktopComposition.cs`
- Modify: `src/Gamebook.Editor/EditorComposition.cs`
- Test: `src/tests/Gamebook.Desktop.Tests/DatabaseSwitchCoordinatorTests.cs`

- [ ] **Step 1: Write failing switch-coordinator tests**

Cover picker unavailable, cancellation, non-local file, validation failure,
candidate initialization failure, successful candidate handoff, prior-root
retention on failure, preference-write failure retaining the new session root
but old saved path, cancellation/await before old-root disposal, and serialized
switch requests.

- [ ] **Step 2: Run focused tests**

Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~DatabaseSwitchCoordinatorTests`

Expected: fail because switching abstractions do not exist.

- [ ] **Step 3: Implement picker and replacement coordination**

Use `Window.StorageProvider.OpenFilePickerAsync` with a `.db` file type and
reject unavailable or non-local selections. Create and validate a candidate
provider before touching the active provider. On success, cancel/await current
window operations, swap active root, then attempt preference persistence. If
preference persistence fails, retain the new active root for the session and
retain the old preference. Dispose failed candidates and never dispose a still
active root.

- [ ] **Step 4: Run focused tests and commit**

```powershell
git add src\Gamebook.Desktop src\Gamebook.Editor src\tests\Gamebook.Desktop.Tests
git commit -m "feat: coordinate gamebook database switching"
```

### Task 4: Wire Open into Reader and Editor

**Files:**
- Modify: `src/Gamebook.Desktop/MainWindow.axaml`
- Modify: `src/Gamebook.Desktop/MainWindow.axaml.cs`
- Modify: `src/Gamebook.Desktop/App.axaml.cs`
- Modify: `src/Gamebook.Editor/MainWindow.axaml`
- Modify: `src/Gamebook.Editor/MainWindow.axaml.cs`
- Modify: `src/Gamebook.Editor/App.axaml.cs`
- Test: `src/tests/Gamebook.Desktop.Tests/ReaderDatabaseOpenTests.cs`
- Test: `src/tests/Gamebook.Desktop.Tests/Editor/EditorDatabaseOpenTests.cs`

- [ ] **Step 1: Write failing UI-independent workflow tests**

Reader tests cover one initial Opened picker invocation, successful Open
returning to entry selection, and rejection of empty/missing/dangling starts
without replacing the active database. Editor tests cover successful Open tree
reload and dirty-draft confirmation before switching.

- [ ] **Step 2: Run focused tests**

Run: `dotnet test Gamebook.slnx --filter "FullyQualifiedName~ReaderDatabaseOpenTests|FullyQualifiedName~EditorDatabaseOpenTests"`

Expected: fail because toolbar actions/workflows are absent.

- [ ] **Step 3: Add Open toolbar actions and handoff UI**

Add **Open…** buttons to both windows. Route Reader selection through normal
entry startup only after candidate validation; never rerun its initial Opened
picker during replacement. Route Editor switching through existing dirty
navigation confirmation and refresh only after successful handoff. Display
actionable errors without changing the active database.

- [ ] **Step 4: Run focused tests and commit**

```powershell
git add src\Gamebook.Desktop src\Gamebook.Editor src\tests\Gamebook.Desktop.Tests
git commit -m "feat: open selected gamebook databases"
```

### Task 5: Add Editor New Database workflow

**Files:**
- Modify: `src/Gamebook.Editor/MainWindow.axaml`
- Modify: `src/Gamebook.Editor/MainWindow.axaml.cs`
- Modify: `src/Gamebook.Editor/Services/DatabaseFilePicker.cs`
- Modify: `src/Gamebook.Editor/Services/DatabaseSwitchCoordinator.cs`
- Test: `src/tests/Gamebook.Desktop.Tests/Editor/NewDatabaseTests.cs`

- [ ] **Step 1: Write failing New Database tests**

Cover save-picker cancellation, existing destination error without overwrite or
migration, empty migrated database successful activation, no seeded story
entries, preference persistence, and preference-write failure retaining the
new session database with old saved preference.

- [ ] **Step 2: Run focused tests**

Run: `dotnet test Gamebook.slnx --filter FullyQualifiedName~NewDatabaseTests`

Expected: fail because New Database workflow is absent.

- [ ] **Step 3: Implement New Database**

Use `SaveFilePickerAsync` constrained to `.db`. Check destination existence
before creation; surface the required “database already exists; choose a new
name” message. Create/migrate empty schema through the Infrastructure creator,
then use the same candidate-root handoff and preference behavior as Open.

- [ ] **Step 4: Run focused tests and commit**

```powershell
git add src\Gamebook.Editor src\tests\Gamebook.Desktop.Tests
git commit -m "feat: create empty gamebook databases"
```

## Chunk 3: Documentation and Delivery

### Task 6: Document database selection and verify full behavior

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Update README**

Document Open/New Database actions, shared LocalAppData preference path,
supported `.db` files, validation rules, empty-editor/Reader rejection behavior,
and preference reset by deleting
`%LocalAppData%\Gamebook\database-selection.v1.json`.

- [ ] **Step 2: Run full verification**

```powershell
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
```

Expected: build succeeds and all tests pass.

- [ ] **Step 3: Run bounded manual smoke checks**

Start Reader and Editor, open a valid existing database in both, create an
empty database from Editor, confirm it opens in Editor and is rejected by
Reader, then close only the exact processes started for the check.

- [ ] **Step 4: Commit**

```powershell
git add README.md
git commit -m "docs: describe gamebook database selection"
```
