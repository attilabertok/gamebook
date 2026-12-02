# Semantic logging review

Both applications use local Seq at `http://localhost:5341`. Shared provider policy and process lifetime handling live in `Gamebook.Infrastructure/Logging`; `Common` supplies only BCL-based identifier hashing. Domain and Application have no logging dependencies.

## Contributor convention

When a port's inputs and result provide all the diagnostic data, register a logging decorator in DI. For diagnostics tied to an internal state transition in `X.cs`, put the logger, events, timers, context preparation and failure classifications in `X.Logging.cs`. Call a named helper at the transition. Dedicated logging components also use `.Logging.cs` filenames.

Use source-generated `LoggerMessage` methods with constant English templates and named properties. Pass the original exception to the logging API. Keep expected `Result` failures and existing UI messages unchanged; the logging partial may mark a translated exception as expected without changing its type, message or identity.

Register each new event's exact ID/template pair in `DiagnosticEventCatalog.Logging.cs`. The Seq sink requires a Gamebook logger category and a catalog match, including for process events. A regression test discovers declared `LoggerMessage` methods and passes each one through the sink.

## Review and corrections

| Location | Finding and consequence | Correction and validation |
| --- | --- | --- |
| `ViewModelBase`, busy capabilities | Property diagnostics and value formatting produced noise and could expose authored text. | Trace events contain property names and busy counts; raw values and formatters are excluded. Tests cover disabled formatters and payload omission. |
| App programs and composition roots | The editor had no provider; startup and cleanup failures were difficult to diagnose. | Both apps share Seq policy and lifetime handling. Log service initialization at Debug, startup failures at Error, process termination at Critical. Detach the global handler and flush before rethrowing a terminal failure. |
| `UiOperationRunner` | Handled exceptions disappeared behind dialogs; normal callback return did not establish business success. | Error event `UI operation {OperationName} failed` includes the exception and correlation scope. Callback return and cooperative cancellation are Debug. Expected rejections are Warning. Cancellation-race tests retain unrelated exceptions while preserving cancellation behavior. |
| Reader actions and view models | Choice objects exposed content; initialization diagnostics duplicated low-value events. | Log fingerprinted entry keys, action kind and outcome. Publish reading-start/restart events after state changes. Cancellation and palette fallback retain their original behavior. |
| Entry editor and character commands | Save rejections and handled character failures lacked useful events. | Information events describe completed saves/deletions with identifiers and counts. Warning events classify typed rejections; unexpected character failures are Error. No names or prose are emitted. |
| EF adapters and database creation | Database exceptions became message-only failures, losing diagnostic cause and operation. | The translating adapter logs the exception once at Error, with operation and SQLite error code. Higher-level translations are classified rejections instead of another Error. Migration and successful creation events are Information. Result behavior is unchanged. |
| Seq output boundary | Exception messages, arbitrary properties, nested payloads and formatted scopes can disclose content or configuration. | Project approved scalar metadata; redact other properties and structures. Preserve application event templates and replace unrecognized templates with a generic diagnostic message. Tests exercise nested secrets, real Microsoft logging scopes and a generated application event through the sink. |

## Event catalog

| IDs | Purpose and default volume |
| --- | --- |
| 1001–1012 | Window readiness, book activation, startup and cleanup; once per lifecycle transition. |
| 1020–1024 | Process start, orderly shutdown, terminal failure, unobserved task failure and unhandled exception. |
| 2001–2004 | Callback diagnostics, cancellation, expected rejection and unexpected failure; scoped per guarded operation. Callback return is Debug. |
| 3001–3011 | Reader start/restart, choice diagnostics, palette fallback, rollback failure and action outcome; per action or failure. Choice diagnostics are Debug. |
| 4001–4011 | Completed entry save/delete, editor rejection and character failure; per command. |
| 5001–5021 | Migration timing, persistence failure and database creation; per migration, failure or creation. |
| 5030–5033 | Book upgrade outcome and stage. |
| 5060–5061 | Failure to read or save recent books. |
| 6001–6011 | Property and busy-state diagnostics; potentially frequent, Trace only. |
| 6020 | Invalid feature flag setting at startup. |

Events identify `Application`, `ApplicationVersion` and process `SessionId`. Book-scoped providers add `BookId`; operation scopes add `OperationId` and `OperationName`. Book paths and entry IDs become deterministic truncated SHA-256 fingerprints. They are diagnostic pseudonyms, not anonymous identifiers or durable business IDs.

Exception snapshots retain exception types, stack frames and inner causes. Original messages, `Data` and source file paths are omitted. Unknown properties, complex values and rendered scope text are redacted. Unrecognized templates also lose operation-specific metadata, even if they reuse an approved event ID or property name. The metadata allowlist assumes approved fields contain the reviewed classifications, counts and identifiers: adding a new event requires reviewing its values and any new approved property. EF SQL diagnostics are suppressed to avoid query payloads and duplicate adapter failures.

## Local diagnostics

The default level is Information. Set `$env:GAMEBOOK_LOG_LEVEL = 'Debug'` before launch for operation timing, or `'Verbose'` for Microsoft Trace events. Invalid values fall back to Information. Microsoft/System categories start at Warning; EF Core diagnostics remain restricted. Remove the variable to restore defaults.

