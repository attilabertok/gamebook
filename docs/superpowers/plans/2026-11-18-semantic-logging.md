# Semantic Logging Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans; implement inline and request one fresh review at the end.

**Goal:** Make reader/editor failures and meaningful operations diagnosable through safe, structured local Seq events without changing application behavior.
**Architecture:** Retain Microsoft.Extensions.Logging and source-generated events. Share provider policy through Infrastructure; Common stays dependency-free, and Domain/Application gain no logging dependencies. Business files call named logging methods; templates, event IDs, logger state, scopes, context preparation and constants live in `X.Logging.cs` partials. Dedicated logging components also use `.Logging.cs` filenames.
**Spec:** User requested the semantic-logging skill, confirmed local Seq, and explicitly required the partial-file convention.
**Tech stack:** .NET 10, existing Serilog/Seq and Microsoft logging packages, xUnit v3, AutoFixture/Bogus.

## Constraints

- Preserve functional state transitions, dialogs, result/exception behavior and cancellation.
- Keep Seq at `http://localhost:5341`; distinguish application, version, process session and book context.
- Use identifiers/fingerprints, counts and classifications; exclude authored text, character names, paths, connection strings, arbitrary values and exception payloads from emitted logs.
- Keep property/busy diagnostics at Trace, routine operations at Information, expected rejections at Warning, handled unexpected failures at Error and terminal failures at Critical.
- No network-dependent tests or real user databases. Use bounded test tooling (512 MB/process, 180 seconds).
- Work on `feat/semantic-logging`; leave changes uncommitted unless requested.

## Tasks

Each task follows a failing behavior regression, implementation and passing focused verification.

- [x] 1. Establish recording logger/sink tests. Move UI diagnostics into logging partials; prevent raw-value formatting and reduce event volume.
- [x] 2. Share Seq provider policy, safe exception output and application lifetime logging. Wire both apps and book context; eliminate duplicate terminal exception reports.
- [x] 3. Log UI operation outcomes and correlations; retain cancellation and failure-presentation behavior. Move existing reader logs to partials and replace payloads with safe metadata.
- [x] 4. Add editor save/rejection/character failure events and persistence failure/migration events where errors currently become silent results. Keep translation behavior intact.
- [x] 5. Cover startup/shutdown and database-switch handling gaps; enforce the logging-file convention and document the reviewed event catalog, purpose, levels, properties, risk and verification.
- [x] 6. Run analyzers/build and relevant/full bounded suites, review changes independently and address material findings.

Verification: final build succeeded; 594 bounded tests and 16 native smoke checks passed. See [the logging review](../../semantic-logging-review.md) for results, event ownership and limits.

## Review focus

Check sensitive nested exception messages/Data, ambient scope cleanup after cancellation and concurrent operations, duplicate exception ownership, optional logger compatibility with existing constructors/fixtures, local Seq absence, and truthful success events emitted only after completion.
