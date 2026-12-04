# Parameter review

This audit covers production and test declarations in the twelve projects in `Gamebook.slnx` at `9024f23` on 2026-11-27. It includes `Common/`, which the solution references outside `src/`. Source edits belong to the follow-up slices. [Task](../tasks/GBT-001.md) · [Approved design](../superpowers/specs/2026-11-26-parameter-review-design.md) · [Audit plan](../superpowers/plans/2026-11-26-parameter-review.md)

## Coverage and conventions

The [source manifest](2026-11-26-parameter-review-source-manifest.txt) contains 532 paths. Two independent enumerations produced identical sorted paths. The four EF migration designer files and the model snapshot carry generated metadata. Migration bodies remain in scope. The file selection also excludes compiler output and generated `*.g.cs` files.

```powershell
$exclude = @('-g','!**/bin/**','-g','!**/obj/**','-g','!**/*.g.cs','-g','!**/*.Designer.cs','-g','!**/GamebookDbContextModelSnapshot.cs')
rg --files src Common -g '*.cs' @exclude | ForEach-Object { $_.Replace('\','/') } | Sort-Object -CaseSensitive
```

Review signatures with four or more parameters for a cohesive concept at their callers. Look for recurring groups even in shorter signatures. Put defaulted parameters last. The cancellation convention is `CancellationToken cancellationToken = default`. A typed logger constructor parameter uses `ILogger<T>? logger = null` and a `NullLogger<T>.Instance` fallback, directly or through an existing helper. Use named choices for behavioral switches. Record framework contracts, Boolean data, logging payloads and test expectations separately so the reason for keeping a signature remains visible.

## Results

The compiler bound 1,676 parameterized declarations across the 532 files with zero semantic errors. The inventory classifies 605 declaration sites in 218 files. Of these, 274 received a structural decision and 398 received a cancellation decision, with 67 receiving both. The 127 signatures with four or more parameters include EF schema descriptors, framework converters and test theories alongside refactoring candidates. Each row has its own rationale. [Classified inventory](2026-11-26-parameter-review-inventory.tsv) · [Per-file coverage](2026-11-26-parameter-review-coverage.tsv)

Read a `PAR` row at its baseline revision. It gives the signature, source range, direct C# references, matching contracts, implementations, other partial declarations and a test filter. The cancellation and structural decisions can differ for the same method. Follow the interface row to see callers typed against the interface and implementation rows to see concrete callers. Repository searches also covered composition, XAML, reflection-based test setup and framework callbacks in the layer reviews. External consumers and runtime-selected calls cannot be enumerated from C# bindings alone.

The coverage table counts parameterized declarations of each kind in every file. Zero means the compiler found none of that kind. A candidate file lists its finding IDs. Discovery also checked default ordering, adjacent repeated primitive or identity arguments, and all-primitive groups of three or more. No custom parameterized delegate declarations appeared. Built-in predicate delegates carry Boolean results. The retained compiler data records their owning signatures.

### Effort and risk

Each inventory row names an effort and risk profile below. Estimates apply to a change submitted with its callers. Multiple rows on the same contract share the migration cost. The layer review identifies complications specific to a slice.

| Profile | Size | Investigation and implementation | Caller migration and tests | Risk and remaining uncertainty |
| --- | --- | --- | --- | --- |
| retain | None | Decision recorded with the reason to retain the signature. | Reassess with the next caller or framework contract change. | No current change to release. |
| local edit | S | Inspect the forwarding body and add the trailing default. | Check named calls and run the owning test filter. | Low. An explicitly supplied token still needs to propagate. |
| call surface | S–M | Check overloads, optional arguments, source-facing names and delegate conversions. | Build direct callers and exercise omitted and explicit values. | Medium. External named or positional calls may need migration. |
| abstraction | M | Identify who owns the grouped values and when they become valid. Implement the smallest conversion at that boundary. | Update producers and consumers together. Exercise invalid, empty and normal cases. | Medium. Draft inputs, persisted identities and UI projections have different invariants. |
| coordinated contract | M–L | Check the interface or override, concrete implementations and compatibility policy. | Migrate all in-solution implementations, doubles and callers in one build. Test calls through both static types. | Medium to high. External consumers and optional argument binding widen the release impact. |
| lifecycle | L | Trace ownership, cancellation, rollback and disposal before changing callback groups. | Migrate one workflow at a time. Exercise cancellation, failure after preparation and successful promotion. | High. A mistake can dispose the active window or leave an incomplete switch. |

