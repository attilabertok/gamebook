# Recently Opened Books Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give the reader and editor a File menu with a five-book recent list and start the Open dialog in the folder of the last successfully opened book when supported.

**Architecture:** Extend the existing database-selection preference infrastructure to persist separate per-user MRU lists for reader and editor, independently of any book. Both apps route recent-item selection through their normal validated book-opening and session-switch workflows, and only record a path after successful activation. The existing Avalonia file picker receives its own app's suggested starting folder through `SuggestedStartLocation`, with a safe fallback when unavailable.

**Tech Stack:** .NET 10, Avalonia 12, SQLite, Microsoft.Extensions.DependencyInjection, xUnit v3, FluentAssertions, Avalonia.Headless.

---

## Design and assumptions

- **Independent histories:** Reader and editor each use their own per-user list, most recently successful activation first, capped at five distinct absolute paths per app. Opening a book in one app must not add, reorder or evict an entry in the other app. Each list survives app restarts and database switches; neither is stored inside a book.
- **Successful opens only:** Promote a path after candidate preparation, validation and successful session promotion. Include an explicitly created book after its activation succeeds. Picker cancellation, declined editor draft confirmation, failed preview/validation/migration, cancellation or failed session switching must not add or reorder entries. Merely launching the app with its default database does not add an MRU entry. Selecting the already active book is a no-op and must not discard the editor draft or reorder history.
- **Identity:** Normalize to full absolute paths and deduplicate with the platform's path comparer (case-insensitive on Windows, case-sensitive where appropriate). Do not require resolving symbolic links or case-normalizing stored display paths. Keep the latest successful path's display casing.
- **UI:** Reader gains a menu bar containing **File → Open book…** and **File → Recent books → [up to five items]**; remove the existing reader Open toolbar button. Editor already has a File menu with Open/New; add the same Recent submenu there, retaining New and other existing menu items. Preserve Ctrl+O and the existing action availability, busy, cancellation and accessibility behavior. Show a disabled “No recent books” item when empty. Use a recognizable file name plus its full path or tooltip to distinguish duplicate names, with readable keyboard/accessibility labels.
- **Unavailable files:** Do not silently drop recent items: selecting a missing, moved, unreadable, invalid or newer book reports the existing actionable opening error, keeps the active session and leaves the list unchanged. No confirmation or automatic removal is added in this slice.
- **Open dialog folder:** Use the parent directory of the newest successful path in the current app's own list as a *suggested* starting location, not the database filename. Resolve it through the storage provider; when there is no history, the folder is missing/inaccessible, resolution fails, or the native picker ignores the suggestion, fall back to the provider's default and still open the dialog. Do not change the New/Save dialog. Avalonia documents `FilePickerOpenOptions.SuggestedStartLocation` and `TryGetFolderFromPathAsync`: https://docs.avaloniaui.net/docs/services/storage/file-picker-options.
- **Failure/privacy:** Preference read/write failures must not break opening a valid book. Keep the successfully opened book active, report/log a concise preference warning where appropriate, and do not claim persistence succeeded. Paths are local personal data: do not log full paths or preference-file contents. The MRU is a convenience, not authorization or a guarantee the file is unchanged.
- **Concurrency:** Multiple instances of the same app share its preference file. Updates must lock around the entire read-modify-write, re-read inside that lock, and write atomically. Refresh the submenu from storage when it opens (or another tested equivalent) so changes by a second instance of the same app become visible. Concurrent reader and editor updates must not affect each other's lists. Handle lock timeout gracefully without overwriting another instance's changes.
- **Existing preference:** `src\\Gamebook.Infrastructure\\Persistence\\DatabaseSelectionPreferenceStore.cs` and `IDatabaseSelectionPreferenceStore` currently store one path in `%LocalAppData%\\Gamebook\\database-selection.v1.json`, using a per-user mutex, strict JSON parsing and atomic replace. No production reader/editor call sites currently use this interface. Preserve the existing v1 reader/writer contract and file. Since that single path does not identify which app opened it, do not import it into either independent list; both histories start empty until their respective app opens a book successfully.
- **Dependencies:** Coordinate with `docs\\superpowers\\plans\\2026-11-18-automatic-book-schema-upgrades.md` and `2026-11-18-gamebook-metadata-and-preview.md`. Recent selection must use the same eventual preview, backup/upgrade and validation flow as regular Open, not bypass it. Guard incomplete behavior using the feature-flag policy if that plan is implemented first.

