# Test conventions review

## Unit fixture inheritance

At `b78b381`, unit tests lived on flat classes or nested groups that did not inherit their containing fixture. The four unit projects now keep shared setup in `SubjectTests.cs` and declare facts and theories on directly derived classes in `SubjectTests.Member.cs`. Constructors and properties have member groups as well. The typed-identifier theory retains one row per identifier type in `TypedIdentifierTests.Constructor`.

| Unit project | Subject fixtures | Derived member groups | Test methods | Passed cases |
| --- | ---: | ---: | ---: | ---: |
| Domain | 15 | 29 | 58 | 78 |
| Application | 5 | 7 | 31 | 34 |
| Desktop | 14 | 26 | 36 | 48 |
| Infrastructure | 2 | 3 | 9 | 12 |
| Total | **36** | **65** | **134** | **172** |

Run `pwsh -NoProfile -File src/tests/Verify-UnitTestStructure.ps1` to check the source layout. The check rejected a fact on the outer fixture, a nested class without a base, and a nested class inheriting an unrelated fixture with the same name.

Across the fixture change in `6f7b720`, the before-and-after `Category=Unit` results matched all 172 method names and theory arguments in their original assemblies exactly once. Fully qualified class names now include the nested member, for example `EntryDraftParserTests+ParseParagraphs`. The solution built with warnings treated as errors, and all 806 cases passed in the full bounded run.

After the December 3 namespace cleanup, the full suite passed all 806 cases and `Category=Unit` selected the same 172 cases. Four rows of `Should_IdentifyTheBlankMetadataField` now display `Gamebook.Application.SaveChoiceCommand` in the formatted argument after the type moved out of the `Authoring` namespace.

## Physical project split

Commit `1332788` replaces the two mixed projects from `eef4fc0` with five runnable projects under `src/tests`. The unfiltered run discovered and passed the following cases.

| Application or host | Unit | Component | Acceptance |
| --- | ---: | ---: | ---: |
| Application | 34 | 27 | |
| Desktop | 48 | 338 | 113 |