## Implementation order

| Priority | Bounded change | Regression and sequencing |
| --- | --- | --- |
| P0 | Replace the two editor book-selection flags with the existing `DraftState` (PAR-122 and PAR-124). | Start here. Both flags have the same caller-side meaning, and the recent-book path already accepts the enum. Preserve pending colour drafts, same-file detection and cancellation before activation. [Editor workflow and tests](2026-11-26-parameter-review-editor.md) |
| P0 | Migrate reader entry and character source contracts (PAR-042–044). Then migrate the two start-entry operations (PAR-045–046) and the twelve authoring store operations (PAR-027–038) in separate changes. | In each change, update interface defaults, concrete implementations and doubles together. Keep passing the live operation token at storage boundaries. [Core contract map and tests](2026-11-26-parameter-review-core.md) |
| P0 | Reorder the shared existing-file picker arguments (PAR-412). | Change the shared contract, Avalonia adapter, both apps and picker doubles in the same build. Preserve recent-folder suggestions and cancellation. Coordinate any public compatibility overload before removing the old order. [Picker migration](2026-11-26-parameter-review-desktop-tests.md) |
| P0 | Separate preparation and promotion inputs for database upgrades and session replacement (including PAR-051). | Begin with failure-path tests. Preserve the active book, exclusive backup, rollback and lifetime ownership at each checkpoint. Sequence the navigation context separately from the file picker. [Core lifecycle](2026-11-26-parameter-review-core.md) · [Editor navigation](2026-11-26-parameter-review-editor.md) |
| P1 | Group confirmed repeating inputs in character references, draft conversion and confirmation dialogs. Review logger fallback and the operation runner independently. | Keep invalid drafts representable, preserve reference coordinates, and retain event categories and caller names. [Core](2026-11-26-parameter-review-core.md) · [Editor](2026-11-26-parameter-review-editor.md) · [Reader and shared UI](2026-11-26-parameter-review-desktop-tests.md) |
| P2 | Separate the two speaker-name operations (PAR-117) and clean up individual test setup modes. | Preserve repeated speaker counts and unique-name enumeration. In tests, distinguish a mode that selects a code path from a Boolean value used as an expected result. [Domain](2026-11-26-parameter-review-core.md) · [Test helpers](2026-11-26-parameter-review-desktop-tests.md) |

### First change to implement

1. In the existing editor database-selection tests, cover a clean entry with a pending character colour. Exercise Open, New and selecting the active path. Assert the prompt decision, the active window, and the number of activations. [Workflow tests](../../src/tests/Gamebook.Desktop.Tests.Acceptance/BookSelection/DatabaseSelectionWorkflowTests.cs) · [Recent-book tests](../../src/tests/Gamebook.Desktop.Tests.Acceptance/BookSelection/DatabaseSelectionWorkflowTests.Recent.cs) · [Pending colour tests](../../src/tests/Gamebook.Desktop.Tests.Component/Editor/Characters/Colors/PendingCharacterColourTests.cs)
2. Change the two public workflow arguments from `bool hasUnsavedChanges` to `DraftState`. Map the aggregate entry/character draft state once in the main window and update direct test callers. Keep operation delegates and path ordering in this first change. Replacing a public parameter type changes the CLR signature. Check separately distributed consumers before releasing it. [Workflow](../../src/Gamebook.Editor/BookSelection/EditorDatabaseSelectionWorkflow.cs) · [Main window](../../src/Gamebook.Editor/Workspace/MainWindow.axaml.cs) · [Existing enum](../../src/Gamebook.Editor/Drafts/DraftState.cs)
3. Build the solution, run the bounded tests below, then commit the workflow and callers as a unit. Reverting that commit restores the original call contract.

```powershell
dotnet build Gamebook.slnx
.\src\tests\Invoke-BoundedTests.ps1 -Target src/tests/Gamebook.Desktop.Tests -Filter 'FullyQualifiedName~DatabaseSelectionWorkflowTests|FullyQualifiedName~PendingCharacterColourTests'
```

