# Parameter review design

## Status

Approved conversational design; implementation plan follows spec review and
user review.

## Context

GBT-001 identifies inconsistent parameter usage across the repository:
long parameter lists, data clumps, primitive obsession, default parameter
ordering, logger and cancellation-token conventions, and boolean control
parameters. The repository contains Domain, Application, Infrastructure, UI,
Desktop, Editor, and test projects, so a repository-wide mechanical refactor
would create unnecessary API and test churn before the actual smells are
understood.

This work therefore produces a complete audit and a prioritized refactoring
backlog. It does not refactor production code during the inventory pass.

## Goals

- Inventory production and test C# signatures across `src/**/*.cs` and
  `src/tests/**/*.cs`.
- Classify every candidate parameter smell with call-site and type evidence.
- Apply the requested conventions strictly, including public and interface
  signatures.
- Record justified exceptions explicitly rather than silently skipping them.
- Identify data clumps, primitive-heavy groups, missing parameter objects,
  commands, queries, or domain abstractions.
- Produce bounded, behavior-preserving implementation slices with affected
  callers, tests, and verification commands.
- Keep the audit repeatable and useful for future reviews.

## Non-goals

- Refactoring production or test code as part of the audit.
- Replacing every method with a command or options object merely to reduce a
  parameter count.
- Replacing boolean domain data properties such as `TranscriptItem.IsChoice`.
- Introducing analyzers or new dependencies before the inventory establishes
  stable rules and justified exceptions.
- Changing behavior, persistence, or UI as part of the review.

## Conventions under review

- More than three parameters is a review trigger, not an automatic failure.
  The finding must explain why the parameters form a coherent abstraction or
  why the signature is intentionally explicit.
- Parameters with reasonable defaults come last.
- Optional cancellation uses:

  ```csharp
  CancellationToken cancellationToken = default
  ```

- Logger parameters follow the task's strict rule:

  ```csharp
  ILogger<T>? logger = null
  ```

  The constructor falls back to `NullLogger<T>.Instance`.
- Boolean control parameters on methods and constructors are not allowed.
  Replace them with a named enum, command, or options/value object whose call
  sites communicate intent. Boolean parameters on delegates or framework
  callbacks are recorded for review but require an explicit compatibility
  decision; boolean data properties and fields are outside this task unless
  they are being passed as control flags.
- Boolean data properties and fields are outside this task unless they are
  being passed as control flags.
- Public and interface signatures are included. Signature changes must list
  implementations, callers, mocks, adapters, and compatibility consequences.

## Audit architecture

### Candidate discovery

Run a repeatable source inventory over production and test C# files. First
enumerate the complete source set with `rg --files src -g '*.cs'`, excluding
the repository's generated `bin` and `obj` directories. Then run the
candidate searches and record their output in the review workspace. The first
pass identifies:

- methods, constructors, delegates, and interface members with four or more
  parameters;
- boolean method or constructor parameters;
- `ILogger<T>` constructor parameters;
- `CancellationToken` parameters that are not optional or are not last;
- repeated parameter groups and primitive-heavy signatures visible at call
  sites.

Discovery is a candidate generator, not the final classification. It must not
alter source files.

Reconcile coverage before classification: the review records the enumerated
source-file count, candidate-file count, and a reviewed-file manifest. Every
source file is marked `reviewed`, `candidate`, `generated/excluded`, or
`blocked`, with the reason recorded for exclusions and blockers. A second
inventory run must produce the same file set unless source changes are
explicitly noted.

### Finding classification

Each candidate is classified as one of:

- `mechanical` — ordering or default convention with no abstraction required;
- `abstraction-needed` — data clump, primitive obsession, or missing domain
  concept;
- `contract-change` — public/interface signature requiring coordinated callers
  and implementation updates;
- `justified-exception` — a documented reason to retain the signature;
- `not-a-finding` — a false positive, such as a data property rather than a
  control parameter.

### Finding record

Every finding records:

- exact file, type, member, and signature;
- parameter count and relevant parameter types;
- category and rule involved;
- call-site or type evidence;
- proposed abstraction, enum, command, query, or mechanical edit;
- affected public/interface contracts and implementations;
- affected tests, mocks, and adapters;
- effort/risk estimate;
- recommended implementation slice and verification commands;
- priority (`P0`, `P1`, or `P2`) and the evidence supporting it;
- exception rationale when the rule is not applied.

Priority is assigned using these criteria:

- `P0` — public or interface contract with broad caller impact, a likely
  behavior/regression risk, or a blocking convention that prevents safe future
  work;
- `P1` — repeated or cross-layer smell with meaningful maintenance cost, but
  bounded callers and a practical migration path;
- `P2` — isolated internal cleanup, low-frequency pattern, or a finding whose
  abstraction benefit is currently uncertain.

When criteria conflict, contract impact and regression risk take precedence
over ease of implementation. Priority is a recommendation for sequencing, not
an assertion that the refactor must be implemented immediately.

## Bounded implementation slices

After classification, group findings into small behavior-preserving slices.
Examples include:

- optional-parameter ordering and cancellation defaults within one internal
  feature boundary;
- logger constructor conventions for one composition path;
- one boolean control parameter replaced by a named mode enum;
- one data clump promoted to a value object with focused caller migration.

Each slice must have its own regression coverage and compile/test checkpoint.
Cross-layer public or interface changes are planned separately from mechanical
internal changes.

## Error handling and uncertainty

The audit must distinguish a missing source match from an unreviewed source
area. Generated files and build output are excluded using the repository's
existing layout conventions. If a candidate cannot be classified without
runtime or domain context, record it as an investigation item rather than
guessing an abstraction.

The strict logger rule may conflict with dependency injection construction and
nullable analysis. The audit must record those impacts explicitly and include
the required `NullLogger<T>.Instance` fallback in any proposed slice.

## Deliverables and acceptance

The audit produces:

- `docs/reviews/2026-11-26-parameter-review.md` with the complete classified
  inventory and prioritized slices;
- an implementation plan that references exact files and tests for each first
  slice;
- updated feature-ledger evidence.

Acceptance requires:

- every discovered candidate is classified;
- every strict-rule exception has evidence;
- public/interface impact is mapped;
- data clumps and primitive-heavy groups have proposed next actions or an
  explicit reason to defer;
- each proposed slice has regression-test expectations and verification
  commands;
- no production behavior is changed by the audit itself.

## Alternatives considered

### Mechanical repository-wide refactor

This would be quick to describe but risks broad API churn, weak abstractions,
and difficult review. It does not provide a reliable basis for deciding which
parameter groups belong together.

### Analyzer-first enforcement

Analyzers could prevent regression, but introducing rules before understanding
the repository would encode false positives and exceptions prematurely. Rule
enforcement can be considered after the inventory and first slices establish
stable conventions.

### Chosen: inventory, classify, rank, then slice

This approach provides complete coverage while keeping implementation changes
bounded, testable, and reviewable. It preserves the strict target rules without
pretending that parameter count alone determines the right abstraction.