**Approaches:** Two app-specific versioned JSON preference files using the existing lock/atomic-write machinery are recommended. A shared file with two independently updated lists is viable but adds cross-app contention and more complicated updates. Storing MRU data inside each book cannot work before choosing a book and would modify user content just to remember a path.

## Chunk 1: Preference model and persistence

### Task 1: Characterize existing opening and preference code

**Read:** `src\\Gamebook.Infrastructure\\Persistence\\DatabaseSelectionPreferenceStore.cs`, `IDatabaseSelectionPreferenceStore.cs`, its `IDatabaseSelectionPreferenceStore*` abstractions and tests; `src\\Gamebook.Desktop\\ReaderDatabaseSelectionWorkflow.cs`, `Services\\ReaderBookActions.cs`, `DesktopComposition.cs`; `src\\Gamebook.Editor\\EditorDatabaseSelectionWorkflow.cs`, `EditorComposition.cs`; `src\\Gamebook.Application\\SessionRootSwitchCoordinator.cs`; both `App.axaml.cs` files.

- [x] Trace regular Open, New, candidate preparation/promotion, unsaved-draft confirmation, error handling and disposal in both apps. Locate the exact point after successful promotion and how multiple windows/providers share state. Establish whether selecting the active path is currently a no-op before deciding where to add the guard.
- [x] Run baseline tests, checking selectors match tests:

```powershell
dotnet test src\\tests\\Gamebook.Infrastructure.Tests --filter "FullyQualifiedName~DatabaseSelectionPreferenceStoreTests" --nologo
dotnet test src\\tests\\Gamebook.Desktop.Tests --filter "FullyQualifiedName~DatabaseSelectionWorkflowTests|FullyQualifiedName~ReaderCommandTests|FullyQualifiedName~EditorCommandTests" --nologo
```

Record failures and SDK version; do not fix unrelated failures.

### Task 2: Persist independent atomic MRU lists

**Create:** `src\\Gamebook.Infrastructure\\Persistence\\IRecentBookStore.cs`, `RecentBookStore.cs`, unless extending the existing type is demonstrably simpler without breaking its contract.
**Test:** `src\\tests\\Gamebook.Infrastructure.Tests\\Persistence\\RecentBookStoreTests.cs`; preserve `DatabaseSelectionPreferenceStoreTests.cs`.

- [x] Write failing tests using the existing preference path, filesystem and lock test seams: empty list, adding six paths retains the newest five, duplicate promotion, Windows case-insensitive normalization and relative/malformed path rejection, deterministic ordering, reload across store instances, valid v1 preference preservation without import and corrupt/unknown-version handling without deleting the v1 file. Verify distinct reader and editor histories and independent five-item caps.
- [x] Add failure/concurrency tests for atomic-write failures, lock timeout, malformed preference data, and two instances of the same app recording different paths concurrently. Assert each successful update re-reads under the appropriate lock and no successful entry is lost. Concurrent writes by reader and editor must leave the other app's history unchanged. Verify a valid existing preference is not overwritten by an unreadable or unsupported future format.
- [x] Run `dotnet test src\\tests\\Gamebook.Infrastructure.Tests --filter "FullyQualifiedName~RecentBookStoreTests" --nologo`; confirm the new behavior is absent.
- [x] Implement a small versioned per-user MRU store with explicit reader/editor scope and distinct files, reusing the existing mutex, safe validation and atomic-replacement patterns. Never overwrite an unreadable, corrupt or newer-format history with an empty list. Keep the legacy v1 file intact and do not import its unscoped path. Validate and normalize paths without opening the database or creating files. Use `OrdinalIgnoreCase` on Windows and `Ordinal` on case-sensitive platforms; document that this does not detect aliases/symlinks.
- [x] Run the new and existing preference tests together. Preserve previous `Load`/`Save` behavior and tests unless the old interface was intentionally migrated with an explicit compatibility strategy.

