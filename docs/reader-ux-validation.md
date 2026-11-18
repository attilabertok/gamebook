# Reader UX Validation

## Automated execution

Windows, `net10.0` targets; checks completed on 2026-11-18 using the installed .NET 11 preview SDK and .NET 10 runtime. `dotnet build Gamebook.slnx --no-restore --verbosity quiet` succeeded. Recompilation exposes two existing CS8604 warnings in `DatabaseFilePickerTests`; no new attributable warning remains. The final incremental legacy-artifact build reported zero warnings/errors.

`pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1` passed **535 tests**: Domain 74, Application 60, Infrastructure 91, Desktop 310. Post-review TRX evidence is in `%TEMP%/gamebook-tests-d3537bb84318463a89b909122df23d16`. Baseline was 468 tests; the intermediate shared-component gate was 484.

The runner uses a 512 MB private-memory limit per owned process and a 180-second invocation budget. An unmatched filter was checked to fail with `No tests executed; check the target and filter.` Five process-ownership checks pass, including reused parent PIDs. A negative control restoring the old PID-only policy fails on that case.

`src/tests/Verify-LegacyProjectArtifacts.ps1` also passed under `tools/Invoke-BoundedCommand.ps1`: build succeeded with zero warnings/errors, all **535 tests passed**, and peak private memory was **113 MB per owned process**. It verifies that stale project-local generated source stays excluded from compilation.

| Area | Evidence |
| --- | --- |
| Dialogs and operations | Enter/Escape/close-X, ownerless/hidden owner, background cancellation, closure before disposal, callback order and unrelated exceptions |
| Story rendering | Per-character RGB, surrounding prose, case-insensitive Unicode/multiword names, escapes, unknown names, failure fallback, callback once, book-local snapshots |
| Commands and startup | Actual input routing, truthful identity, one availability authority, restart cancellation, candidate failure propagation, one initialization/start write, rollback |
| Layout and viewport | Twenty long choices, Tab traversal, light/dark at 960×640, 640×480 and 320×240; retained user size; passage beginning; cycle/convergence identity; history pruning; manual-input/shutdown guards |
| Start selection | Search, no matches, long identities, hidden selection, configured/missing start, empty book, Enter/Escape and cancellation without writes |
| Feedback and recovery | Readable narrative during work, duplicate-action prevention, retained versus absent/changed path, late shutdown results and readable automation text |
| Editor compatibility | Full suite includes draft/save, creation context, search/history, mentions/rename, character references, pending colours, validation, preview/playtest and session switching |

## Native Windows evidence

The bounded UI Automation probe uses fresh app-output copies and generated SQLite books from `tools/Gamebook.UxFixtures`. It excludes original `data/` directories, never opens a user's book, leaves OS theme/scaling and clipboard unchanged, and closes its own processes. See [fixture/probe commands](../tools/Gamebook.UxFixtures/README.md).

The complete native probe passed in approximately 94 seconds, with peak private memory **199 MB per owned process**. Actual **96 DPI (100%)**, system dark appearance and working area 2560×1002 were recorded. Requested reader sizes 960×640 and 640×480 produced client captures 944×601 and 624×441. See the portable [native report and screenshots](superpowers/validation/2026-11-18-reader-ux/evidence.json).

Verified journeys: searchable startup; all twenty choices by scrolling; visible beginning of a new passage; Back/Forward and a cycle; restart confirm/cancel; ending feedback; Open cancellation and invalid-book rejection retaining history; replacement with a same-name/different-palette book; a small reader window; editor search and saved-entry loading; unsaved-draft cancellation and save; preview/playtest colours; mention-to-character navigation; character-delete cancellation; editor colour save followed by reader restart; and truthful missing-target recovery. Screenshots confirm exact saved RGB independently for a speaker and two mentions, including the refreshed mention colour.

Probe corrections were confined to tools: owned-modal discovery, asynchronous readiness/typed-input matching, shorter copy paths, and a missing-target fixture using the actual one-based choice ordinal. Fixture generation now requires exactly one changed row so a no-op corruption cannot masquerade as failure-path evidence.

## Review and boundaries

A fresh read-only whole-change review found no production defect and one important watchdog identity gap. The shared ownership predicate now checks the live parent's recorded start time before adopting a child; both runners use it. Its checks and the full suite passed after the fix. Shared dependency boundaries were rechecked: applications reference `Gamebook.UI`, which references only Domain/Common and framework packages. No schema, reducer, start-persistence or runtime database-location change belongs to this work.

The approved scope, baseline patches, review rulings and execution evidence remain in `.superpowers/sdd/2026-11-17-reader-ux-implementation/`. Work remains uncommitted on `feature/editor-ux`, preserving the preexisting dirty checkout and `AGENTS.md`.

## Acceptance still required

Human release checks remain for actual screen-reader speech/announcements, IME/clipboard interactions, representative-reader usability and native higher DPI/light theme. Headless themes and automation metadata do not certify these. Native close-during-delayed-load and the complete keyboard-only/editor acceptance checklist also remain unperformed; their cancellation, focus and editor behavior contracts have automated regression coverage.

Character-detail links in the reader, bookmarks, durable progress, live cross-app colour synchronization and session-only start selection remain deferred product decisions.
