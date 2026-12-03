# C# and functional design review

Reviewed **e42c813** on 2026-11-18 using `csharp-code-review` and `functional-csharp-refactoring`. Production code was not modified. Four behavior/performance findings were reproduced; three additional findings concern functional design and repository conventions.

## Scope and baseline

The review covered configuration and dependencies across Common, Domain, Application, Infrastructure, UI, reader and editor, with deeper inspection of reducers, value semantics, authoring, character identity/references, persistence, asynchronous workflows, window replacement, logging and viewport history. This is a targeted cross-layer review, not an exhaustive audit of every source line. Generated migrations and third-party implementation code were excluded from detailed review.

The solution targets .NET 10 and C# 14 with nullable references enabled. Warnings are not errors. Versions are centrally managed. Existing custom `Result<T,TError>` and `Option<T>` reject null values; retain these abstractions. The reader reducer, validators, mention completion and reference projection already provide useful pure cores. Mutable Avalonia bindings, scoped resource ownership and local builders are appropriate at their respective boundaries.

## Correctness and performance findings

### R1 — High: character identity differs between the domain and SQLite

**Locations:** [CharacterName.cs:40](../../src/Gamebook.Domain/CharacterName.cs#L40), [CharacterEntityConfiguration.cs:20](../../src/Gamebook.Infrastructure/Persistence/Configuration/CharacterEntityConfiguration.cs#L20), [EfGamebookStore.cs:480](../../src/Gamebook.Infrastructure/Persistence/EfGamebookStore.cs#L480).

`CharacterName.Equals`, reference matching and palette lookup use `OrdinalIgnoreCase`. Database uniqueness and CRUD predicates use SQLite `NOCASE`, which does not equate the tested non-ASCII case pair. The discrepancy is documented in a comment but remains an inconsistent identity contract.

**Reproduction:** add two otherwise identical names ending in `É` and `é`, with different generated colours. Both inserts succeed, although the domain names compare equal. Palette lookup resolves both to the same colour. Renaming the first record rewrites both speaker references while leaving the second catalogue record present. The editor fake rejects the duplicate through domain equality, so fake-based tests conceal this difference; the existing database duplicate test uses ASCII `Ann`/`ANN`.

**Smallest correction:** enforce one identity policy consistently across uniqueness, lookup, update, rename and delete. A transactional comparison using domain equality can close the duplicate-admission gap, but CRUD lookup and existing ambiguous books also require handling. Plan a persisted canonical key or consistently registered Unicode comparison policy if database-level enforcement is required. Detect existing collisions before migration; do not silently merge records.

**Validation:** real SQLite tests for accented duplicate admission, case-equivalent lookup/update/delete, case-only rename and reference rewriting; run equivalent contract cases against the fake. Verify migration or validation behavior for an existing conflicting book.

**Basis:** correctness and value-semantics contract; not enforced by current analyzers.

### R2 — Medium: adding a character clears a newer draft name

**Locations:** [CharactersViewModel.cs:190](../../src/Gamebook.Editor/ViewModels/CharactersViewModel.cs#L190), [CharactersView.axaml:32](../../src/Gamebook.Editor/Views/CharactersView.axaml#L32).

`AddAsync` awaits persistence and then unconditionally assigns `NewName = string.Empty`. The Add button is disabled while busy, but its text box remains editable. A user can type the next character's name while the previous addition waits for SQLite; completing the first addition erases that newer input.

**Reproduction:** suspend `IGamebookStore.AddCharacter`, edit `NewName`, then release the addition. The save succeeds and the newer input becomes empty.

**Smallest correction:** clear only the submitted draft when its revision is still current, or disable the text box while the addition runs. A small pure function applying an addition result to a versioned draft makes the preservation rule explicit. Keep persistence at the boundary.

**Validation:** a deterministic completion-gate test preserving newer input, plus unchanged-input clearing, failure and cancellation cases. Use generated names and an explicit gate rather than timing delays.

**Basis:** asynchronous state correctness; not enforced by tooling.

### R3 — Medium: failed promotion leaves an already disposed active root

**Locations:** [SessionRootSwitchCoordinator.cs:49](../../src/Gamebook.Application/SessionRootSwitchCoordinator.cs#L49), [reader App.axaml.cs:92](../../src/Gamebook.Desktop/App.axaml.cs#L92), [editor App.axaml.cs:88](../../src/Gamebook.Editor/App.axaml.cs#L88).

The coordinator quiesces the old root before promoting the candidate. Both apps close the old window and await provider disposal during quiescence. If activation or `Window.Show()` then throws, cleanup disposes the candidate and leaves `ActiveRoot` pointing at the retired root. The preparation-failure tests preserve a usable old root, but that guarantee does not hold after retirement.

**Reproduction:** let quiescence dispose the old root and inject a promotion failure. The real coordinator retains the old root as active with both roots disposed. The application may have no usable main window after its error presentation completes.

**Smallest correction:** define the commit boundary and failure policy explicitly. Either establish a recoverable candidate before irreversible retirement or treat a failure after retirement as an explicit terminal/recovery state. Do not expose the disposed root as a usable fallback. Changing callback order requires checking both apps' close, ownership and shutdown behavior.

**Validation:** inject failures before preparation, during retirement, during promotion and during cleanup. Assert resource ownership and a usable active window or an explicit shutdown outcome. Existing tests cover candidate creation/preparation failure and successful retirement, not failed promotion after retirement.

**Basis:** resource ownership and recovery contract; not enforced by tooling. The probe injects the failure into the coordinator; a native `Show()` failure was not induced.

### R4 — Medium: viewport pruning repeatedly hashes complete reading paths

**Locations:** [ReaderViewportHistory.cs:28](../../src/Gamebook.Desktop/Services/ReaderViewportHistory.cs#L28), [ReadingFrame.cs:71](../../src/Gamebook.Domain/ReadingFrame.cs#L71), [ReaderViewportCoordinator.cs:74](../../src/Gamebook.Desktop/Services/ReaderViewportCoordinator.cs#L74).

Viewport history keys use structural `ReadingFrame` hashing. Each hash traverses the complete trail and selections; hashing an entry traverses its paragraphs and choices. `Prune` builds a hash set of all reachable frames, checks every retained key and builds another dictionary after each navigation. With successively longer paths, that repeatedly visits prefixes and produces quadratic work per prune. It runs synchronously in navigation completion.

**Measured evidence:** an isolated self-loop with one generated paragraph per visit produced median prune times of **80.08 ms / 233.84 ms / 944.77 ms** at **200 / 400 / 800** retained frames. Corresponding allocations were approximately **24 / 47 / 94 KiB** per prune. History construction was outside the measurement. These are five-run Debug medians on this machine, not Release performance guarantees.

**Smallest correction:** use reading-occurrence identity for the UI cache instead of repeatedly comparing complete domain values. An identity comparer is a candidate because back/forward stacks retain frame instances; verify that contract before adoption. Preserve domain value equality. Avoid reconstructing the cache when no reachable occurrence was removed. Assess persistent trail storage separately if retained-history memory becomes significant.

**Validation:** retain tests for converging paths, repeated visits, branch pruning, restart and back/forward restoration. Benchmark increasing history depths in Release, including UI completion and retained memory. Do not add fragile wall-clock assertions to unit tests.

**Basis:** measured performance concern and collection/value-semantics design; not enforced by tooling.

## Recommended functional refactoring

### R5 — Medium, optional: expected failures cross the UI boundary through exceptions and ambient metadata

**Locations:** [editor MainWindowViewModel.cs:140](../../src/Gamebook.Editor/ViewModels/MainWindowViewModel.cs#L140), [EntryEditorViewModel.cs:180](../../src/Gamebook.Editor/ViewModels/EntryEditorViewModel.cs#L180), [OperationFailureLogging.Logging.cs:7](../../src/Gamebook.UI/Operations/OperationFailureLogging.Logging.cs#L7).

Application services already return typed errors, but view models turn those into `InvalidOperationException`. A process-wide weak table then records a failure classification against that exception's identity so the operation runner can distinguish rejection from an unexpected error. This preserves current contracts and avoids duplicate Error events, but makes expected-failure flow depend on a side channel that is absent from method signatures. The table is weakly keyed; this finding does not assert a memory leak.

**Correction:** incrementally introduce typed-result workflow paths using the existing result/error types and handle presentation once at the UI boundary. Keep throwing adapters where compatibility requires them, then remove markers only when their callers have migrated. Preserve original user messages, cancellation semantics, event ownership and `X.Logging.cs` organization.

**Validation and impact:** characterize current rejection, unexpected exception, cancellation and dialog behavior first. Add contract tests for typed paths and legacy adapters. This changes API contracts if applied directly, so an adapter-based migration is preferable to a wholesale signature rewrite.

**Basis:** functional design judgment; a maintainability improvement rather than a reproduced behavior defect.

### R6 — Low: a domain projection reads a public mutable global

**Locations:** [Paragraph.cs:8](../../src/Gamebook.Domain/Paragraph.cs#L8), [ReadingFrame.cs:25](../../src/Gamebook.Domain/ReadingFrame.cs#L25).

`Paragraph.Empty` is a public assignable static field. `ReadingFrame.Story` reads it to insert separators, so another caller can change a frame's projection without changing that frame, or assign null and cause a failure. No production reassignment was found; the risk is the exposed contract.

**Correction:** expose the separator through a get-only static property backed by an immutable value. Existing in-repository readers need no call-site changes. Replacing a public field with a property is binary-incompatible for any external compiled consumers, if such consumers exist.

**Validation:** build and existing story/reducer tests are appropriate. Avoid a test which merely mirrors the property declaration.

**Basis:** immutability/API judgment, also reported by StyleCop `SA1401`.

### R7 — Low: a remaining behavior flag conflicts with the requested calling style

**Location:** [SpeakerTagParser.cs:54](../../src/Gamebook.Domain/SpeakerTagParser.cs#L54).

The private `SpeakerNames(string, bool distinct)` changes collection semantics through a Boolean flag. This is exactly the sort of policy flag the repository's contributor requested replacing. It is not a correctness defect.

**Correction:** extract one function enumerating speaker names, then call `Distinct` explicitly from the unique-name path. This avoids both the flag and an unnecessary enum. Use an enum when a policy genuinely must be passed between methods. Keep ordinary predicates and Boolean state properties.

**Validation:** existing count/name parser tests; no public signature change is needed.

**Basis:** explicit contributor convention and clarity; not enforced by analyzers.

## Pure core and side-effect boundaries

| Area | Keep pure | Keep at the boundary |
| --- | --- | --- |
| Reader | Reducer transitions, state/value semantics, viewport decisions | Entry loading, dispatch serialization, window and scroll changes |
| Authoring | Draft validation, reference parsing, rename transformations, versioned result-application rules | Persistence, dialogs, selection updates and notifications |
| Persistence | Mapping and a prospective validated rename plan over paragraph snapshots | Context creation, queries, transactions and writes |
| Diagnostics | Safe metadata transformations | Scopes, timers, logging providers and process handlers in logging partials |

Local `HashSet`/builder mutation inside validation is confined and does not make its public transformation impure. Do not replace every loop with LINQ or copy immutable collections repeatedly merely to appear functional. MVVM property setters and binding notifications should remain in UI adapters.

The rename transaction is a useful later extraction seam: query paragraph snapshots, compute a pure validated rewrite plan using existing parsers, then apply it within the transaction. Preserve rollback, paragraph-length validation and reference-count semantics. Measure additional allocations before adopting a batch plan for large books. Likewise, share reader/editor window ownership mechanics only after R3's lifecycle contract is explicit; both apps currently duplicate that behavior.

## Suggested correction sequence

1. Add characterization tests for R1–R3 and retain the history benchmark as non-gating evidence. Use real SQLite where identity/transaction behavior matters and AutoFixture/Bogus for ordinary inputs.
2. Align character identity and decide how existing collisions are reported or migrated.
3. Preserve the latest new-character draft when an earlier operation completes.
4. Define and implement the window-switch commit/failure contract in both applications.
5. Change viewport cache identity and remeasure time/allocations; avoid changing domain equality as a shortcut.
6. Migrate expected failure paths to typed results in small steps; optionally extract the pure rename plan.
7. Make the separator immutable, remove the private policy flag and apply the reported whitespace corrections.

## Verification and limits

- `dotnet build Gamebook.slnx --no-restore --verbosity quiet --disable-build-servers`: succeeded, **0 errors, 16 warnings**. Existing warnings include validator/test layout, file-picker nullability and the public paragraph field.
- `pwsh -NoProfile -File src/tests/Invoke-BoundedTests.ps1`: **594 passed**, no failures or skips; 512 MB per owned process and 180-second run limit. TRX directory: `gamebook-tests-a51ebce98c2245f699447430cf414b39` under the Windows temporary directory.
- `dotnet format whitespace Gamebook.slnx --verify-no-changes --no-restore --verbosity quiet`: **failed with seven whitespace errors** at `EntryEditorViewModel.cs:308`, `GamebookDatabaseValidator.cs:416–418`, and `StartEntryStoreTests.cs:135–136,226`. No formatting changes were applied.
- An isolated probe reproduced R1–R3 and measured R4 with a fresh SQLite database, generated test data and a 60-second/512 MB bound. Peak private memory was **32 MB**. [Structured evidence](2026-11-18-csharp-functional-evidence.json) is retained beside this report. Scratch source remains under `.superpowers/sdd/2026-11-18-csharp-functional-review/`, outside the solution.
- Toolchain: SDK `11.0.100-rc.3.26522.148`, targeting .NET 10/C# 14. The .NET 10 SDK is not installed. Release profiling, a new native UI pass, migration of an existing ambiguous book and actual native promotion failure were not performed.

No production fixes or commits were made as part of this review. Keep the logging partial convention, current functional core, central package management and established result/option ecosystem when implementing follow-up work.