## Chunk 2: Picker and opening workflows

### Task 3: Suggest the most recent folder

**Modify:** `src\\Gamebook.UI\\IDatabaseFilePicker.cs`, `src\\Gamebook.UI\\AvaloniaDatabaseFilePicker.cs` and their direct call sites/fakes.
**Test:** `src\\tests\\Gamebook.Desktop.Tests\\DatabaseFilePickerTests.cs`.

- [x] Write failing tests capturing `FilePickerOpenOptions`: the latest book path for the current app resolves its parent to an `IStorageFolder` and supplies it as `SuggestedStartLocation`; distinct reader/editor histories suggest their respective folders. Empty history, no parent, missing/inaccessible folder or resolution failure falls back to null and still calls Open; cancellation and non-local results retain existing behavior. Verify New/Save options are unchanged.
- [x] Extend the existing Open picker API with an optional suggested *directory* or another explicit input; keep path-to-folder resolution at the UI boundary. Use `TryGetFolderFromPathAsync` (or its supported Avalonia 12 equivalent), handle expected resolution failures, preserve cancellation and avoid passing a file as a folder.
- [x] Run `dotnet test src\\tests\\Gamebook.Desktop.Tests --filter "FullyQualifiedName~DatabaseFilePickerTests" --nologo`; confirm tests pass. Document the suggestion is platform-controlled, not guaranteed.

### Task 4: Share the validated open path

**Modify:** `src\\Gamebook.Desktop\\ReaderDatabaseSelectionWorkflow.cs`, `src\\Gamebook.Editor\\EditorDatabaseSelectionWorkflow.cs`, their composition/activation call sites, and DI registration.
**Test:** `src\\tests\\Gamebook.Desktop.Tests\\DatabaseSelectionWorkflowTests.cs` plus existing editor draft/session-switch tests.

- [x] Write failing tests for each app: picker Open and recent-item selection go through the same candidate validation/prepare/activation path; success records and promotes exactly once *after* successful promotion; failed/cancelled activation, declined unsaved changes and picker cancel leave the list untouched. Test opening the already active path with an unsaved editor draft. Check that the normal file-open path obtains the last directory from the MRU store.
- [x] Test preference read/write failures separately: a valid book can still open, the active session remains usable, the warning does not expose a path, and no false claim is made that the recent list was saved. Test selecting missing/invalid entries reports an error without removing them or replacing the current session.
- [x] Refactor the workflows minimally so picker selection and recent selection feed one path-based open operation, retaining the existing UI guards, draft confirmation, candidate cleanup and error handling. Write the MRU only after the actual session-switch coordinator reports success; do not assume completion of validation or construction means activation succeeded.
- [x] Ensure a replacement provider/window gets current history and that the storage store remains available through the switch. Define clear ownership/disposal for any shared service. Coordinate with the planned metadata preview and upgrade service so both entry points execute exactly the same validation and backup path.
- [x] Run the workflow, editor unsaved-work, reader action and session-switch test classes; include real SQLite integration cases, not only mocked callbacks.

## Chunk 3: Reader and editor menus

### Task 5: Present the File and Recent books menus

**Modify:** `src\\Gamebook.Desktop\\MainWindow.axaml`, `MainWindow.axaml.cs`, relevant reader commands/actions; `src\\Gamebook.Editor\\MainWindow.axaml`, `MainWindow.axaml.cs`, relevant editor view models/actions. Add a shared recent-menu view model under `src\\Gamebook.UI\\` only if it avoids genuine duplication and follows the shared `ViewModelBase<T>` convention.
**Test:** appropriate existing Avalonia.Headless tests in `src\\tests\\Gamebook.Desktop.Tests\\` and `Editor\\`.

