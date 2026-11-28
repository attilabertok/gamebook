# Parameter Review Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Produce a complete, repeatable parameter-smell inventory and prioritized backlog of bounded refactoring slices without changing production behavior.

**Architecture:** Enumerate every repository C# source file, generate mechanical candidates with repeatable searches, then manually classify each candidate using signatures, call sites, type context, and layer boundaries. Store the complete evidence in a review report; do not refactor during the audit. Convert accepted findings into independently testable implementation slices with explicit contract and caller impact.

**Tech Stack:** PowerShell, ripgrep, .NET 10 C#, existing Domain/Application/Infrastructure/UI/Desktop/Editor projects, xUnit v3, FluentAssertions, and repository documentation under `docs/`.

---

## File map

- Create: `docs/reviews/2026-11-26-parameter-review.md` — complete source coverage manifest, candidate inventory, classifications, priorities, exceptions, and proposed refactoring slices.
- Create: `docs/reviews/2026-11-26-parameter-review-source-manifest.txt` — sorted, committed source-file manifest used for reconciliation.
- Modify: `docs/feature-ledger.md` — move GBT-001 from `Planned` to `Complete` only after the report and acceptance checks are verified.
- Reference only: `docs/tasks/GBT-001.md` — source rules and scope.
- Reference only: `docs/superpowers/specs/2026-11-26-parameter-review-design.md` — approved audit contract.
- Do not modify production or test source during the audit.

## Chunk 1: Establish repeatable source coverage and candidate inventory

**Files:**
- Create: `docs/reviews/2026-11-26-parameter-review.md`

- [x] **Step 0: Freeze the audit-only boundary**

  Record in the report that Chunk 1 is documentation-only: no production or
  test source may be edited, no refactoring may be performed, and every code
  issue is recorded as a later finding.

- [x] **Step 1: Create the report with scope, rules, and audit metadata**

  Start the report with links to the task and approved design, the current
  commit/date, the commands used, and the explicit rules:

  - more than three parameters is a review trigger, not an automatic failure;
  - defaulted parameters come last;
  - optional cancellation uses `CancellationToken cancellationToken = default`;
  - logger constructor parameters use nullable `ILogger<T>? logger = null` with
    a `NullLogger<T>.Instance` fallback;
  - boolean control parameters on methods and constructors are prohibited;
  - boolean data properties remain outside scope;
  - public and interface signatures are included.

- [x] **Step 2: Enumerate the complete C# source set**

  From `D:\dev\gamebook`, run:

  ```powershell
  $exclude = @(
    '-g', '!**/bin/**',
    '-g', '!**/obj/**',
    '-g', '!**/*.g.cs',
    '-g', '!**/*.Designer.cs'
  )
  # Append every additional exact generated-file exclusion to this one array
  # before rerunning any inventory or candidate search.
  $manifest = '.\docs\reviews\2026-11-26-parameter-review-source-manifest.txt'
  rg --files .\src -g '*.cs' @exclude |
    Sort-Object |
    Set-Content -Encoding utf8 $manifest
  ```

  Record the exact command, date, commit, and count in the report. The
  mandatory generated exclusions are every `bin` and `obj` subtree under
  `src`, plus `*.g.cs` and `*.Designer.cs`; they are excluded because they are
  generated source. If another generated path is found, add its exact glob to
  `$exclude` and its reason to an explicit exclusions table before rerunning
  any command. Record each manifest path in the report's coverage table with
  one status: `reviewed`, `candidate`, `generated/excluded`, or `blocked`.

