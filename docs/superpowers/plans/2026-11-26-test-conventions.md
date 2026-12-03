# Test Conventions Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Inventory the repository’s tests, establish enforceable conventions, validate attribute-driven AutoFixture usage, and migrate bounded test slices without weakening coverage.

**Architecture:** Keep test projects under `src/tests` and reusable helpers in `Gamebook.Testing.Common`. Classify tests by the boundary they exercise. In unit projects, group each member’s tests in a nested class derived from its public partial subject fixture. Rename migrated tests and pilot AutoData attributes before broader adoption.

**Tech Stack:** .NET 10, xUnit v3, FluentAssertions, AutoFixture 4.18.1, AutoFixture.Xunit3 4.18.1 (subject to compatibility validation), Bogus, Avalonia headless tests, PowerShell, and the existing solution structure.

---

## Execution record

Completed the bounded migration on 2026-12-01. The frozen full-suite run supplies the pre-migration counts for each group. The migrated groups shared a full verification build and were also rerun through their nine individual filters. The review records the package substitutions, Windows mutex fixture repair, deferred naming work and final counts. [Verification and slice dispositions](../../reviews/2026-11-26-test-conventions-review.md#verification)

The project-placement correction splits the two mixed projects at commit `eef4fc0`. Application has unit and component assemblies. Desktop has unit, component and acceptance assemblies. Verify each qualified case name and its theory arguments against the original category run, and verify that its new assembly matches that category. [Physical project split](../../reviews/2026-11-26-test-conventions-review.md#physical-project-split)

The unit fixture correction uses `b78b381` as its baseline, including the Infrastructure unit project and centralized build settings. Each tested member gets a public nested class derived from its public partial subject fixture. Verify its source layout and compare discovered unit methods and theory arguments within each assembly. [Unit fixture inheritance](../../reviews/2026-11-26-test-conventions-review.md#unit-fixture-inheritance)

## File map

- Create: `docs/reviews/2026-11-26-test-conventions-review.md` — complete project/file inventory, taxonomy, naming/fixture findings, package decision, exceptions, and migration backlog.
- Modify: `Directory.Packages.props` — add or record the compatible AutoFixture xUnit integration package/version after the pilot.
- Modify: affected test `.csproj` files — add the integration package only to projects using `[AutoData]`/`[InlineAutoData]`.
- Modify: `src/tests/GameBook.Testing.Common` — shared AutoData customizations, builders, or assertions only when reused by multiple projects.
- Modify: migrated test files — rename methods, split valid partial classes, and adopt attributes in bounded slices.
- Modify: `docs/feature-ledger.md` — mark GBT-003 complete only after inventory, pilot, migrations, and verification pass.
- Do not move the test root from `src/tests`.

## Chunk 1: Baseline inventory and taxonomy audit

**Files:**
- Create: `docs/reviews/2026-11-26-test-conventions-review.md`
- Create: `docs/reviews/2026-11-26-test-conventions-source-manifest.txt`
- Chunk 1 must not modify source files, `.csproj` files, package manifests, or
  shared test helpers.

- [x] **Step 1: Freeze the audit-only boundary**

  Record in the review report that the baseline inventory does not alter
  production or test source. Every proposed rename, split, package change, or
  fixture conversion is recorded for a later migration slice.

- [x] **Step 2: Enumerate test projects and source files**

  From `D:\dev\gamebook`, run:

  ```powershell
  $manifest = '.\docs\reviews\2026-11-26-test-conventions-source-manifest.txt'
  rg --files .\src\tests -g '*.cs' -g '*.csproj' -g '!**/bin/**' -g '!**/obj/**' |
    Sort-Object |
    Set-Content -Encoding utf8 $manifest
  $projects = @(Get-ChildItem .\src\tests -Recurse -Filter '*.csproj' -File |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
    Sort-Object FullName)
  $projects.Count
  $projects.FullName
  if ($projects.Count -ne 5) { throw "Expected exactly five test projects." }
  ```

  Record the exact commit (`git rev-parse HEAD`), UTC date, project count,
  source-file count, and exclusions in the report. The baseline must include
  all five current projects, including `GameBook.Testing.Common`, and every
  source file under them. If the count differs, stop and investigate rather
  than silently updating the expected baseline.

- [x] **Step 3: Inventory project references and test runtime setup**

  Run and capture the following for every project:

  ```powershell
  $projects | ForEach-Object {
    "`n## $($_.FullName)"
    Get-Content $_.FullName |
      Select-String 'TargetFramework|PackageReference|ProjectReference|Using|Avalonia|Test'
  }
  rg -n 'Directory\.Build\.props|AvaloniaHeadless|Headless|DbContext|SQLite|Temp|Fixture|Fake|Builder' .\src\tests -g '*.cs' -g '*.csproj' -g '!**/bin/**' -g '!**/obj/**'
  ```

  Record target framework, test SDK/runner packages, production project
  references, shared test references, Avalonia headless setup,
  database/filesystem fixtures, and project-specific build props. Record
  whether each current project is a coherent boundary or mixes test types.

- [x] **Step 4: Classify every test file by exercised boundary**

  Add a report row for every test file with:

  - current project and path;
  - subject/feature;
  - exactly one classification: `unit`, `component`, `acceptance`, or
    `shared-support`;
  - dependencies crossed;
  - proposed target project;
  - migration risk and rationale;
  - naming, partial-class, fixture, and assertion findings.

  Do not create empty projects. Preserve current project placement when the
  existing boundary is coherent.

- [x] **Step 5: Inventory current convention usage**

  Record current use of:

  - `Should_ExpectedAction[_When_InitialCondition]` names;
  - partial test classes and method-focused files;
  - FluentAssertions and custom assertions;
  - Bogus and AutoFixture;
  - existing `GamebookFixture`, specimen builders, fakes, and builders;
  - `[AutoData]`, `[InlineAutoData]`, and any AutoFixture convention helpers.

  Distinguish an intentional explicit fixture from a candidate for generated
  data; do not mark explicit setup as a violation merely because it is not
  randomized.

- [x] **Step 6: Reconcile the manifest and report rows**

  Compare the sorted `.cs` paths in the committed manifest with the report's
  file rows. Every source file, including shared-support files, must appear
  exactly once and have one of the four classifications. Record generated
  exclusions and their reasons. Stop on duplicates, missing rows, or
  unclassified files; do not proceed to migration planning with incomplete
  coverage.

  Record the final exact commit/date and counts after reconciliation, then
  record any source changes made after the initial inventory as a separate
  report entry.

- [x] **Step 7: Commit the baseline audit**

  ```powershell
  git add docs/reviews/2026-11-26-test-conventions-review.md docs/reviews/2026-11-26-test-conventions-source-manifest.txt
  git commit -m "docs: inventory test conventions"
  ```

## Chunk 2: AutoData pilot and valid test-class conventions

**Files:**
- Modify: `Directory.Packages.props`
- Modify: `src/tests/Gamebook.Domain.Tests/Gamebook.Domain.Tests.csproj`
- Modify: `src/tests/Gamebook.Application.Tests/Gamebook.Application.Tests.csproj`
- Modify: `src/tests/GameBook.Testing.Common/GameBook.Testing.Common.csproj`
- Create or modify: `src/tests/GameBook.Testing.Common/AutoData/GamebookAutoDataAttribute.cs`
- Create or modify: `src/tests/GameBook.Testing.Common/AutoData/GamebookCustomization.cs`
- Modify: `src/tests/Gamebook.Domain.Tests/CharacterMentionParserTests.cs`
- Modify: `src/tests/Gamebook.Application.Tests/ReaderControllerTests.cs`
- Create: method-focused partial files for `ReaderControllerTests` only if the
  baseline audit shows the class benefits from splitting.

- [x] **Step 1: Verify the AutoFixture xUnit package before changing tests**

  Add the centrally managed package version:

  ```xml
  <PackageVersion Include="AutoFixture.Xunit3" Version="4.18.1" />
  ```

  Add `AutoFixture.Xunit3` only to the two pilot test projects. Run:

  ```powershell
  dotnet restore .\src\tests\Gamebook.Domain.Tests\Gamebook.Domain.Tests.csproj
  dotnet restore .\src\tests\Gamebook.Application.Tests\Gamebook.Application.Tests.csproj
  ```

  Expected: restore succeeds with xUnit v3. If it fails, record the exact
  incompatibility in the review report, select the smallest compatible
  AutoFixture xUnit integration package/version, update the central version,
  and rerun restore before continuing.

- [x] **Step 2: Add shared pilot customizations**

  Add `AutoFixture.Xunit3` to `GameBook.Testing.Common` as well, because the
  shared attributes compile there. Create separate repository attributes:
  `GamebookAutoDataAttribute : AutoDataAttribute` and
  `GamebookInlineAutoDataAttribute : InlineAutoDataAttribute`. Both compose
  the same `GamebookCustomization`; the inline variant additionally forwards
  explicit inline values. Keep customization in
  `GameBook.Testing.Common`; do not move production types or duplicate fixture
  setup in each test project.

  The attributes must not randomize values that encode the behavior under
  test.

- [x] **Step 3: Convert one pure Domain test as the first pilot**

  In `CharacterMentionParserTests`, rename existing methods to
  `Should_...` names and convert only setup that remains behavior-neutral to
  the custom AutoData attribute. Keep explicit strings for parser grammar and
  escape cases. Run:

  ```powershell
  dotnet test .\src\tests\Gamebook.Domain.Tests\Gamebook.Domain.Tests.csproj --filter "FullyQualifiedName~CharacterMentionParserTests"
  ```

  Expected: all existing parser behavior remains covered and the renamed
  methods are discovered.

- [x] **Step 4: Convert one dependency-injected Application test**

  In `ReaderControllerTests`, rename all existing methods. Use the custom
  AutoData attribute only where generated SUT/dependencies preserve the test's
  intent; retain explicit fake stores, cancellation, and state fixtures where
  they define the scenario. If the class is large, make it `public partial`
  and move method groups into `ReaderControllerTests.MethodName.cs` files.
  Every partial file must declare the same `ReaderControllerTests` type.

  Run:

  ```powershell
  dotnet test .\src\tests\Gamebook.Application.Tests\Gamebook.Application.Tests.csproj --filter "FullyQualifiedName~ReaderControllerTests"
  ```

  Expected: all controller behavior tests pass, renamed methods are discovered,
  and no cancellation/effect-order assertions are weakened.

- [x] **Step 5: Evaluate the pilot**

  Record in the review report whether the pilot:

  - reduced setup boilerplate;
  - kept deterministic behavior assertions;
  - preserved readable failure output;
  - passed focused tests and discovery;
  - avoided hiding UI/persistence/cancellation setup.

  Adopt the attribute pattern for later slices only if all criteria pass.
  Record explicit exceptions where hand-authored setup is clearer.

- [x] **Step 6: Evaluate AutoFixture.Conventions separately**

  Add `AutoFixture.Conventions` version `4.18.1` centrally and only to the
  pilot/shared test project if the package restores for the repository's
  target framework. Apply one convention test to boilerplate specimen or
  constructor behavior, then record whether it improves coverage and failure
  clarity. If restore or readability fails, remove the package reference and
  record a declined adoption with evidence; do not make it a mandatory
  dependency.

- [x] **Step 7: Run the full suite after the pilot**

  ```powershell
  dotnet test .\Gamebook.slnx
  ```

  Expected: all existing projects pass, including tests outside the pilot.
  Record the result in the review report before committing.

- [x] **Step 8: Commit the pilot slice**

  ```powershell
  git add Directory.Packages.props src/tests/Gamebook.Domain.Tests src/tests/Gamebook.Application.Tests src/tests/GameBook.Testing.Common docs/reviews/2026-11-26-test-conventions-review.md
  git commit -m "test: pilot AutoData test conventions"
  ```

## Chunk 3: Execute bounded convention migrations

**Files:**
- Modify or create test projects and files identified by the reviewed backlog.
- Modify: `src/tests/GameBook.Testing.Common` only for helpers reused by at
  least two migration slices.
- Modify: `docs/reviews/2026-11-26-test-conventions-review.md`

- [x] **Step 1: Turn the audit into an ordered migration backlog**

  Add a table of slices with:

  - stable slice ID;
  - source project/files;
  - unit/component/acceptance/shared-support target;
  - required project creation or move;
  - method renames;
  - partial-file split;
  - AutoData/customization changes;
  - prerequisites;
  - focused test command;
  - risk and rollback note.

  Order by actual dependencies and migration risk, not by file name. Keep
  shared-support changes before consumers that depend on them.

- [x] **Step 2: Capture a pre-migration test baseline for each slice**

  Before editing a slice, run its focused project tests and record:

  - command and commit;
  - passed/failed/skipped counts;
  - discovered test count;
  - duration and any known quarantine/skip;
  - `git diff --check` result.

  Do not begin a slice with a pre-existing unexplained failure; record it as a
  blocker in the review report.

- [x] **Step 3: Migrate one bounded project or feature slice**

  For the selected backlog slice:

  - keep it under `src/tests`;
  - create/split a project only when the audit identified a real boundary;
  - rename every migrated test method to
    `Should_ExpectedAction[_When_InitialCondition]`;
  - split large classes into valid `public partial class SubjectTests` files;
  - move shared setup only to the main partial file;
  - apply `GamebookAutoData`/`GamebookInlineAutoData` only where setup remains
    behavior-neutral and readable;
  - preserve explicit values for grammar, errors, UI state, persistence, and
    cancellation scenarios;
  - reuse FluentAssertions and shared custom assertions;
  - use Bogus only for arbitrary data, not behavior-defining examples.

- [x] **Step 4: Verify the migrated slice**

  Run the focused command recorded in the backlog, then compare the result
  with the pre-migration baseline:

  ```powershell
  dotnet test <focused-project-or-solution> --filter "<slice filter>"
  dotnet test .\Gamebook.slnx
  git diff --check
  ```

  Expected: the focused and broader suites pass, the same behavior cases are
  covered, renamed tests are discovered, no assertions were weakened, and no
  unrelated source changes appear. Record both test results, counts, and
  durations before accepting the slice.

- [x] **Step 5: Commit each accepted migration slice**

  ```powershell
  git add <affected-test-projects-and-files> docs/reviews/2026-11-26-test-conventions-review.md
  git commit -m "test: migrate <bounded slice> conventions"
  ```

  Do not combine unrelated project taxonomy moves, fixture conversions, and
  assertion rewrites into one commit.

- [x] **Step 6: Reconcile the backlog after each slice**

  Mark the slice `complete`, `blocked`, or `deferred` in the review report.
  Update dependencies and remaining file rows. A blocked slice must include
  the failing command, missing context, and next investigation step.

## Chunk 4: Final verification and ledger evidence

**Files:**
- Modify: `docs/reviews/2026-11-26-test-conventions-review.md`
- Modify: `docs/feature-ledger.md`

- [x] **Step 1: Verify all migrated projects and the full solution**

  First rerun the focused command for every completed slice from the backlog,
  then run:

  Run:

  ```powershell
  dotnet test .\Gamebook.slnx
  dotnet build .\Gamebook.slnx
  git diff --check
  ```

  Expected: every focused slice suite and the full solution pass, all migrated
  test methods are discovered, no whitespace errors exist, and no production
  behavior changes are present.

- [x] **Step 2: Reconcile final inventory**

  Confirm every baseline source file has exactly one final classification and
  migration disposition, and reconcile the ordered backlog so every slice is
  `complete`, `blocked`, or `deferred`. Confirm every test project has a
  documented boundary, every migrated method follows the naming convention,
  every partial class compiles, and every AutoFixture.Conventions decision is
  recorded. Compare the committed
  `docs/reviews/2026-11-26-test-conventions-source-manifest.txt` line-for-line
  with the final report rows; every manifest source path must appear exactly
  once, with no report-only source path.

- [x] **Step 3: Verify scope and changed-file boundaries**

  Compare the changed-file list from each slice's recorded baseline commit:

  ```powershell
  git diff --name-only <slice-baseline-commit>..HEAD
  ```

  Record the result in the review report and confirm every path is an intended
  test project, shared test helper, package manifest, documentation, or ledger
  file. Explicitly confirm that `src/tests` remains the root, no production
  source changed, no empty test project was added, and no unrelated migration
  or out-of-scope file was introduced.

- [x] **Step 4: Record final acceptance evidence**

  Add focused and full-suite commands/results, test counts, package decisions,
  completed/blocked/deferred slices, naming exceptions, explicit fixture
  exceptions, scope comparison evidence, and unresolved follow-up work to the
  review report.

- [x] **Step 5: Complete the ledger only after acceptance**

  Change GBT-003 from `Planned` to `Complete` in `docs/feature-ledger.md` only
  after the final inventory and source-manifest reconciliation, ordered
  backlog reconciliation, pilot, migrations, focused suites, full
  verification, changed-file scope comparisons, and recorded final acceptance
  evidence all pass.
  Link the review report and this plan. If any slice remains blocked, keep the
  task `Planned` or mark it `Blocked` with the reason instead.

- [x] **Step 6: Commit final evidence**

  ```powershell
  git add docs/reviews/2026-11-26-test-conventions-review.md docs/feature-ledger.md
  git commit -m "test: complete conventions migration evidence"
  ```