- [x] Add failing headless tests verifying reader File/Open and Recent submenu, editor's existing File/Open/New plus Recent, up to five correctly ordered items and disabled empty state. Assert the reader's previous Open toolbar button is gone, its Ctrl+O shortcut still executes the same guarded command, and existing toolbar/menu behavior remains.
- [x] Test menu item labels/accessibility for identical filenames in different folders, busy-state disabling, and refreshing when another instance of the same app updates the list. Confirm a different app's update does not affect it. Selecting a recent item must call the same guarded path operation as Task 4; no navigation/keyboard route may bypass it.
- [x] Implement the menus and minimal bindings, maintaining existing automation names, accelerators, focus/keyboard navigation and session lifetime rules. Avoid stale callbacks into a disposed window after a book switch.
- [x] Run the targeted headless tests, `ReaderCommandTests` and `EditorCommandTests`. Manually check keyboard and menu layout in both apps when a graphical session is available; record if unavailable.

## Chunk 4: Documentation and verification

### Task 6: Document and verify

- [x] Update `README.md` to describe the independent five-book File → Recent books lists, their per-user local storage, missing-file behavior, and the best-effort per-app starting-folder suggestion. Do not promise that the last book opens automatically.
- [x] Run:

```powershell
dotnet build Gamebook.slnx --nologo
dotnet test Gamebook.slnx --nologo
```

Confirm all tests pass, report SDK and pre-existing warnings, and do not claim .NET 10 SDK validation if only a preview SDK is available.
- [x] Manually open more than five books in each app, verify their histories and starting folders remain independent, restart, use Ctrl+O and recent items, and check a missing path and an unsaved editor draft. Record actual results or state that manual UI checks were unavailable.
- [x] Review the final diff and commit the verified feature in focused units, preserving unrelated changes in the checkout.

## Verification record

- On Windows, all 71 baseline preference, command and database-selection tests passed before implementation. The solution targets `net10.0` and the installed SDK was `11.0.100-rc.3.26522.148`.
- The picker and recent menu feed the same path validation, backup and upgrade workflow. Both apps record history only after the session switch coordinator completes the window replacement. An active-file selection returns before the editor's draft prompt. [Workflow regression tests](../../../src/tests/Gamebook.Desktop.Tests.Acceptance/BookSelection/DatabaseSelectionWorkflowTests.Recent.cs)
- Each app uses a separate versioned file and mutex. The 40 new and legacy preference cases cover ordering, concurrent writes, failed replacement, lock timeout, malformed data and compatibility with the existing selection preference. [Persistence tests](../../../src/tests/Gamebook.Infrastructure.Tests/Persistence/RecentBookStoreTests.cs)
- The native picker receives a suggested folder. A failed or independently cancelled folder lookup falls back to default, while cancellation of the Open operation stops the picker. [Picker tests](../../../src/tests/Gamebook.Desktop.Tests.Component/BookSelection/DatabaseFilePickerTests.cs)
- `dotnet build Gamebook.slnx --nologo --verbosity quiet` succeeded. The final build reported six existing StyleCop warnings in `GamebookDatabaseValidatorTests.cs`. The bounded Debug run passed all **762 tests** (465 desktop, 163 infrastructure, 74 domain and 60 application), with zero skipped. The runner enforced 512 MB per owned process and a 300-second timeout.
- Native Windows UI automation launched copies of both applications with isolated preferences and scratch books. Ctrl+O opened six books from six folders in each app. Both lists retained books six through two in order, and the native Open dialog showed the folder used on the previous successful open. The editor sequence preserved the reader preference file byte for byte.
- After restart, both apps displayed the same five entries with full paths available to accessibility tools. Reopening a recent item promoted it. Selecting a moved file showed the opening error and preserved the active window and list. [Reader menu](../validation/2026-11-26-recently-opened-books/reader-recent-menu.png) · [Editor menu](../validation/2026-11-26-recently-opened-books/editor-recent-menu.png)
- In the native editor, cancelling the unsaved-changes prompt preserved the draft text and history order. **File → New book…** created and activated a seventh SQLite book after discard confirmation. It appeared exactly once at the top, and the reader history remained unchanged.