- [x] **Step 3: Reconcile source coverage before classifying findings**

  Before a later inventory run, preserve the prior manifest:

  ```powershell
  $exclude = @(
    '-g', '!**/bin/**',
    '-g', '!**/obj/**',
    '-g', '!**/*.g.cs',
    '-g', '!**/*.Designer.cs'
  )
  Copy-Item .\docs\reviews\2026-11-26-parameter-review-source-manifest.txt `
    .\docs\reviews\2026-11-26-parameter-review-source-manifest.previous.txt
  $manifest = '.\docs\reviews\2026-11-26-parameter-review-source-manifest.txt'
  rg --files .\src -g '*.cs' @exclude |
    Sort-Object |
    Set-Content -Encoding utf8 $manifest
  Compare-Object `
    (Get-Content .\docs\reviews\2026-11-26-parameter-review-source-manifest.previous.txt) `
    (Get-Content $manifest)
  ```

  Resolve every difference by recording added/removed files and the commit
  that caused it, then update the coverage table. Keep the exact exclusion
  paths and reasons in the report. The report must state the final
  enumerated-file count, candidate-file count, reviewed-file count, and every
  source change between inventory runs. Capture and verify the comparison:

  ```powershell
  $delta = Compare-Object `
    (Get-Content .\docs\reviews\2026-11-26-parameter-review-source-manifest.previous.txt) `
    (Get-Content $manifest)
  if ($delta) {
    $delta | Tee-Object .\docs\reviews\2026-11-26-parameter-review-source-delta.txt
    throw 'Source manifest changed; record the introducing commit before classification.'
  }
  ```

  A clean comparison must be recorded as empty output; a non-empty comparison
  must be resolved and committed as evidence before classification continues.
  Copy the verified comparison result (including an explicit “no differences”
  statement when empty) into the report's source-change section, then remove
  the temporary `.previous.txt` and `source-delta.txt` files before committing.
  The committed evidence is the report plus the current source manifest; the
  temporary comparison files are not retained.

  ```powershell
  $comparison = if (Test-Path .\docs\reviews\2026-11-26-parameter-review-source-delta.txt) {
    Get-Content .\docs\reviews\2026-11-26-parameter-review-source-delta.txt -Raw
  }
  else {
    'No source manifest differences.'
  }
  Add-Content .\docs\reviews\2026-11-26-parameter-review.md `
    "`nSource manifest comparison:`n$comparison"
  Remove-Item `
    .\docs\reviews\2026-11-26-parameter-review-source-manifest.previous.txt, `
    .\docs\reviews\2026-11-26-parameter-review-source-delta.txt `
    -ErrorAction SilentlyContinue
  ```

- [x] **Step 4: Generate parameter-count candidates**

  Run a bounded search to locate declarations and likely multiline signatures,
  then inspect each result rather than treating text matches as findings:

  ```powershell
  $exclude = @('-g', '!**/bin/**', '-g', '!**/obj/**', '-g', '!**/*.g.cs', '-g', '!**/*.Designer.cs')
  # Append every additional exact generated-file exclusion discovered in Step 2.
  $exclude = @('-g', '!**/bin/**', '-g', '!**/obj/**', '-g', '!**/*.g.cs', '-g', '!**/*.Designer.cs')
  rg -n -U '^\s*(public|protected|internal|private|static|async|virtual|override|sealed|new|partial|explicit|implicit)[^{;]*\([^)]*,[^)]*,[^)]*,[^)]*\)' .\src -g '*.cs' @exclude
  rg -n -U '^\s*(public\s+)?interface\b|^\s*[A-Za-z_][\w<>,.\[\]? ]+\s+\w+\s*\([^;{]*\)\s*;' .\src -g '*.cs' @exclude
  rg -n -U '\bdelegate\b[^;]*\([^;]*\)|^\s*(async\s+)?[A-Za-z_][\w<>,.\[\]? ]+\s+\w+\s*\([^;{}]*\)\s*(=>|{)' .\src -g '*.cs' @exclude
  ```

  Add every candidate declaration and its source file to the report. The
  modifier search covers ordinary methods and constructors; the interface
  search covers access-less interface members, including multiline members
  because `-U` allows the match to span lines. The delegate/local-function
  search provides concrete candidates; for each manifest file, record a
  checklist result for methods, constructors, interface members, delegates,
  and local functions. A file cannot be marked `reviewed` until every
  checklist category is marked `checked`, `candidate`, or `not present`.

- [x] **Step 5: Generate boolean, logger, and cancellation candidates**

  Run and record focused searches:

  ```powershell
  $exclude = @('-g', '!**/bin/**', '-g', '!**/obj/**', '-g', '!**/*.g.cs', '-g', '!**/*.Designer.cs')
  rg -n '\b(bool|System\.Boolean)\s+\w+\s*[,)=]' .\src -g '*.cs' @exclude
  rg -n 'ILogger<[^>]+>' .\src -g '*.cs' @exclude
  rg -n 'CancellationToken\b' .\src -g '*.cs' @exclude
  ```

  Treat these as candidate generators. Exclude boolean properties/fields from
  the parameter inventory, but record a candidate when a boolean is passed as
  a method/constructor control flag. Add every generated-file exclusion
  discovered in Step 2 to each command above and to every later search; never
  rely on an exclusion that appears only in the report.

- [x] **Step 6: Record the initial inventory and commit the audit scaffold**

  The report and committed source manifest must include the complete
  candidate-file list, search commands, exact exclusion policy, counts, and
  resolved coverage differences before any classification. State explicitly
  that this chunk performed no source edits or refactoring.

  ```powershell
  git add docs/reviews/2026-11-26-parameter-review.md docs/reviews/2026-11-26-parameter-review-source-manifest.txt
  git commit -m "docs: inventory parameter review candidates"
  ```

## Chunk 2: Classify findings and map contract impact

**Files:**
- Modify: `docs/reviews/2026-11-26-parameter-review.md`

- [x] **Step 1: Add a structured finding schema to the report**

  Add a table with these columns:

  | Field | Required content |
  | --- | --- |
  | ID | Stable `PAR-###` identifier |
  | Location | Exact file, type, member, and line range |
  | Signature | Complete declaration as reviewed |
  | Parameters | Count, names, and types |
  | Trigger | Count, ordering, boolean flag, logger, cancellation, clump, or primitive obsession |
  | Category | `mechanical`, `abstraction-needed`, `contract-change`, `justified-exception`, or `not-a-finding` |
  | Status | `reviewed`, `planned`, `blocked`, or `deferred` |
  | Evidence | Relevant callers, grouped values, type context, or framework constraint |
  | Proposed action | Exact default/order change, enum/value object, command/query, field move, or defer rationale |
  | Contract impact | Public/interface/implementation/caller/mock/adaptor changes |
  | Tests | Existing tests and regression coverage required |
  | Verification | Focused build/test commands for the later implementation slice |
  | Priority | `P0`, `P1`, or `P2` with rationale |
  | Effort/risk | Investigation, implementation, migration, test, and uncertainty estimates |
  | Slice | Proposed bounded implementation slice |