The ten Desktop files with mixed traits were split by method. The method names, namespaces and theory rows provide the identity for comparing results across assemblies. Desktop component and acceptance each register the Avalonia headless host and test collection. Their shared window, storage and dialog fixtures live in `Gamebook.Desktop.Testing.Common`. The two Application projects compile the same two fixture sources from `Gamebook.Application.Tests.Shared`. Each runner declares a single assembly category and can be run directly. [Project map and commands](../../README.md#build-and-test)

The solution built with `dotnet build Gamebook.slnx --no-incremental -m:2 -warnaserror` with zero warnings and errors. The bounded full run passed all 806 cases across seven assemblies, including the 78 Domain and 168 Infrastructure cases. Comparing case-sensitive TRX display names, including theory arguments, against the pre-split category runs matched every case to its expected assembly exactly once. None were skipped.

On 2026-12-02, `src/tests/Verify-LegacyProjectArtifacts.ps1` rebuilt the solution with a stale generated source file present and passed all 806 cases again. Running the README's reader viewport command directly against `Gamebook.Desktop.Tests.Acceptance` passed all four cases.

## Unit test method names

At `195bf54`, all 58 Domain and 31 Application unit methods followed `Should_ExpectedAction[_When_InitialCondition]`. All 36 Desktop unit methods still used older names. The rename covered 12 files, including five methods moved out of mixed Desktop classes. For example, `Hex_updates_channels_and_picker_color` became `Should_UpdateChannelsAndPickerColor_When_HexChanges`.

The `Category=Unit` runs before and after the rename each passed 160 cases. Comparing their TRX results matched every case by assembly, class, method rename and theory arguments. All 125 distinct unit method names passed the naming check.

## Domain and Infrastructure levels

Commit `681798d` renamed `Gamebook.Domain.Tests` to `Gamebook.Domain.Tests.Unit` and `Gamebook.Infrastructure.Tests` to `Gamebook.Infrastructure.Tests.Component`, so every runnable project names its level. Both now import `TestProject.props`. Namespaces are unchanged. The Domain project sets `RootNamespace` to `Gamebook.Domain.Tests`. Otherwise the generated test entry point declares a `Gamebook.Domain.Tests.Unit` namespace, which hides `Gamebook.Domain.Foundation.Unit` in `UnitTests`.

Commit `1018c6b` moved the preference-store methods that reach no disk, OS mutex or environment at run time into `Gamebook.Infrastructure.Tests.Unit`. That is nine methods and 12 cases, each renamed to the unit convention. Five already ran against in-memory or unreadable filesystem doubles. Three validate the path, or time out acquiring access, before the store calls its filesystem. The unit class defaults to the in-memory double, so they no longer construct the physical one. The mutex-name check calls a pure function. The 156 remaining component cases read and write real files, take the Windows mutex, lock a physical file or use SQLite. Both projects share `FixedPreferencePath` and `TrackingExclusiveAccess` through `Gamebook.Infrastructure.Testing.Common`.

The solution built with `-warnaserror` with zero warnings and errors. Comparing case-sensitive TRX display names with the runs before the rename matched all 246 Domain and Infrastructure cases exactly once: 78 Domain unit, 12 Infrastructure unit and 156 Infrastructure component. Only the nine renamed methods were mapped. `Category=Unit` passed 172 cases, and all 134 distinct unit method names passed the naming check. `src/tests/Verify-LegacyProjectArtifacts.ps1` then rebuilt the solution with a stale generated source present and passed all 806 cases across eight assemblies.

## Verification

The bounded migration covered every Domain and Application test, the SQLite character-source suite, the headless accessibility suite and one Windows mutex regression. All 121 migrated or new test methods use `Should_ExpectedAction[_When_InitialCondition]`. The four new cases exercise null guards on different identifier constructors.

| Slice | Disposition | Passed cases before → after |
| --- | --- | --- |
| S0, T0 | Complete. Built the shared fixture and exercised both attributes and the original Avalonia host through their consumers. | See P1, P2, T2a |
| P1, P2 | Complete. Migrated mention parsing and controller dispatch. | 2 → 2 and 8 → 8 |
| D1, D2 | Complete. Split value-object and reducer scenarios by subject or transition. | 58 → 62 and 14 → 14 |
| A1, A2, A3 | Complete. Migrated authoring calculations, authoring operations and reader effects. | 33 → 33, 19 → 19 and 1 → 1 |
| I1, T2a | Complete. Preserved the SQLite and headless test fixtures. | 2 → 2 and 5 → 5 |
| I4 | Further naming changes deferred. The mutex regression passed with the real Windows lock. Revisit the remaining preferences, history and logging cases with their next store change. | 1 → 1 for the repair |
| T1 | Unit method naming complete, including the unit cases from the former mixed Desktop classes. | 48 → 48 across the Desktop unit project |
| I3, I2 | Naming deferred. Migrate one store when its behavior changes. Keep explicit values, historical schemas and transaction boundaries. | Covered by the full suite |
| T3, T4, T5, T2, T6 | Naming deferred. Split by composition root, operation or control when touching the corresponding suite. Preserve timing, dispatcher and diagnostic expectations. | Covered by the full suite |
| T7, T8 | Naming deferred. Group by feature when extending a user workflow. Keep the existing host, file lifecycle and interaction checks. | Covered by the full suite |

The ordered backlog below maps all 22 slices to files. Category filters cover the deferred suites as well. The original 149 C# paths reconcile in manifest order. Before the physical split, commit `eef4fc0` had 171 C# paths across five projects. Of the 24 new paths, three hold shared AutoData support, nine hold Application method groups and the renamed effect-runner suite, ten hold Domain subjects, reducer groups and the guard theory, and two declare assembly categories. The retired paths are `ResultOptionTests.cs` and `ReaderControllerTestsEffectRunner.cs`. Domain and Infrastructure keep their existing assembly identities, and Desktop retains its headless registration and collection.

The baseline solution at `3bff86c` passed 802 cases. The focused package pilot passed 22. Its first full run passed 805 of 806 and exposed the mutex fixture issue documented below. After the repair, the focused run passed 147 of 147 (78 Domain, 61 Application, 3 Infrastructure, 5 Desktop). The ensuing full run passed 806 of 806 (78 Domain, 61 Application, 168 Infrastructure, 499 Desktop). The per-slice counts above come from comparing baseline results with the migrated cases. Related migrations shared an integrated verification build. The initial focused and integrated runs recorded zero skips.

On 2026-12-01 the final non-incremental solution build finished with zero warnings and errors. The three filtered runs and a separate unfiltered run passed. Comparing the case-sensitive, fully qualified TRX display names including theory arguments found every case exactly once across the three filters.

All nine documented class filters also ran separately and passed their migrated counts above. TRX elapsed times were 2.4 s for P1, 2.5 s for P2, 2.2 s each for D1 and D2, 2.1 s for A1, 2.2 s for A2, 2.4 s for A3, 5.2 s for I1 and 4.4 s for T2a. Both support slices were exercised through these consumers. The full baseline took up to 160 s per assembly and the final full run took about 160 s for the slowest assembly.

| Filter | Domain | Application | Infrastructure | Desktop | Passed |
| --- | ---: | ---: | ---: | ---: | ---: |
| `Category=Unit` | 78 | 34 | 0 | 48 | 160 |
| `Category=Component` | 0 | 27 | 168 | 338 | 533 |
| `Category=Acceptance` | 0 | 0 | 0 | 113 | 113 |
| Full solution | 78 | 61 | 168 | 499 | **806** |

Compared with `3bff86c`, the implementation commits touch only test sources and projects, the test package manifest and documentation. Run these checks from the repository root.

```powershell
dotnet build Gamebook.slnx --no-incremental -m:2 -warnaserror
./src/tests/Invoke-BoundedTests.ps1 -Filter 'Category=Component' -TimeoutSeconds 420
./src/tests/Invoke-BoundedTests.ps1 -TimeoutSeconds 420
```

## Baseline and reconciliation

The [source manifest](2026-11-26-test-conventions-source-manifest.txt) is frozen at `3bff86cfcfe4d501f12906f64d67d7e977d7771d` on 2026-11-30 UTC. Commit `f74a16a` records the baseline, original task and ledger status. The approved [design](../superpowers/specs/2026-11-26-test-conventions-design.md) and [plan](../superpowers/plans/2026-11-26-test-conventions.md) govern placement and verification.

The manifest contains the 149 tracked C# files and five project files rooted at `src/tests`, using repository-relative forward-slash paths. The 149 inventory rows below cover 106 files containing tests and 43 support files. Counts refer to test method declarations. Runner discovery expands data rows and must be captured separately at migration time. Exclusions are generated `bin/` and `obj/` outputs, build props, scripts and IDE settings. Build props are reviewed separately because they affect all five projects.

| Baseline project | C# files | Attributed methods | Unit files | Component files | Acceptance files | Support files |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| GameBook.Testing.Common | 14 | 0 | 0 | 0 | 0 | 14 |
| Gamebook.Domain.Tests | 8 | 57 | 8 | 0 | 0 | 0 |
| Gamebook.Application.Tests | 12 | 57 | 5 | 2 | 0 | 5 |
| Gamebook.Infrastructure.Tests | 17 | 124 | 0 | 13 | 0 | 4 |
| Gamebook.Desktop.Tests | 98 | 396 | 9 | 50 | 19 | 20 |
| **Total** | **149** | **634** | **22** | **65** | **19** | **43** |

## Project and runtime boundaries at the audit baseline

All projects target `net10.0` with implicit usings enabled. The four runner projects each reference xunit.v3 3.2.2, xunit.runner.visualstudio 3.1.5, Microsoft.NET.Test.Sdk 18.8.1, coverlet.collector 10.0.1 and StyleCop.Analyzers 1.2.0-beta.556. Each imports Xunit globally. Common is a helper library. Central versions live in the root `Directory.Packages.props`. The nearer `src/tests/Directory.Build.props` supplies AutoFixture 4.18.1, Bogus 35.6.5, FluentAssertions 7.2.2 and the FluentAssertions/xUnit analyzers. It supplies the StyleCop settings and project-specific base paths under `src/tests/bin` and `src/tests/obj`, excluding in-project bin/obj from compilation.

| Project | Direct production references | Other direct dependencies and placement |
| --- | --- | --- |
| GameBook.Testing.Common | Domain, UI | Avalonia.Headless and Microsoft.Extensions.Logging.Abstractions. Keep reusable domain/picker assertions, typed entry points, seeded fixture and logger specimens in this support project. |
| Gamebook.Domain.Tests | Domain | References Common. Pure value-object, grammar and reducer tests form a coherent unit project. |
| Gamebook.Application.Tests | Application, Domain | References Common. The parsers, validators and isolated effect mapping are unit contracts. Controller and authoring service tests also exercise the real reducer/effect or validation pipeline through in-memory ports. Keep these neighboring suites and distinguish their runnable groups by class. |
| Gamebook.Infrastructure.Tests | Infrastructure, Application, Domain | Direct EF Core SQLite and SQLitePCLRaw bundle. This is a coherent component host. SqliteTestDatabase uses a unique per-test directory, enforces foreign keys and disables pooling. TemporaryDatabaseDirectory owns per-test files. Both clear pools on disposal. Keep the existing friend assembly name. |
| Gamebook.Desktop.Tests | Desktop, UI, Editor, Application, Domain | References Common, Avalonia.Headless and Avalonia.Headless.XUnit. Hosts pure policies, component tests and user-visible flows. Properties/AvaloniaTestApplication registers the assembly builder, which uses Skia, Inter and headless drawing options. AvaloniaTestCollection disables parallelization for its collection. Both app assemblies grant this exact host internal access. Group flows by feature in this host. A physical split would require revalidating assembly registration, friend access, resource resolution, isolation and discovery. |

Use `Category=Unit`, `Category=Component` or `Category=Acceptance` to run a boundary across projects. The baseline inventory records the broadest behavior in each file. Where a workflow class also covers isolated policies or one control, the corresponding test methods now live in different projects. For example, the reader start-picker suite exercises search state (unit), dialog keyboard input (component), and dismissing the initial picker from the reader window (acceptance).

## Baseline conventions

- The 634 declarations comprise 478 Fact, 58 Theory, 72 AvaloniaFact and 26 AvaloniaTheory methods. None use `Should_ExpectedAction[_When_InitialCondition]`. Rename each migrated declaration using its observable result and distinguishing condition. Keep existing data-row semantics and assertion order where significant.
- Six files declare two partial suites. Four DatabaseSelectionWorkflowTests files group base, recent, colour and upgrade behavior. Two GamebookDatabaseValidatorTests files group base and classification behavior. Both main files still contain tests. ReaderControllerTests has eight methods for DispatchAsync plus two entry builders in 253 lines. It is the first candidate for a setup-only main and a method-focused partial.
- All 106 files with attributed tests import FluentAssertions. Six custom assertion types plus six extension files implement reader-frame and file-picker vocabulary in Common. ReaderControllerTests and DatabaseFilePickerTests use these domain-specific assertions. Five test files also call xUnit Assert directly. Retain checks for exception types, cancellation or external protocol details when they express the contract.
- 68 files import AutoFixture directly, 43 mention GamebookFixture, 23 mention EditorFixture and 13 mention ReaderFixture. Six use `new Fixture()` directly. Only GamebookFixture imports Bogus. It seeds a per-instance Faker with 20261117, registers strings, IDs, colours, names, entries and null logger specimens. No baseline file uses AutoData, InlineAutoData or AutoFixture.Conventions. Ordinary constructor fakes and the test data builders remain appropriate for precise graph topology, transaction state, UI layout and deliberately timed operations.
- Reader and editor support families each own their configured ports and gates. A similarly named fake in another project can have different recording or cancellation behavior. Keep the original local fixtures until a shared contract has been demonstrated across consumers.

## Package and fixture decisions

The exact NuGet requirement `AutoFixture.Xunit3 [4.18.1]` failed with NU1102. A bare 4.18.1 reference resolved upwards with NU1603. Pinning the first stable integration, 4.19.0, restored cleanly with AutoFixture 4.18.1 and xUnit v3 3.2.2. Both Gamebook theory attributes create a fresh `GamebookFixture` per row. Its seeded Faker and type registrations are also available to tests using a fixture directly.

The parser pilot supplies literal multiword names, escapes and an email as grammar examples. The fixture supplies incidental text and a replacement name. The controller pilot freezes a recording source before constructing the controller, so the load assertion observes the injected instance. Both theories passed in an isolated compatibility probe. The migrated parser and eight dispatch cases also passed in the repository. Explicit gates and fake failures remain visible in cancellation and concurrency tests.

NuGet returned NU1101 for `AutoFixture.Conventions`. Adopt the AutoFixture team's `AutoFixture.Idioms` 4.18.1 specifically for repeated constructor guard contracts. Its guard assertion passed for ActId, ChapterId, SceneId and EntryCode and failed on an intentionally unguarded control, identifying the constructor, declaring type and missing null check for parameter `Value`. Only the four production-type checks belong in the permanent Domain suite. Use explicit examples for grammar, invalid non-null values, equality and persistence.

## Ordered migration backlog

The slice IDs in the source rows define baseline membership. Each row describes the work, its prerequisites and a rollback boundary. The [verification record](#verification) gives the final disposition for each slice.

| Slice | Target and scope | Declarations | Prerequisite | Change and rollback boundary |
| --- | --- | ---: | --- | --- |
| S0 | Common helper library | 0 | Manifest reconciled | Verify package restore and xUnit v3 API compatibility, then reuse the existing seeded domain and null logger registrations in both pilot attributes. Retain the six existing assertion extension pairs. Roll back attribute and reference changes together if discovery or diagnostics regress. |
| P1 | Domain unit · character mentions | 2 | S0 | Rename both behaviors and pilot generated incidental parameters. Preserve grammar, distinct multiword names, escapes, case and email. Roll back fixture conversion independently of names. |
| P2 | Application component · reader dispatch | 8 | S0, P1 | Share the fake instance with the injected controller in the straightforward start case. Use the same public partial type for the DispatchAsync part. Keep explicit fake delays, exact exceptions, history and token checks. Restore the original constructor setup if failure messages lose context. |
| D1 | Domain unit · value types and parsers | 41 | P1 | Migrate the six files in this group by subject. Preserve the explicit rows for malformed values, exact format and default structs. Keep anonymous data only when it reduces setup. Roll back one subject at a time. |
| D2 | Domain unit · reader reducer | 14 | D1 | Group Update scenarios under a setup-only main if split. Preserve every intermediate state, history and emitted effect. Restore one transition group if ordering changes. |
| A1 | Application unit · authoring calculations | 30 | P1 | Migrate parser, index and validation classes independently. Keep graph topology, grammar and issue order explicit. Roll back by class. |
| A3 | Application unit · effect runner | 1 | P2 | Rename the misleading ReaderControllerTestsEffectRunner class/file to match ReaderEffectRunner. Retain the same source, returned message and cancellation token. Track the changed discovery name. |
| A2 | Application component · authoring service and local stores | 18 | A1 | Group public authoring operations by method. Preserve shared graph builders, fake-store command recording, failures and start-entry protection. Revert one operation group at a time. |
| I1 | Infrastructure component · EF character source | 2 | Audit | First real persistence slice. Retain the file-backed SQLite fixture and factory, exact name ordering and provider error. Restore only this class on a discovery or provider regression. |
| T0 | Desktop support · headless registration and fixtures | 0 | Audit | Retain assembly attribute, serialized collection, fonts, drawing options and reader/editor fixture ownership. Run T2a as the consumer check. |
| T2a | Desktop component · location field accessibility | 3 | T0 | First UI slice. Keep headless controls, explicit accessible names and field distinctions. Restore this class if resource loading, discovery or accessibility differs. |
| T1 | Desktop unit · isolated policies and state projections | 31 | T0, P1 | Migrate one policy per change. Keep exact colours, gestures, caret offsets and event counts. Generate incidental IDs only. Roll back per policy. |
| I3 | Infrastructure component · EF loads/writes/schema | 40 | I1 | Group EF store load/write/seed operations. Preserve database constraints, native provider and competing seed operations. Roll back by store operation. |
| I2 | Infrastructure component · creator, upgrade and schema validator | 49 | I1 | Extract test-bearing validator main by public method. Preserve temp paths, historical databases, WAL, failpoints and verified recovery siblings. Roll back by operation, keeping both validator partials coherent. |
| I4 | Infrastructure component · preferences, recent history and logging host | 33 | I1 | Migrate one store or logging fixture per change. Preserve replace/lock, concurrent save and shutdown semantics. Revert by store/host. |
| T3 | Desktop component · composition roots, picker and recent-book coordinator | 23 | T0, I1 | Keep each app’s startup graph, DB location and platform picker options explicit. Preserve the shared picker assertions. Revert by root or adapter. |
| T4 | Desktop component · reader operations, feedback and lifetime | 77 | T0, P2 | Migrate one class or method group at a time. Preserve asynchronous gates, cancellation propagation, rollback and disposal order. Revert the affected operation group and its local fake together. |
| T5 | Desktop component · editor model and services | 67 | T0, A2 | Separate refresh/select/save paths in larger suites. Preserve named drafts, stale results and dialog decisions. Roll back by workflow and local fake. |
| T2 | Desktop component · remaining headless presentation | 55 | T2a | Migrate one control suite at a time using the existing host. Preserve resource loading, keyboard, pointer, layout, rendering and dispatcher checks. Revert the affected control suite. |
| T6 | Desktop component · diagnostics and flags | 39 | T0 | Migrate by logging surface or feature gate. Preserve meaningful templates, payloads, scope lifetime and enabled/disabled actions. Revert per independent surface. |
| T7 | Desktop acceptance · selection, upgrade, startup and flags | 40 | T3, I2 | Keep within the DatabaseSelectionWorkflowTests partial family when applicable. Preserve physical database lifecycle, selection decisions, backups, feature snapshot and activation. Revert per selection scenario. |
| T8 | Desktop acceptance · reader/editor interactions | 61 | T2, T4, T5 | Group by user-visible feature in the existing headless host. Keep action, resulting state and visible outcome together. Revert each feature independently. |

### Focused commands and discovery

The following PowerShell builds each focused command from the source rows, so class filters include all test-bearing files in a slice. Use the same filter before and after the migration, or include both old and new names for class renames. A3 includes both runner class names. For a method-focused partial, filtering by the containing class continues to select all methods, including nested groups. The Desktop acceptance groups that share a partial class run the whole class together.

```powershell
$reviewPath = 'docs/reviews/2026-11-26-test-conventions-review.md'
function Test-ConventionSlice([string] $slice, [switch] $List) {
    if ($slice -eq 'S0') {
        dotnet build src/tests/Gamebook.Testing.Common
        if ($LASTEXITCODE -eq 0) { Test-ConventionSlice P1 -List:$List }
        if ($LASTEXITCODE -eq 0) { Test-ConventionSlice P2 -List:$List }
        return
    }
    if ($slice -eq 'T0') { Test-ConventionSlice T2a -List:$List; return }
    if ($slice -eq 'T1') {
        $options = if ($List) { @('--list-tests') } else { @() }
        dotnet test src/tests/Gamebook.Desktop.Tests.Unit @options
        return
    }
    $pattern = '^\| `src/tests/(?<project>[^/]+)/(?<file>[^`]+)\.cs` \| (unit|component|acceptance) \| .*? \| ' + [regex]::Escape($slice) + ' ·'
    $members = @(Select-String -Path $reviewPath -Pattern $pattern |
        ForEach-Object { $_.Matches[0] })
    if ($members.Count -eq 0) { throw "No test files found for $slice" }
    $project = $members[0].Groups['project'].Value
    $subjects = @($members | ForEach-Object {
        [IO.Path]::GetFileName($_.Groups['file'].Value).Split('.')[0]
    })
    if ($slice -eq 'A3') { $subjects += 'ReaderEffectRunnerTests' }
    if ($slice -eq 'D1') {
        $subjects += 'ChoiceTests','ParagraphTests','EntryTests','EntryCodeTests',
            'OptionTests','ResultTests','CharacterNameTests','TypedIdentifierTests'
    }
    if ($slice -eq 'I4') { $subjects += 'PerUserNamedMutexTests' }
    $filter = ($subjects | Sort-Object -Unique | ForEach-Object {
        "FullyQualifiedName~.$_." + "|FullyQualifiedName~.$_+"
    }) -join '|'
    $options = @('--filter', "FullyQualifiedName~$project.&($filter)")
    if ($List) { $options += '--list-tests' }
    dotnet test Gamebook.slnx @options
}
Test-ConventionSlice P1 -List
Test-ConventionSlice P1
```

Record the pre-edit commit, discovered case count and skipped tests, focused pass/fail/skip counts, duration and whitespace check. Compare the same checks after migration, then run `dotnet test Gamebook.slnx` before accepting the slice. Independently validate the AutoFixture.Conventions constructor/specimen example and judge its failure output before keeping a dependency.

### Audit verification

Comparing the manifest with `git ls-tree -r --name-only 3bff86c src/tests` restricted to C# and project files yielded 154 matching paths. The 149 C# paths match the source inventory rows in order. The five project boundaries appear in the project table above.

## Source inventory

The pilot full-suite run exposed one reliability issue in I4. On Windows the mutex contention test failed at its five-second owner-start assertion (6.977 seconds total), before measuring contention. The fixture used the shared thread pool and the production mutex name. It now scopes the name to the test directory, starts a dedicated owner, and signals when the contender is ready. It still exercises the production one-second wait and two-second upper bound, then uses the same mutex instance to reacquire access after the owner has finished. Cleanup releases both gates and joins the owner.

The source paths below identify files at the audit baseline. See the [current project map](../../README.md#build-and-test) for their destinations. Every source has one classification. For a test row, the method count also gives the number to rename on migration. Support rows require zero test renames. The evidence column records direct usage: FA = FluentAssertions import, AF = AutoFixture import, BG = Bogus import, GF = GamebookFixture, EF = EditorFixture, RF = ReaderFixture, raw = bare Fixture construction, CA = shared assertion call, XA = xUnit assertion, P = existing partial and H = headless test attribute. A dash means none of those conventions occur directly in that file. Keep the file together unless its disposition names a split. The risk reflects moving or converting this fixture/behavior: low for isolated deterministic inputs, medium for coordinated state or control wiring, high for timing, process, window, storage or multi-step recovery.

### Gamebook.Application.Tests

| Source | Classification | Methods | Evidence | Subject and dependencies | Slice, risk and disposition |
| --- | --- | ---: | --- | --- | --- |
| `src/tests/Gamebook.Application.Tests/Authoring/AuthoringTestData.cs` | shared-support | 0 | FA | Entry identities, drafts, chapters and Result assertions | A2 · Medium. Keep named IDs that describe relationships and parser branches. |
| `src/tests/Gamebook.Application.Tests/Authoring/CharacterReferenceIndexTests.cs` | unit | 1 | FA, AF, GF | In-memory entries → speaker and mention index with scene identity | A1 · Low. Keep ambiguous scene and reference-kind setup explicit. |
| `src/tests/Gamebook.Application.Tests/Authoring/DeleteEntryRequest.cs` | shared-support | 0 | — | Recorded delete arguments and configured start | A2 · Low. Keep local to the fake store and its service tests. |
| `src/tests/Gamebook.Application.Tests/Authoring/EditorAuthoringServiceTests.cs` | component | 18 | FA | Authoring service → validation, in-memory gamebook and start ports | A2 · Medium. Split save/delete/validate/character operations. Keep failure, protection and cancellation settings explicit. |
| `src/tests/Gamebook.Application.Tests/Authoring/EntryDraftParserTests.cs` | unit | 8 | FA | Paragraph text → draft parsing and formatting | A1 · Low. Keep separators, blank lines and canonical output explicit. |
| `src/tests/Gamebook.Application.Tests/Authoring/EntryValidationTests.cs` | unit | 10 | FA | Draft and known targets → entry or validation errors | A1 · Low. Keep invalid fields and choice positions explicit. |
| `src/tests/Gamebook.Application.Tests/Authoring/FakeGamebookStore.cs` | shared-support | 0 | — | In-memory authoring port → entries, characters and error outcomes | A2 · Medium. Keep business-significant recorded commands and configured failures. |
| `src/tests/Gamebook.Application.Tests/Authoring/FakeStartEntryStore.cs` | shared-support | 0 | — | Start-entry port → controlled success, failure and cancellation | A2 · Medium. Keep test-specific failure controls with their owner. |
| `src/tests/Gamebook.Application.Tests/Authoring/GamebookValidationTests.cs` | unit | 11 | FA | In-memory graph → reachability and whole-book validation | A1 · Medium. Keep hand-built graph edges, reserved targets and speaker names. |
| `src/tests/Gamebook.Application.Tests/FakeEntrySource.cs` | shared-support | 0 | — | Reader port → delayed/failing loads, recorded IDs and tokens | P2 · High. Preserve release signals, rollback and cancellation control. |
| `src/tests/Gamebook.Application.Tests/ReaderControllerTests.cs` | component | 8 | FA, CA | Controller → reducer, effect runner and gated in-memory source | P2 · High. Move DispatchAsync cases to one partial. Preserve fake identity, exception identity, load order and token assertions. |
| `src/tests/Gamebook.Application.Tests/ReaderControllerTestsEffectRunner.cs` | unit | 1 | FA | ReaderEffectRunner → LoadEntry, fake port and EntryLoaded | A3 · Low. Give the file and class the tested subject's name. Preserve the exact token round trip. |

### Gamebook.Desktop.Tests

| Source | Classification | Methods | Evidence | Subject and dependencies | Slice, risk and disposition |
| --- | --- | ---: | --- | --- | --- |
| `src/tests/Gamebook.Desktop.Tests/AvaloniaTestApplicationBuilder.cs` | shared-support | 0 | — | Headless builder → Skia, Inter font and platform drawing | T0 · High. Preserve builder, fonts and drawing settings for layout assertions. |
| `src/tests/Gamebook.Desktop.Tests/AvaloniaTestCollection.cs` | shared-support | 0 | — | xUnit collection → serialized Avalonia execution | T0 · High. Keep collection identity and DisableParallelization. |
| `src/tests/Gamebook.Desktop.Tests/BlockingErrorDialogService.cs` | shared-support | 0 | — | Reader error dialog → asynchronous completion gate | T4 · Medium. Keep explicit acknowledgement gate. |
| `src/tests/Gamebook.Desktop.Tests/BlockingRollbackStartEntryStore.cs` | shared-support | 0 | FA | Start store → blocked rollback, recorded cancellation | T4 · High. Retain pending operation until the test releases it. |
| `src/tests/Gamebook.Desktop.Tests/ButtonPlacementTests.cs` | component | 3 | FA, AF, GF, EF, RF, H | Reader/editor views → rendered toolbars and destructive action layout | T2 · Medium. Keep control lookup, placement and reachable actions. |
| `src/tests/Gamebook.Desktop.Tests/ButtonSafetyTests.cs` | component | 6 | FA, AF, GF, H | Dialog host, editor and reader UI → default and cancel actions | T2 · Medium. Keep keyboard/button semantics and explicit default results. |
| `src/tests/Gamebook.Desktop.Tests/ChoiceMentionTests.cs` | acceptance | 3 | FA, AF, GF, RF, H | Rendered choices → reader/playtest navigation and editor preview | T8 · High. Keep end-to-end click and destination assertions. |
| `src/tests/Gamebook.Desktop.Tests/DatabaseFilePickerTests.cs` | component | 12 | FA, GF, XA, CA | Avalonia picker adapter → recording storage provider and platform options | T3 · Medium. Keep result, pattern and save-option custom assertions, including non-local paths. |
| `src/tests/Gamebook.Desktop.Tests/DatabaseSelectionWorkflowTests.Colour.cs` | acceptance | 2 | FA, AF, EF, P, H | Editor picker and draft decisions → preparation and active colour state | T7 · High. Preserve prompt, cancellation point and active window. |
| `src/tests/Gamebook.Desktop.Tests/DatabaseSelectionWorkflowTests.cs` | acceptance | 10 | FA, AF, EF, P | Reader/editor picker → validation, creation, authorization and activation | T7 · High. Move test cases off shared setup partial. Preserve reader/editor prompt and preparation protocols. |
| `src/tests/Gamebook.Desktop.Tests/DatabaseSelectionWorkflowTests.Recent.cs` | acceptance | 4 | FA, AF, raw, P | Recent-book selection → upgrade, activation and history | T7 · High. Keep physical book and fake history with explicit outcomes. |
| `src/tests/Gamebook.Desktop.Tests/DatabaseSelectionWorkflowTests.Upgrade.cs` | acceptance | 16 | FA, AF, raw, XA, P | Selected file → backup/upgrade/validation → session activation | T7 · High. Keep hard links, path aliasing and cancellation timing. Isolate file-identity-only cases on a later split. |
| `src/tests/Gamebook.Desktop.Tests/DefaultDatabaseStartupTests.cs` | acceptance | 4 | FA, AF, raw, H | Reader/editor startup → actual SQLite books, upgrade/backup and seed decisions | T7 · High. Keep empty/opened and historical database files distinct. |
| `src/tests/Gamebook.Desktop.Tests/DesktopStartupCompositionTests.cs` | component | 4 | FA | Reader composition root → provider, executable-relative database and startup errors | T3 · High. Keep migration/seed setup and error window. |
| `src/tests/Gamebook.Desktop.Tests/DialogWindowHostTests.cs` | component | 8 | FA, H | Dialog awaiter → window lifecycle, dispatcher and cancellation | T4 · High. Preserve queue ordering and late close. |
| `src/tests/Gamebook.Desktop.Tests/Editor/CharacterHistoryTests.cs` | component | 3 | FA, AF, EF | Workspace history → editor fixture, dialogs and store | T5 · Medium. Keep branch, removal and pending-colour decision explicit. |
| `src/tests/Gamebook.Desktop.Tests/Editor/CharacterItemViewModelTests.cs` | unit | 3 | FA, AF, GF | Isolated character item → changed notifications and pending colour | T1 · Low. Keep exact notification counts, invalid hex and default values. |
| `src/tests/Gamebook.Desktop.Tests/Editor/CharacterReferenceNavigationTests.cs` | component | 3 | FA, AF, EF | Reference view model → index, editor fixture and cancellation | T5 · Medium. Keep equal scene names across acts and token/retry setup. |
| `src/tests/Gamebook.Desktop.Tests/Editor/CharacterRenameSynchronizationTests.cs` | acceptance | 1 | FA, AF, EF | Character rename → persisted entry, open draft and search | T8 · High. Keep three surfaces and unrelated pending edits in one scenario. |
| `src/tests/Gamebook.Desktop.Tests/Editor/CharactersViewModelTests.cs` | component | 13 | FA | Character commands → service, fake stores, confirmation and pending operations | T5 · High. Split command groups. Preserve duplicate-name, reload failure and serialization setups. |
| `src/tests/Gamebook.Desktop.Tests/Editor/CharactersViewTests.cs` | acceptance | 7 | FA, AF, EF, H | Rendered workspace edits → character list, swatch and pending save | T8 · High. Keep keyboard/action binding and visible outcomes. Preserve theme setup. |
| `src/tests/Gamebook.Desktop.Tests/Editor/CharacterTextRendererTests.cs` | component | 1 | FA, AF, GF, H | Character references → Avalonia text runs and navigation intents | T2 · Medium. Keep rendered links and routed event assertions. |
| `src/tests/Gamebook.Desktop.Tests/Editor/ChoiceEditingTests.cs` | component | 10 | FA, H | Choice drafts → picker, navigation service, editable view models and store | T5 · Medium. Keep missing-target and creation cases. Split UI interactions from draft rules if disaggregating. |
| `src/tests/Gamebook.Desktop.Tests/Editor/ColorEditorViewModelTests.cs` | unit | 7 | FA | Isolated colour state → hex, picker, channel and notification projections | T1 · Low. Keep synchronized value and event counts explicit. |
| `src/tests/Gamebook.Desktop.Tests/Editor/ColourContrastTests.cs` | unit | 2 | FA, AF, GF | Contrast policy → colour/brush values | T1 · Low. Keep black/white boundary and equal-colour condition. |
| `src/tests/Gamebook.Desktop.Tests/Editor/DeleteAndPreviewTests.cs` | acceptance | 5 | FA, H | Delete and preview intents → navigation guard, store and dirty entry | T8 · High. Keep inbound references and decision routing visible. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorCommandTests.cs` | unit | 2 | FA, AF, GF | EditorHistory → immutable cursor and branch updates | T1 · Low. Name the subject for history. Generate incidental IDs only. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorDeleteWorkflowTests.cs` | acceptance | 5 | FA, H | Delete menu → dirty prompt, confirmation, reference checks and deletion | T8 · High. Keep affirmative, declined and cancelled decisions explicit. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorDialogServiceTests.cs` | component | 4 | FA, AF, GF, H | Dialog service → window factory, preview links and routed intents | T2 · Medium. Keep configured owner/default and typed navigation result. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorFieldErrorTests.cs` | component | 3 | FA, AF, EF | Validation errors → editor fields and reordered choice drafts | T5 · Medium. Keep original row identity, input and positions visible. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorFixture.cs` | shared-support | 0 | AF, GF, EF | GamebookFixture → editor services, fake stores and dialogs | T0 · Medium. Retain editor-owned injected collaborators and defaults. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorHistoryNavigationTests.cs` | component | 2 | FA, AF, EF | Navigation context → newly saved draft and history cursor | T5 · Medium. Keep newly assigned identities explicit. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorLayoutTests.cs` | component | 1 | FA, AF, EF, H | Headless window → toolbar/footer layout, theme and reachable commands | T2 · High. Retain layout pumps, size and window disposal. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorNavigationTests.cs` | acceptance | 20 | FA | User navigation actions → prompt, draft save/rollback and tree/history | T8 · High. Split select/new/reload/close by command. Keep asynchronous race gates. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorPlaytestTests.cs` | acceptance | 2 | FA, AF, EF | Playtest navigation → reader history and authoring store | T8 · Medium. Keep missing choice and saved-entry snapshots. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorSessionStatusTests.cs` | component | 6 | FA, AF, GF, EF | Composition identity and save workflow → active path and status | T5 · High. Keep progress, failure routing and cancellation timing. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorShortcutTests.cs` | unit | 1 | FA | Shortcut policy → key, modifier, workspace and availability tuples | T1 · Low. Keep the explicit theory table. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorStartupCompositionTests.cs` | component | 4 | FA | Editor composition → DI graph, SQLite initialization and provider disposal | T3 · High. Keep executable-relative paths and asynchronous-disposal failure cases. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorTestSupport.cs` | shared-support | 0 | — | Editor builders → entries, navigation and recording dialogs | T5 · Medium. Keep named test identities and defaults local to editor suites. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorTreeSelectionTests.cs` | acceptance | 1 | FA, AF, EF, H | Tree selection → cancelled navigation, restored branch and creation destination | T8 · High. Keep full window and discard decision. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorValidationWorkflowTests.cs` | component | 4 | FA, AF, GF | Validation workflow → scope, save decisions and projected issue rows | T5 · Medium. Keep explicit scopes, failure and severity. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EditorWindowOperationLifetimeTests.cs` | component | 19 | FA, XA, H | Awaiters → editor windows, target picker, dialog notifications and shutdown | T4 · High. Split awaiter/guard/lifetime groups. Preserve cancellation tokens and queue timing. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EntryCreationFlowTests.cs` | component | 7 | FA, AF, EF | Editor tree and drafts → selected/typed location, creation and search | T5 · Medium. Keep distinct ancestors, excerpts and destination IDs. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EntryEditorViewModelTests.cs` | component | 13 | FA | Editor model → authoring service and gated fake store | T5 · High. Split refresh/select/save. Preserve late-load, in-flight save and newer-selection assertions. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EntryEditorViewTests.cs` | component | 2 | FA, AF, EF, H | Editor view → help dialog, keyboard and choice layout | T2 · Medium. Keep visible help and layout positions. |
| `src/tests/Gamebook.Desktop.Tests/Editor/EntryMentionLayoutTests.cs` | component | 2 | FA, AF, GF, H | Draft/playtest windows → aligned text runs and input intents | T2 · Medium. Keep keyboard vs pointer paths and line alignment. |
| `src/tests/Gamebook.Desktop.Tests/Editor/FakeGamebookStore.cs` | shared-support | 0 | — | Editor storage fake → recorded writes, gates and failures | T5 · High. Keep editor-specific commands and concurrency controls. |
| `src/tests/Gamebook.Desktop.Tests/Editor/FakeStartEntryStore.cs` | shared-support | 0 | — | Editor start-entry port → in-memory start | T5 · Low. Keep with editor fixture. |
| `src/tests/Gamebook.Desktop.Tests/Editor/LocationFieldAccessibilityTests.cs` | component | 3 | FA, AF, EF, H | Headless picker, characters view and editable location → accessible names | T2a · Medium. First UI slice. Retain control tree, distinct field names and headless execution. |
| `src/tests/Gamebook.Desktop.Tests/Editor/MentionCompletionTests.cs` | unit | 4 | FA, AF, GF | Completion policy → text, caret, token and selection snapshots | T1 · Low. Keep literal multiword names, email, caret and composition states. |
| `src/tests/Gamebook.Desktop.Tests/Editor/MentionInteractionTests.cs` | component | 1 | FA, AF, EF, H | Headless editor → key handling and completion without modifier capture | T2 · Medium. Keep actual key gestures and text. |
| `src/tests/Gamebook.Desktop.Tests/Editor/NamedCharacterColourTests.cs` | component | 2 | FA, AF, EF, H | Characters view → named colour picker and pending editor state | T2 · Medium. Keep keyboard selection and explicit apply boundary. |
| `src/tests/Gamebook.Desktop.Tests/Editor/NamedColorSelectionTests.cs` | unit | 6 | FA, AF, GF | Colour selection → RGB aliases, hex normalization and event counts | T1 · Medium. Keep known palette colours, short hex and exact event counts. |
| `src/tests/Gamebook.Desktop.Tests/Editor/PendingCharacterColourTests.cs` | component | 3 | FA, AF, EF | Workspace → colour prompt, replacement authorization and delayed rename | T5 · High. Keep decision timing and pending edits. |
| `src/tests/Gamebook.Desktop.Tests/Editor/SpeakerPreviewTests.cs` | component | 4 | FA, H | Preview service/palette → headless speaker run and colours | T2 · Medium. Keep known/unknown names and expected brushes. |
| `src/tests/Gamebook.Desktop.Tests/Editor/TargetPickerInteractionTests.cs` | component | 2 | FA, AF, GF, H | Rendered target picker → Enter, explicit create and cancellation | T2 · Medium. Keep placeholder and creation state separate. |
| `src/tests/Gamebook.Desktop.Tests/Editor/TargetPickerSelectionTests.cs` | unit | 1 | FA, AF, GF | Target picker selection → filtering and confirm availability | T1 · Low. Generate arbitrary identity, keep filtering text and selection relationship. |
| `src/tests/Gamebook.Desktop.Tests/Editor/ValidationResultsViewModelTests.cs` | acceptance | 3 | FA, H | Validation button → structured results and navigation through dirty guard | T8 · High. Keep unselectable rows and named target, preserve cancellation prompt. |
| `src/tests/Gamebook.Desktop.Tests/Editor/WindowSizingTests.cs` | component | 3 | FA, AF, GF, EF, H | Headless windows → working area, scale and maximize limits | T2 · Medium. Keep explicit dimensions and display scale. |
| `src/tests/Gamebook.Desktop.Tests/FakeCharacterSource.cs` | shared-support | 0 | — | Reader character port → controlled palette/error results | T4 · Low. Keep configured success and failure modes. |
| `src/tests/Gamebook.Desktop.Tests/FakeDisposableProvider.cs` | shared-support | 0 | — | Service provider stand-in → observable disposal | T4 · Medium. Preserve ownership and disposal counts. |
| `src/tests/Gamebook.Desktop.Tests/FakeEntrySource.cs` | shared-support | 0 | — | Reader load port → delays, failures and recorded state | T4 · High. Keep release gates and token behavior. |
| `src/tests/Gamebook.Desktop.Tests/FakeErrorDialogService.cs` | shared-support | 0 | — | Reader dialog port → recorded errors | T4 · Low. Keep diagnostics visible to consumers. |
| `src/tests/Gamebook.Desktop.Tests/FakeRestartConfirmationService.cs` | shared-support | 0 | — | Restart prompt → controlled confirmation | T4 · Low. Keep explicit restart choice. |
| `src/tests/Gamebook.Desktop.Tests/FakeStartEntryStore.cs` | shared-support | 0 | — | Reader start-entry port → configured load/save behavior | T4 · Medium. Preserve rollback and saved IDs. |
| `src/tests/Gamebook.Desktop.Tests/FeatureFlags/EnvironmentFeatureDefinitionProviderTests.cs` | component | 5 | FA | Feature-management provider → injected setting values, SDK and logger | T6 · Medium. Keep malformed settings, registry duplicates and read counts. |
| `src/tests/Gamebook.Desktop.Tests/FeatureFlags/FeatureFlagCompositionTests.cs` | acceptance | 4 | FA, AF, GF, H | Production DI roots → book switch and snapshotted feature values | T7 · High. Keep provider, real book paths and session ownership. |
| `src/tests/Gamebook.Desktop.Tests/FeatureFlags/FeatureFlagGatingTests.cs` | component | 4 | FA, GF, H | Flag state → button, shortcut, programmatic command and failure feedback | T6 · High. Keep both flag states and UI entry points. |
| `src/tests/Gamebook.Desktop.Tests/IconPresentationTests.cs` | component | 2 | FA, AF, GF, EF, H | Avalonia symbols and choice controls → accessibility, activation and rendering | T2 · Medium. Keep inherited font/colour and accessible-name checks. |
| `src/tests/Gamebook.Desktop.Tests/Logging/EditorOperationLoggingTests.cs` | component | 3 | FA, AF, GF | Editor save/delete → structured logger and fake store | T6 · Medium. Keep real event identifiers, counts and sensitive fields explicit. |
| `src/tests/Gamebook.Desktop.Tests/Logging/LoggingPolicyTests.cs` | component | 10 | FA, AF, GF | Serilog pipeline → safe sink, diagnostic fields and redacted templates | T6 · High. Keep adversarial payload and template literals. Group by sink rule if split. |
| `src/tests/Gamebook.Desktop.Tests/Logging/OperationLoggingTests.cs` | component | 8 | FA, AF, GF, RF | UI operation and guards → correlated log scopes and cancellation | T6 · High. Preserve captured context, token and exception identity. |
| `src/tests/Gamebook.Desktop.Tests/Logging/RecordedLog.cs` | shared-support | 0 | — | Logger state → captured event, exception and scope data | T6 · Low. Keep structured evidence for logging tests. |
| `src/tests/Gamebook.Desktop.Tests/Logging/RecordingLogger.cs` | shared-support | 0 | — | Microsoft logging abstractions → level, scopes and captured payloads | T6 · Medium. Preserve scope collection and level filtering. |
| `src/tests/Gamebook.Desktop.Tests/Logging/StorageLoggingTests.cs` | component | 3 | FA, AF, GF, XA | DI and storage ports → provider failure and recording logger | T6 · Medium. Keep SQL exception categories, conflict and cancellation. |
| `src/tests/Gamebook.Desktop.Tests/Logging/ViewModelLoggingTests.cs` | component | 3 | FA, AF, GF | View-model notification → diagnostic log level and payload | T6 · Low. Retain property-name-only assertions and disabled diagnostic case. |
| `src/tests/Gamebook.Desktop.Tests/Properties/AvaloniaTestApplication.cs` | shared-support | 0 | — | Assembly-level headless attribute → Avalonia application builder | T0 · High. Retain registration in the executing test assembly. |
| `src/tests/Gamebook.Desktop.Tests/ReaderCommandTests.cs` | component | 5 | FA, AF, GF, RF | Reader commands → confirmation, load source and lifetime | T4 · Medium. Keep duplicate-command and shutdown transitions. |
| `src/tests/Gamebook.Desktop.Tests/ReaderFeedbackTests.cs` | component | 5 | FA, AF, GF, RF | Reader actions → frame retention, visible feedback and cancellation | T4 · Medium. Keep actual old/current frames and deterministic load gates. |
| `src/tests/Gamebook.Desktop.Tests/ReaderFeedbackViewTests.cs` | component | 1 | FA, AF, GF, RF, H | Rendered reader → loading/recovery controls and persistent story | T2 · Medium. Preserve visible-state and content assertions. |
| `src/tests/Gamebook.Desktop.Tests/ReaderFixture.cs` | shared-support | 0 | AF, GF, RF | GamebookFixture → reader view model, fake ports, dialogs and logger | T0 · High. Keep the same fake instances accessible to assertions. |
| `src/tests/Gamebook.Desktop.Tests/ReaderPaletteSnapshotTests.cs` | component | 2 | FA, AF, GF, RF, H | Headless story → per-book character-source snapshot and restart | T2 · Medium. Keep same-name characters with distinct colours. |
| `src/tests/Gamebook.Desktop.Tests/ReaderSessionTests.cs` | component | 6 | FA, AF, GF, RF, H | Reader session → active-path identity, restart decisions and window keys | T4 · Medium. Keep paths, gestures, existing session identity and command state. |
| `src/tests/Gamebook.Desktop.Tests/ReaderStartPickerTests.cs` | acceptance | 6 | FA, AF, GF, RF, H | Rendered start picker → choice, cancellation and reader state | T8 · High. Keep keyboard and selection transitions through real controls. |
| `src/tests/Gamebook.Desktop.Tests/ReaderStoryColorTests.cs` | component | 9 | FA, H | Reader model and headless template → speaker/character colours | T2 · Medium. Keep known/unknown speaker keys and template binding. |
| `src/tests/Gamebook.Desktop.Tests/ReaderUxBaselineTests.cs` | acceptance | 1 | FA, AF, GF, H | Reader window → scrolling many choices and following the last action | T8 · High. Keep fixed geometry, generated choice count and terminal target. |
| `src/tests/Gamebook.Desktop.Tests/ReaderViewModelBehaviorTests.cs` | component | 20 | FA, AF, RF | Reader model → controller, failure dialogs, rollback and service-provider shutdown | T4 · High. Split initialize/navigation/guard methods. Keep delayed loads and cancellation tokens. |
| `src/tests/Gamebook.Desktop.Tests/ReaderViewportInteractionTests.cs` | acceptance | 4 | FA, AF, GF, RF, H | Rendered reader navigation → per-frame scroll offsets and passage visibility | T8 · High. Keep actual layout, navigation and viewport position. |
| `src/tests/Gamebook.Desktop.Tests/ReaderViewportPolicyTests.cs` | unit | 5 | FA, AF, GF | Pure viewport policy → repeated entry occurrences and history offsets | T1 · Low. Keep repeated IDs and explicit cycle topology. |
| `src/tests/Gamebook.Desktop.Tests/RecentBookHistoryTests.cs` | component | 3 | FA, AF, raw | History coordinator → activation callback, preference port and warnings | T3 · Medium. Keep failure/cancellation timing and path redaction. |
| `src/tests/Gamebook.Desktop.Tests/RecentBooksMenuTests.cs` | acceptance | 3 | FA, AF, GF, EF, RF, H | Reader/editor menus → history refresh, keyboard and open-error routing | T8 · High. Keep separate app histories and missing-file error. |
| `src/tests/Gamebook.Desktop.Tests/SaveCancellationPolicy.cs` | shared-support | 0 | — | Reader start-store helper → save cancellation behavior | T4 · Medium. Keep with its fake and rollback tests. |
| `src/tests/Gamebook.Desktop.Tests/SharedDialogTests.cs` | component | 5 | FA, AF, GF, H | Dialog host → hidden owner, modality, keys and background cancellation | T2 · High. Keep modeless close and dispatcher ordering. |
| `src/tests/Gamebook.Desktop.Tests/SharedStoryRendererTests.cs` | component | 5 | FA, AF, GF, H | Headless reader → rendered accessible story and mention/speaker colours | T2 · Medium. Keep literal escaped mentions and unknown characters. |
| `src/tests/Gamebook.Desktop.Tests/TestSessionRootLifecycle.cs` | shared-support | 0 | — | Session root lifecycle → callback recording and provider cleanup | T7 · Medium. Keep replacement ownership explicit. |
| `src/tests/Gamebook.Desktop.Tests/UiOperationRunnerTests.cs` | component | 6 | FA, AF, GF | UI runner → callback, error presenter and failure hook | T4 · Medium. Keep call order, cancellation and hook exceptions. |
| `src/tests/Gamebook.Desktop.Tests/ViewModelBaseTests.cs` | component | 3 | FA | Observable view-model base → notification and recording logger | T6 · Low. Keep property-event ordering and editor type contract. |
| `src/tests/Gamebook.Desktop.Tests/WindowOperationLifetimeTests.cs` | component | 8 | FA | Window lifetime → tracked operations, concurrent provider disposal and shutdown | T4 · High. Keep explicit ownership, cancellation and async disposal gates. |

### Gamebook.Domain.Tests

| Source | Classification | Methods | Evidence | Subject and dependencies | Slice, risk and disposition |
| --- | --- | ---: | --- | --- | --- |
| `src/tests/Gamebook.Domain.Tests/CharacterMentionParserTests.cs` | unit | 2 | FA, AF, GF | Parser → explicit mention, escapes, email, case-insensitive rename | P1 · Low. Generate incidental values only. Make the multiword and escaping examples explicit. |
| `src/tests/Gamebook.Domain.Tests/CharacterTests.cs` | unit | 5 | FA | CharacterName creation and Character equality | D1 · Low. Keep trimming, invalid names and equality pairs literal. |
| `src/tests/Gamebook.Domain.Tests/EntryIdTests.cs` | unit | 14 | FA | Typed IDs, structural entry identity and immutable entry construction | D1 · Medium. Separate identity and entry invariants by subject or method. Keep default arrays explicit. |
| `src/tests/Gamebook.Domain.Tests/NameColorTests.cs` | unit | 4 | FA | Hex parser, RGB channels and canonical formatting | D1 · Low. Keep exact valid/invalid hex and channel values. |
| `src/tests/Gamebook.Domain.Tests/ReaderReducerTests.cs` | unit | 14 | FA | Pure messages → state, history and emitted effects | D2 · Medium. Separate Update cases by navigation or load behavior. Preserve explicit trails and failed history. |
| `src/tests/Gamebook.Domain.Tests/ResultOptionTests.cs` | unit | 6 | FA | Result and Option branches, uninitialized values | D1 · Low. Keep success/error delegates and expected exceptions explicit. |
| `src/tests/Gamebook.Domain.Tests/SpeakerTagParserTests.cs` | unit | 10 | FA | Paragraph grammar → story line, rendering and distinct names | D1 · Low. Keep tags, whitespace, escaping and malformed strings literal. |
| `src/tests/Gamebook.Domain.Tests/UnitTests.cs` | unit | 2 | FA | Unit value equality and hash code | D1 · Low. Retain default/value/object comparisons. |

### Gamebook.Infrastructure.Tests

| Source | Classification | Methods | Evidence | Subject and dependencies | Slice, risk and disposition |
| --- | --- | ---: | --- | --- | --- |
| `src/tests/Gamebook.Infrastructure.Tests/Authoring/EfGamebookStoreTests.cs` | component | 17 | FA | EF store → SQLite tables, ordered entries and save interceptors | I3 · High. Split CRUD and character operations. Keep transaction, foreign-key conflict and cancellation fixtures. |
| `src/tests/Gamebook.Infrastructure.Tests/EfCharacterSourceTests.cs` | component | 2 | FA | EF character source → real SQLite and a failing context | I1 · Medium. Keep seeded sort keys and failure checks. Use as first persistence slice. |
| `src/tests/Gamebook.Infrastructure.Tests/EfEntrySourceTests.cs` | component | 8 | FA | EF reader → SQLite, migrations and concurrent seeding | I3 · High. Split load/seed behaviors. Keep Unicode, ordering and concurrent connections. |
| `src/tests/Gamebook.Infrastructure.Tests/Logging/ApplicationLogHostTests.cs` | component | 3 | FA, AF | Microsoft DI → Serilog sink, book providers and migrations | I4 · Medium. Keep flush/disposal and ambient trace scopes explicit. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/DatabaseSelectionPreferenceStoreTests.cs` | component | 19 | FA | Preference store → fake and physical filesystems, locks and atomic replacement | I4 · High. Split load/save/replace. Preserve OS conditions and release gates. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/GamebookDatabaseCreatorTests.cs` | component | 8 | FA | Database creation → temporary paths, SQLite migration and cleanup | I2 · High. Keep invalid destinations, private artifacts, cancellation and cleanup faults. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/GamebookDatabaseUpgradeServiceTests.cs` | component | 17 | FA, AF, raw, XA | Historical SQLite → migrations, sibling backup, WAL and locking | I2 · High. Split backup/rejection/upgrade cases. Preserve on-disk schema snapshots and concurrency. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/GamebookDatabaseValidatorTests.Classification.cs` | component | 11 | FA, AF, raw, P | Real schemas → upgrade classification and validation by path | I2 · High. Keep historical cutoffs and verify no writes. Preserve shared partial helpers. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/GamebookDatabaseValidatorTests.cs` | component | 13 | FA, P | Reader/editor validation → seeded, missing and malformed SQLite schemas | I2 · High. Extract validation methods to focused partials before changing setup. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/RecentBookStoreTests.cs` | component | 11 | FA, AF | History JSON → filesystem and exclusive-access behavior | I4 · High. Keep damaged/locked files and parallel update coordination. |
| `src/tests/Gamebook.Infrastructure.Tests/Persistence/TemporaryDatabaseDirectory.cs` | shared-support | 0 | — | Per-test temporary filesystem directory and SQLite cleanup | I2 · Medium. Retain exclusive path ownership through disposal. |
| `src/tests/Gamebook.Infrastructure.Tests/PersistenceTestData.cs` | shared-support | 0 | — | Recognizable identities, persistence entities and result helpers | I3 · Low. Keep readable IDs for reconstructed rows and constraints. |
| `src/tests/Gamebook.Infrastructure.Tests/SchemaTests.cs` | component | 4 | FA | SQLite schema → foreign keys, unique constraints and case collation | I3 · High. Preserve SQL provider and exception types. |
| `src/tests/Gamebook.Infrastructure.Tests/SqliteTestDatabase.cs` | shared-support | 0 | — | File-backed SQLite, EF options and isolated per-test path | I1 · High. Keep initialization and disposal with the provider that owns the file. |
| `src/tests/Gamebook.Infrastructure.Tests/StartEntryStoreTests.cs` | component | 10 | FA | Start-entry store → SQLite configuration and concurrent seeding | I3 · High. Keep missing starts, invalid references and competing operations distinct. |
| `src/tests/Gamebook.Infrastructure.Tests/StorageCancellationDefaultsTests.cs` | component | 1 | FA | Four EF-backed ports → empty SQLite database | I3 · Medium. Keep omitted token in every call to cover the public defaults. |
| `src/tests/Gamebook.Infrastructure.Tests/TestDbContextFactory.cs` | shared-support | 0 | — | EF options → per-call GamebookDbContext | I1 · Medium. Keep scope and lifetime explicit. |

### GameBook.Testing.Common

| Source | Classification | Methods | Evidence | Subject and dependencies | Slice, risk and disposition |
| --- | --- | ---: | --- | --- | --- |
| `src/tests/GameBook.Testing.Common/CustomAssertions/DatabaseFilePickerResultAssertions.cs` | shared-support | 0 | FA | Picker result → selected local path | S0 · Low. Keep union-case check and path diagnostics. |
| `src/tests/GameBook.Testing.Common/CustomAssertions/FilePickerFileTypeCollectionAssertions.cs` | shared-support | 0 | FA | Avalonia file type collection → glob patterns | S0 · Low. Keep pattern equivalence helper for both picker options. |
| `src/tests/GameBook.Testing.Common/CustomAssertions/FilePickerOpenOptionsAssertions.cs` | shared-support | 0 | FA | Open options → file type filters | S0 · Low. Keep picker option assertion delegating to pattern checks. |
| `src/tests/GameBook.Testing.Common/CustomAssertions/FilePickerSaveOptionsAssertions.cs` | shared-support | 0 | FA | Save options → patterns and default extension | S0 · Low. Preserve both assertions used by the picker. |
| `src/tests/GameBook.Testing.Common/CustomAssertions/ReadingFrameAssertions.cs` | shared-support | 0 | FA | Domain frame → trail, transcript and choices | S0 · Low. Keep diagnostics for each projection. |
| `src/tests/GameBook.Testing.Common/CustomAssertions/ReadingFrameStackAssertions.cs` | shared-support | 0 | FA | Immutable frame stack → ordered trails | S0 · Low. Keep history order in failure messages. |
| `src/tests/GameBook.Testing.Common/Extensions/FilePickerFileTypeCollectionExtensions.cs` | shared-support | 0 | — | Avalonia picker types → assertion entry point | S0 · Low. Keep the typed Should overload. |
| `src/tests/GameBook.Testing.Common/Extensions/FilePickerOpenOptionsExtensions.cs` | shared-support | 0 | — | Open options → typed assertion entry point | S0 · Low. Keep overload selection. |
| `src/tests/GameBook.Testing.Common/Extensions/FilePickerSaveOptionsExtensions.cs` | shared-support | 0 | — | Save options → typed assertion entry point | S0 · Low. Keep overload selection. |
| `src/tests/GameBook.Testing.Common/Extensions/ReadingFrameExtensions.cs` | shared-support | 0 | — | Domain reading frame → typed assertion entry point | S0 · Low. Keep overload selection. |
| `src/tests/GameBook.Testing.Common/Extensions/ReadingFrameStackExtensions.cs` | shared-support | 0 | — | Immutable reading-frame stack → typed assertion entry point | S0 · Low. Keep overload selection. |
| `src/tests/GameBook.Testing.Common/Extensions/x.cs` | shared-support | 0 | — | Picker result → DatabaseFilePickerResultExtensions | S0 · Low. Rename file after its declared type when touching picker assertions. |
| `src/tests/GameBook.Testing.Common/GamebookFixture.cs` | shared-support | 0 | AF, BG, GF | AutoFixture + seeded Bogus + domain registrations and logger factory | S0 · Medium. Reuse per-instance registrations for the pilot. Guard independent, repeatable generation. |
| `src/tests/GameBook.Testing.Common/Logging/NullLoggerSpecimenBuilder.cs` | shared-support | 0 | AF | AutoFixture kernel → generic null loggers | S0 · Medium. Preserve NoSpecimen fallback for other requests. |