Seq transport diagnostics use a fixed safe debug message. No Seq availability check gates application startup. Shutdown flushes the buffered sink; this configuration has no durable offline buffer. Seq retention is managed separately. These events support troubleshooting and basic operation timing; they are not a durable audit trail.

## Verification

Run `dotnet build Gamebook.slnx --no-restore --disable-build-servers`, then `pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1`. The runner limits each owned process to 512 MB and the run to 180 seconds. Focused tests live in `src/tests/Gamebook.Desktop.Tests.Component/Logging` and use AutoFixture/Bogus with recording loggers and sinks; no network service is required.

Verified on 2026-11-18:

- Solution build succeeded with zero errors and no new analyzer warnings. Existing validator/style and file-picker nullable warnings remain.
- Full bounded suite: **594 passed** (74 Domain, 60 Application, 91 Infrastructure, 369 Desktop), including 19 new logging regressions. Results: `gamebook-tests-577ed8260e6842749dc9b61140f006d3` under the Windows temporary directory.
- After moving the reader's designer logger setup into `MainWindow.Logging.cs`, the solution build and all **369 desktop tests** passed again (`gamebook-tests-b596fc95580845ea96b8f4cd06dfc94b`).
- Native reader/editor probe: **16 checks passed**, including navigation, open cancellation/rejection, editor draft protection/save, previews, character colours and missing-target recovery. Only generated books were used. Peak private memory was 209 MB per owned process. Local screenshots and JSON remain under `.tmp/logging-native-1/`; copied application binaries were removed.
- Static scan found no logging definitions, logger state, templates, scopes or provider setup outside production `*.Logging.cs` files. `AGENTS.md`, Common's project dependencies and the Domain/Application projects are unchanged.
- Independent code review findings were addressed, including cancellation races, truthful callback events, duplicate exception ownership, exact event-template validation and fatal flush ordering.

Validation used SDK `11.0.100-rc.3.26522.148` targeting .NET 10 because the .NET 10 SDK is not installed on this machine. The tests validate event construction and sanitization without Seq; server ingestion, retention and a real terminating-process crash were not exercised.

## GBT-002 implementation

Both launchers create one `ApplicationLogHost` per process. It owns the Serilog provider and flushes it on shutdown, including when startup throws. Closing a book disposes its service provider while the process and its Seq sink continue running. Code that constructs a child component uses `ILoggerFactory` to give that component its own category.

| Boundary | How to use and interpret its events |
| --- | --- |
| Editor entry writes | The editor registers `LoggingEntryWriter` for `IEntryWriter`. Events 4001–4003 retain their IDs and templates. Update Seq filters on their old view-model category to `Gamebook.Editor.Services.LoggingEntryWriter`. Saves and deletes report durable outcomes. |
| EF storage | Both composition roots register wrappers around the EF queries and writes. The wrapper translating a provider exception emits one error with its original cause and returns the existing typed failure. Expected unique-key conflicts and cancellation keep their existing behavior. |
| Operation scopes | Named helpers build property dictionaries for guarded UI callbacks, reader actions and the database initializer. Nested UI work shares the caller's trace. Each initializer call emits its start and completion with the same operation ID. |
| Payloads and enrichment | Serilog adds application, session and book context. The sink projects the numeric event ID from its structured value and sanitizes exceptions before transport. Entry text, character objects and book paths stay out of Seq. Current outcome events need only scalar fields. |

Lifecycle, cancellation and UI state diagnostics stay in the owning class's `.Logging.cs` partial so they can observe the actual transition. The domain and application layers remain independent of the logging provider.

For manual construction, both `UiOperationGuard` constructors accept an optional `ILoggerFactory`. The optional third argument of `EntryEditorViewModel` is now an `IEntryWriter`. Its two-argument form uses the supplied authoring service. Editor DI supplies the logging decorator.

### Verification on 2026-11-30

- Built `Gamebook.slnx` for .NET 10 with SDK `11.0.100`. The logging regressions cover typed categories, nested scopes, exception identity, one error per storage failure, payload redaction and disposal of the process sink.
- Ran `./src/tests/Invoke-BoundedTests.ps1 -Target Gamebook.slnx -TimeoutSeconds 420` with the 512 MB per-process limit. All **802 tests passed** (74 Domain, 61 Application, 168 Infrastructure, 499 Desktop). The existing Windows preference mutex test timed out on an earlier run and passed on the full rerun. TRX files are in `gamebook-tests-46d79595f7cd42c09f96c7567b665daf` under the Windows temporary directory.
- Launched the native reader and editor against separate, freshly created books. Both reached their main windows and exited with code 0. The reader also opened and dismissed its starting-entry picker.
- The local Seq API responded on port 5341. Its event query required authentication, so live ingestion remains unverified. To check the smoke runs in Seq, select 10:06–10:08 UTC on the verification date and filter on `EventId.Id = 1020 or EventId.Id = 1001 or EventId.Id = 1021`. Each app should show start, window ready and shutdown under one session ID.