- [x] **Step 2: Review every candidate file against the per-file checklist**

  For each source file in the manifest, inspect:

  - constructors and methods with four or more parameters;
  - methods and constructors with boolean control parameters;
  - logger constructor parameters and fallback behavior;
  - cancellation-token ordering and defaults;
  - interface members, delegates, local functions, and implementations;
  - repeated parameter groups and primitive-heavy values visible at callers.

  Mark each checklist category `checked`, `candidate`, or `not present`.
  A candidate search hit is not a finding until the declaration and its
  callers have been read.

  `blocked` is a status/disposition, not a classification. Use it when the
  declaration or callers cannot be understood without missing context; record
  the missing context and the next investigation step.

- [x] **Step 3: Classify mechanical conventions without inventing abstractions**

  For default ordering, cancellation defaults, and logger defaults, record the
  exact signature and all callers. Mark a finding `mechanical` only when the
  signature can change without introducing a new domain concept. Record
  nullable-analysis, dependency-injection, interface, and test-double impact
  explicitly. The target forms are `CancellationToken cancellationToken =
  default` and `ILogger<T>? logger = null` with a
  `NullLogger<T>.Instance` fallback.

- [x] **Step 4: Identify clumps, primitive obsession, and boolean modes**

  Compare parameters at the declaration and call sites. Record a proposed
  value object only when the values have one domain meaning, invariants, or
  repeated movement together. Replace boolean control parameters on methods
  and constructors with a named enum, command, or options type whose call
  site communicates the mode. Boolean parameters on delegates or framework
  callbacks require an explicit compatibility decision; boolean data
  properties and fields are out of scope unless passed as control flags. Do
  not propose an options object solely to hide unrelated values.

- [x] **Step 5: Map public and interface contract impact**

  For each `contract-change`, locate implementations, callers, adapters, mocks,
  fakes, and test builders with symbol searches. Record the migration order and
  whether a compatibility overload or coordinated interface change is
  required. Include Domain-to-Application and Application-to-UI dependency
  direction in the risk note; do not propose moving UI or persistence types
  into Domain merely to reduce a parameter count.