For the other changes, migrate each contract with its concrete callers. Priority reflects compatibility and behavior risk. The core, editor and shared-UI reviews identify the relevant tests and conditions for reconsidering exceptions. For an isolated internal edit, the inventory's `TestFilter` selects a starting checkpoint. For public changes, include the filters from the layer review as well.

Within the authoring-store work, separate the cancellation-default change from the rename request. After the authoring service validates the proposed name, the port passes two adjacent `CharacterName` values through EF and both store fakes. Reuse `CharacterReferenceRename` for this validated pair. Keep raw text at the input boundary and exercise rewrites of both speaker tags and inline mentions before changing the store signature. [Domain type](../../src/Gamebook.Domain/CharacterReferenceRename.cs) · [Authoring store](../../src/Gamebook.Application/Authoring/IGamebookStore.cs) · [EF integration tests](../../src/tests/Gamebook.Infrastructure.Tests/Authoring/EfGamebookStoreTests.cs)

## Reproducing the audit

Run from the repository root with PowerShell 7, the solution dependencies restored, and the .NET SDK installed. The collector uses Roslyn from the installed SDK. The build emits generated sources under the existing intermediate directories so references to generated members bind correctly. The manifest scopes which declarations enter the review. [Collector](parameter-audit/Collect.ps1) · [Compiler traversal](parameter-audit/Program.cs) · [Publisher](parameter-audit/Publish.ps1)

```powershell
dotnet build Gamebook.slnx --no-restore -t:Rebuild -p:EmitCompilerGeneratedFiles=true -m:2
.\docs\reviews\parameter-audit\Collect.ps1
.\docs\reviews\parameter-audit\Publish.ps1
```

The collector keeps intermediate compiler arguments and symbols in `.superpowers/gbt-001/`. The publisher reloads reviewed decisions from the committed table and rejects changed signatures and missing structural reviews. When auditing another revision, regenerate and reconcile the manifest first, review the new or changed declarations, and supply updated decisions through `-DecisionFiles`. Each decision file contains one tab-separated row per source location with location, category, priority and rationale. The published IDs identify this baseline snapshot.

## Implementation and compatibility

The reader, editor, and storage adapters now accept a trailing optional `CancellationToken cancellationToken = default`. Calls that own a window lifetime, database operation, or recovery action still supply its token explicitly. When updating a separately compiled consumer, rebuild against the new signatures and rename named `ct:` arguments to `cancellationToken:`.

| Caller | Migration |
| --- | --- |
| Editor book switching and navigation | Build an `EditorBookSwitch` for each attempt. Its `DraftState` includes pending character colour as well as entry edits. Named draft and navigation contexts carry the window and callbacks for that operation. |
| Reader selection and session replacement | `ReaderDatabaseSelectionWorkflow.SelectAsync` returns an optional path. Activate the selected path after the tracked selection operation completes. The session coordinator accepts an `ISessionRootLifecycle<T>` for preparation, quiescence, promotion, and candidate disposal. |
| Shared UI and logging | Pass the suggested directory before the picker token. Use `cancellationToken:` when omitting the operation name on a guard or runner. A derived view model can call `LogPropertyValueChanged(propertyName)`. Invalid flag settings retain event 6020 under the `EnvironmentFeatureDefinitionProvider` category. Reader rollback retains event 3006 on the reader view model's logger. |
| Authoring and persistence | Pass a validated `CharacterReferenceRename` to the store. Construct `SaveEntryCommand` with an `EntryDraftIdentity`, which retains incomplete text for field validation. Database preparation still supports positional `(path, token)` calls. |

Public signature and positional-record changes require downstream consumers to recompile. Framework callbacks, generated logging methods, Boolean observations, and captured token data retain their original contracts. No database schema or file format changed.

Verified on 2026-11-29 with .NET SDK 11.0.100 targeting .NET 10. `dotnet build Gamebook.slnx --no-restore` passed. The bounded solution run executed 793 tests across all four test projects, with zero failures or skips. Regression cases cover colour-only drafts, same-file aliases, omitted and explicit tokens, operation names, reference rewrites, and a failed rollback that preserves the original error and logs the secondary failure.