- [x] **Step 6: Assign priorities and effort**

  Assign each finding:

  - `P0` for broad public/interface impact, high regression risk, or a
    convention that blocks safe future work;
  - `P1` for repeated/cross-layer maintenance cost with bounded callers;
  - `P2` for isolated internal cleanup or uncertain abstraction benefit.

  When criteria conflict, contract impact and regression risk outrank ease.
  Add a T-shirt effort estimate (`S`, `M`, or `L`) and list investigation,
  implementation, migration, test, and uncertainty components separately.

- [x] **Step 7: Review the classified inventory for completeness**

  Confirm every manifest file has a checklist result, every candidate has one
  classification and status, every exception has evidence, and every
  public/interface finding has caller/implementation impact. Record unresolved
  items as `blocked` with the missing context rather than silently dropping
  them. The Tests and Verification columns describe evidence and commands for
  later implementation slices; Chunk 2 itself edits only the review report,
  not production or test source. TDD begins when a later slice is executed.

- [x] **Step 8: Commit the classified audit slice**

  ```powershell
  git add docs/reviews/2026-11-26-parameter-review.md
  git commit -m "docs: classify parameter review findings"
  ```

## Chunk 3: Produce prioritized refactoring slices and verify the audit

**Files:**
- Modify: `docs/reviews/2026-11-26-parameter-review.md`
- Modify: `docs/feature-ledger.md`

- [x] **Step 1: Group findings into bounded implementation slices**

  For each proposed slice, record:

  - goal and behavior that must remain unchanged;
  - exact production and test files expected to change later;
  - prerequisite slices and actual dependencies;
  - public/interface migration order;
  - regression tests to add before implementation;
  - focused build/test commands;
  - rollback or compatibility considerations.

  Keep mechanical convention changes separate from new domain abstractions
  and from cross-layer contract migrations.

- [x] **Step 2: Order the backlog by priority and dependency**

  Add a prioritized table sorted by `P0`, `P1`, and `P2`, then by dependency.
  Do not treat effort as priority. A slice with a lower effort may follow a
  higher-risk contract migration if it depends on the migration.

- [x] **Step 3: Record explicit exceptions and deferred decisions**

  Add an exceptions section for framework callbacks, data properties,
  generated code, or signatures whose explicit parameter list is justified.
  For each exception, record the rule, evidence, owner of the decision, and
  the condition that would cause reassessment.

- [x] **Step 4: Verify the audit report and repository state**

  From `D:\dev\gamebook`, run:

  ```powershell
  git diff --check
  git status --short
  dotnet build .\Gamebook.slnx
  ```

  Expected: no report whitespace errors, no production/test source changes,
  and a successful baseline build. If the build exposes a pre-existing issue,
  record it as unrelated evidence; do not modify source as part of GBT-001.

- [x] **Step 5: Mark GBT-001 complete only after acceptance checks**

  Update `docs/feature-ledger.md` only when:

  - the source manifest and coverage reconciliation are complete;
  - every candidate is classified or explicitly blocked;
  - priorities and bounded slices are recorded;
  - public/interface impact and tests are mapped;
  - exceptions have evidence;
  - the audit-only verification passes.

  Change GBT-001 from `Planned` to `Complete` and link the review report and
  this implementation plan. Do not mark the task complete merely because the
  report exists.

- [x] **Step 6: Commit the completed audit evidence**

  ```powershell
  git add docs/reviews/2026-11-26-parameter-review.md docs/reviews/2026-11-26-parameter-review-source-manifest.txt docs/feature-ledger.md
  git commit -m "docs: complete parameter review audit"
  ```

## Verification record

Verified on 2026-11-28 against source revision `9024f23`.

- Roslyn bound 1,676 parameterized declarations across all 532 hand-authored C# files in the twelve solution projects, including `Common/`. Syntax-based discovery and semantic analysis covered the candidate searches in this plan. The compiler reported zero semantic errors.
- The 605 classified sites reconcile with the per-file coverage table. Every site has an effort and risk estimate. All four typed character-rename contracts, implementations and doubles have a migration decision. Regenerating both tables reproduced their contents byte for byte. All 206 local links in the review documents resolve.
- `dotnet build Gamebook.slnx --no-restore --nologo --verbosity quiet` succeeded using SDK `11.0.100-rc.3.26522.148` targeting .NET 10, with 14 existing StyleCop warnings and zero errors.
- `git diff --exit-code 9024f23 -- src Common` confirmed that production and test sources match the baseline. Application tests were not run for this audit. The review identifies the tests to run when implementing each refactor.
