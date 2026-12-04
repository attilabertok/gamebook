# Task: Add conditional content, conditional choices, and conditional redirects to the Gamebook reader and editor

Extend the existing Gamebook solution with a shared condition engine that supports:

1. conditional prose/content
2. conditional choices
3. conditional redirects

The same condition syntax, parser, domain model, resolver, and evaluator must be reused across all three features.

This feature builds on the existing typed game state system, which already supports:

- Integer state variables
- Boolean state variables
- immutable runtime `GameState`
- entry state operations
- replay-based Back/Forward state semantics
- EF Core / SQLite persistence
- Avalonia reader and editor applications

The implementation must preserve deterministic history semantics.

A critical requirement is that previously rendered conditional prose must NOT change retroactively when later state changes occur.

---

# Existing solution assumptions

Assume the solution already contains approximately:

```text
Gamebook.sln

src/
    Gamebook.Domain/
    Gamebook.Application/
    Gamebook.Infrastructure/
    Gamebook.Desktop/
    Gamebook.Editor/

tests/
    Gamebook.Domain.Tests/
    Gamebook.Application.Tests/
    Gamebook.Infrastructure.Tests/
```

The current architecture already uses:

- .NET 10
- modern C#
- Avalonia UI
- EF Core
- SQLite
- immutable domain state
- typed state variables
- `IntegerStateValue`
- `BooleanStateValue`
- `AdjustIntegerState`
- `SetBooleanState`
- functional error handling
- pure state evaluation
- explicit effect/application boundaries
- browser-like Back/Forward navigation

Preserve these architectural principles.

---

# High-level design

Introduce one reusable condition system.

The following features must all rely on the same condition model:

```text
Conditional prose
Conditional choice visibility
Conditional redirect routing
```

Do NOT implement separate ad-hoc parsers or condition logic for each feature.

The intended conceptual architecture is:

```text
text / editor condition
        |
        v
ParsedCondition
        |
        v
Resolve variable names
        |
        v
Condition
        |
        v
Evaluate(condition, GameState)
        |
        +------------------------+
        |                        |
        v                        v
conditional content       conditional choice
                                 |
                                 v
                          conditional redirect
```

---

# Scope of this iteration

Support atomic conditions only.

Do NOT implement logical composition yet.

Supported Integer comparisons:

```text
==
!=
>
>=
<
<=
```

Supported Boolean comparisons:

```text
==
!=
```

Examples:

```text
"Queen Tokens" > 3
"Queen Tokens" >= 5
"Queen Tokens" == 0
"Queen Tokens" != 2

"Door Found" == true
"Door Found" != false
```

Do NOT implement yet:

```text
AND
OR
NOT
parentheses
nested condition expressions
variable-to-variable comparisons
arithmetic expressions
string comparisons
enum comparisons
```

The domain model should remain extensible enough to support composite conditions later.

---

# Domain: condition model

Use a discriminated-union-like domain model.

Suggested shape:

```csharp
public abstract record Condition;

public sealed record IntegerCondition(
    StateVariableId Variable,
    IntegerComparison Operator,
    int Value)
    : Condition;

public sealed record BooleanCondition(
    StateVariableId Variable,
    BooleanComparison Operator,
    bool Value)
    : Condition;
```

Suggested enums:

```csharp
public enum IntegerComparison
{
    Equal,
    NotEqual,
    GreaterThan,
    GreaterThanOrEqual,
    LessThan,
    LessThanOrEqual
}

public enum BooleanComparison
{
    Equal,
    NotEqual
}
```

Do not store raw variable names in persisted/domain conditions.

Resolve authoring names to stable `StateVariableId` values.

---

# Future extensibility

The condition abstraction should be compatible with future extensions such as:

```csharp
public sealed record And(
    Condition Left,
    Condition Right)
    : Condition;

public sealed record Or(
    Condition Left,
    Condition Right)
    : Condition;

public sealed record Not(
    Condition Inner)
    : Condition;
```

Do not implement these types in this iteration unless they are needed to simplify the current architecture.

---

# Condition evaluation

Implement condition evaluation as a pure function.

Conceptually:

```csharp
public static Result<bool, ConditionEvaluationError> Evaluate(
    Condition condition,
    GameState state,
    ImmutableDictionary<StateVariableId, StateVariableDefinition> definitions);
```

The exact signature may differ.

Requirements:

- deterministic
- immutable inputs
- no database access
- no UI dependency
- no logging
- no global mutable state
- explicit errors for invalid/missing state
- explicit type compatibility

---

# Integer condition semantics

Given:

```text
Queen Tokens = 5
```

the following evaluate as:

```text
"Queen Tokens" > 3   -> true
"Queen Tokens" >= 5  -> true
"Queen Tokens" < 5   -> false
"Queen Tokens" == 5  -> true
"Queen Tokens" != 5  -> false
```

Integer comparisons must only operate on Integer variables.

---

# Boolean condition semantics

Given:

```text
Door Found = true
```

the following evaluate as:

```text
"Door Found" == true   -> true
"Door Found" == false  -> false
"Door Found" != false  -> true
```

Boolean conditions must only operate on Boolean variables.

Do not coerce:

```text
true -> 1
false -> 0
```

---

# Condition type mismatch

Invalid examples:

```text
Boolean variable:
"Door Found" > 3

Integer variable:
"Queen Tokens" == true
```

These must produce explicit type mismatch errors.

Do not silently coerce.

---

# Parsed condition model

Separate syntax parsing from variable resolution.

Suggested syntax-level AST:

```csharp
public abstract record ParsedCondition(
    string VariableName);

public sealed record ParsedIntegerCondition(
    string VariableName,
    IntegerComparison Operator,
    int Value)
    : ParsedCondition(VariableName);

public sealed record ParsedBooleanCondition(
    string VariableName,
    BooleanComparison Operator,
    bool Value)
    : ParsedCondition(VariableName);
```

Parser:

```csharp
public static Result<ParsedCondition, ConditionParseError>
    ParseCondition(string source);
```

Resolver:

```csharp
public static Result<Condition, ConditionResolutionError>
    ResolveCondition(
        ParsedCondition parsed,
        ImmutableArray<StateVariableDefinition> variables);
```

Resolution must:

1. find variable by name case-insensitively
2. verify type compatibility
3. convert to stable `StateVariableId`
4. construct typed domain `Condition`

---

# Condition grammar

Support approximately:

```text
Condition
    := QuotedVariableName WS? ComparisonOperator WS? Literal

QuotedVariableName
    := '"' ... '"'

IntegerComparisonOperator
    := "==" | "!=" | ">" | ">=" | "<" | "<="

BooleanComparisonOperator
    := "==" | "!="

IntegerLiteral
    := optional-minus? digit+

BooleanLiteral
    := "true" | "false"

WS
    := whitespace
```

Examples:

```text
"Queen Tokens" > 3
"Queen Tokens" <= 10
"Queen Tokens" == 0

"Door Found" == true
"Door Found" != false
```

The parser may accept case-insensitive Boolean literals.

Canonical formatting should use lowercase:

```text
true
false
```

---

# Critical evaluation order

The reader must follow this order when navigating to an entry:

```text
navigation request
      |
      v
load requested Entry
      |
      v
evaluate Redirect rules
using PRE-ENTRY state
      |
      v
resolve final Entry
      |
      v
apply final Entry StateOperations
      |
      v
POST-ENTRY state
      |
      +--------------------+
      |                    |
      v                    v
evaluate content      evaluate choices
conditions            conditions
      |                    |
      v                    v
visible prose         available choices
```

This ordering is intentional.

---

# Redirect evaluation state

Redirects must be evaluated using the state that exists BEFORE the requested entry executes any of its state operations.

Example:

```text
Door Found = true
```

Requested Entry B contains:

```text
Redirect to C if Door Found == true
```

Then the reader resolves directly to C.

B:

- is not rendered
- does not execute state operations
- is not recorded as a visited story entry
- does not contribute prose
- does not contribute choices

This makes redirect behave as a true override/routing rule.

---

# Content and choice evaluation state

Conditional prose and conditional choices are evaluated using the state AFTER the final resolved entry's state operations execute.

Example:

```text
Before entry:
Queen Tokens = 3

Entry state operation:
Queen Tokens += 1

Conditional choice:
"Queen Tokens" > 3
```

The choice must be visible because the post-entry state is:

```text
Queen Tokens = 4
```

---

# Domain: conditional choices

Extend `Choice`.

Conceptually:

```csharp
public sealed record Choice(
    string Text,
    EntryId Target,
    Option<Condition> Condition);
```

Semantics:

```text
Condition = None
```

means always visible.

```text
Condition = Some(condition)
```

means visible only when that condition evaluates to `true`.

Only the current entry's choices are rendered.

---

# Conditional choice syntax shorthand

Allow authoring shorthand conceptually like:

```text
{{If: "Door Found" == true}} C
```

or equivalent if the current choice editor already uses structured fields.

The structured persisted choice condition remains the source of truth.

Do not persist only raw text syntax.

---

# Editor: choice condition UI

Extend each Choice row with an optional condition.

Suggested UI:

```text
Choice text:
[ Open the hidden door                         ]

Target:
[ Act I / Chapter 3 / Hall / 7B ]

Condition:
[ Door Found ▼ ] [ == ▼ ] [ true ▼ ]

[Remove condition]
```

When no condition exists:

```text
[+ Add condition]
```

or:

```text
Condition: [ Always ]
```

---

# Reusable ConditionEditor control

Build a reusable editor component/view model for conditions.

Suggested UI for Integer:

```text
Variable: [ Queen Tokens ▼ ]
Operator: [ >            ▼ ]
Value:    [ 3              ]
```

Suggested UI for Boolean:

```text
Variable: [ Door Found ▼ ]
Operator: [ ==         ▼ ]
Value:    [ true       ▼ ]
```

The same reusable condition editor should be used by:

- Choice conditions
- Redirect conditions
- any structured conditional-content tooling added later

Do not duplicate type-specific condition editing logic.

---

# ConditionEditor behavior

After a variable is selected:

## Integer variable

Offer only:

```text
==
!=
>
>=
<
<=
```

with integer input.

## Boolean variable

Offer only:

```text
==
!=
```

with `true/false` selector.

Changing the selected variable from one type to another must reset incompatible operator/value draft state safely.

---

# Conditional prose

Support conditionally visible text blocks inside an Entry's prose.

Use an explicit block syntax.

Recommended:

```text
Normal paragraph.

{{If: "Door Found" == true}}

The hidden door you discovered earlier is still standing open.

Beyond it is a narrow staircase.

{{EndIf}}

Another normal paragraph.
```

Do not try to infer where a conditional block ends.

`{{EndIf}}` is required.

---

# Conditional prose semantics

All paragraphs inside the `If` block are visible only if the condition evaluates to `true` at the moment the entry is visited.

If the condition evaluates to `false`, those paragraphs are not included in that visit's visible transcript.

---

# Conditional prose must not change retroactively

This is a critical invariant.

Example:

```text
At Entry A:
Queen Tokens = 2
```

A contains:

```text
{{If: "Queen Tokens" > 3}}

The Queen recognizes your influence.

{{EndIf}}
```

The paragraph is hidden when A is visited.

Later, Entry B changes:

```text
Queen Tokens += 5
```

Current value is now 7.

The previously visited A MUST NOT suddenly show:

```text
The Queen recognizes your influence.
```

The past transcript is frozen according to the state at the time of the visit.

---

# EntryVisit concept

To preserve historical rendering semantics, introduce an explicit `EntryVisit` model.

A suitable shape is approximately:

```csharp
public sealed record EntryVisit(
    NavigationIntent Intent,
    Entry Entry,
    GameState StateBefore,
    GameState StateAfter,
    ImmutableArray<Paragraph> VisibleParagraphs);
```

The exact shape may differ.

Important concepts to preserve:

- which navigation target was requested
- which Entry was finally resolved after redirects
- state before entry execution
- state after entry execution
- the prose visible for that visit

Optionally include:

```csharp
ImmutableArray<EntryId> RedirectTrace
```

for diagnostics.

---

# ReadingFrame change

Prefer evolving:

```csharp
ReadingFrame(
    ImmutableArray<Entry> Trail,
    GameState State)
```

toward:

```csharp
ReadingFrame(
    ImmutableArray<EntryVisit> Trail,
    GameState State)
```

The transcript should become:

```csharp
Trail.SelectMany(visit => visit.VisibleParagraphs)
```

Do NOT render old entries by re-evaluating their conditions against the current state.

---

# Conditional paragraph persistence model

For the first iteration, do not require a recursive rich content AST.

A practical model is:

```csharp
public sealed record Paragraph(
    string Text,
    Option<Condition> Condition);
```

When parsing:

```text
{{If: condition}}

Paragraph A

Paragraph B

{{EndIf}}
```

both paragraphs become associated with the same Condition.

This means:

- no nested `If` blocks in this iteration
- each persisted Paragraph has zero or one Condition

This is sufficient for the current requirement and integrates cleanly with the existing paragraph model.

---

# Nested conditions

Do NOT support nested conditional prose blocks yet.

Invalid:

```text
{{If: ...}}

paragraph

{{If: ...}}

nested paragraph

{{EndIf}}

{{EndIf}}
```

Return a clear authoring validation error.

The domain may later move to a recursive `ContentBlock` model if nested blocks are required.

---

# Conditional prose parser

Extend the existing prose parser.

It must recognize:

```text
{{If: CONDITION}}
...
{{EndIf}}
```

Behavior:

1. parse the condition
2. resolve the condition against StateVariable definitions
3. attach the resolved Condition to all paragraphs inside the block
4. do not persist `{{If...}}` or `{{EndIf}}` as visible prose

The parser must preserve ordinary paragraph ordering.

---

# Conditional prose authoring round-trip

Unlike `{{State: ...}}` directives, conditional prose markup has positional meaning.

Therefore it is acceptable and preferable for the editor to preserve/reconstruct the conditional block markup when editing prose.

The editor may round-trip:

```text
{{If: "Door Found" == true}}

...
{{EndIf}}
```

because it describes prose structure.

This differs intentionally from State directives, whose structured state operations remain canonical and need not be reinserted into prose.

---

# Conditional prose formatting

Provide canonical formatting.

Example:

```text
{{If: "Door Found" == true}}

Conditional paragraph one.

Conditional paragraph two.

{{EndIf}}
```

Use consistent spacing and blank lines.

---

# Conditional choice evaluation

For the current resolved Entry:

```text
Entry.StateOperations
        |
        v
StateAfter
        |
        v
evaluate Choice.Condition
```

Only choices whose conditions evaluate to `true` are exposed to the reader UI.

Always-visible choices remain unchanged.

---

# Redirect rules

Allow each Entry to define zero or more ordered Redirect rules.

Domain model:

```csharp
public sealed record RedirectRule(
    Condition Condition,
    EntryId Target);
```

Extend Entry:

```csharp
public sealed record Entry(
    EntryId Id,
    ImmutableArray<Paragraph> Paragraphs,
    ImmutableArray<Choice> Choices,
    ImmutableArray<StateOperation> StateOperations,
    ImmutableArray<RedirectRule> Redirects);
```

Preserve rule ordering via `Ordinal`.

---

# Redirect semantics

Evaluate Redirect rules in order.

The first matching rule wins.

Example:

```text
1. If Queen Tokens > 5
      -> Entry C

2. If Door Found == true
      -> Entry B
```

If both conditions are true:

```text
Entry C
```

wins because it appears first.

If no rules match:

```text
requested Entry
```

is used normally.

---

# Redirect syntax shorthand

Support syntax approximately like:

```text
{{Redirect: "Act I/Chapter 2/Library/4B" If: "Door Found" == true}}
```

or, if the current Entry ID parser supports a shorter unambiguous form:

```text
{{Redirect: "4B" If: "Door Found" == true}}
```

The structured RedirectRule is the canonical persisted form.

The inline syntax is an authoring shorthand.

---

# Redirect placement

Redirect shorthand directives should be accepted only at the beginning of the Entry authoring text before normal prose.

Example:

```text
{{Redirect: "4C" If: "Queen Tokens" > 5}}
{{Redirect: "4B" If: "Door Found" == true}}

Normal prose begins here.
```

This makes routing semantics explicit.

If a Redirect directive is found after visible prose begins, report a clear authoring validation error.

---

# Editor: Redirect rules UI

Add a Redirects section.

Suggested UI:

```text
Redirects

1.
If [ Queen Tokens ▼ ] [ >  ▼ ] [ 5 ]
Redirect to [ Act I / Chapter 2 / Library / 4C ]

2.
If [ Door Found ▼ ] [ == ▼ ] [ true ]
Redirect to [ Act I / Chapter 2 / Library / 4B ]

[Move Up] [Move Down] [Remove]

[+ Add redirect]
```

Use the shared ConditionEditor.

Use the existing target Entry picker.

---

# Redirect target rules

Redirect target must:

- refer to an existing Entry
- use the normal stable EntryId structure
- support placeholder creation if the existing editor already supports placeholder targets

Do not silently persist broken redirect targets.

---

# Redirect resolution

Implement a resolver conceptually like:

```csharp
public static async Task<Result<ResolvedEntry, NavigationError>>
    ResolveEntry(
        EntryId requested,
        GameState state,
        IEntrySource entries,
        CancellationToken cancellationToken);
```

The exact division between pure and impure code may differ because loading Entries is I/O.

Preferred structure:

```text
load Entry
    |
    v
purely inspect redirects
    |
    +-- no match -> resolved
    |
    +-- match -> load target Entry
                   |
                   v
               repeat
```

Keep condition evaluation itself pure.

---

# Redirect chains

Support chained redirects.

Example:

```text
B -> C -> D
```

where:

```text
B redirects to C
C redirects to D
```

Only D becomes the actual `EntryVisit`.

B and C:

- are not added to transcript
- do not execute state operations
- do not expose choices
- do not become navigable Back-history visits

They are routing nodes only.

---

# Redirect cycle detection

Cycle detection is mandatory.

Example:

```text
A -> B
B -> C
C -> A
```

The resolver must detect this deterministically.

Use a visited Entry ID set, conceptually:

```csharp
ImmutableHashSet<EntryId> Visited;
```

If a target is encountered twice:

```text
RedirectCycleDetected
```

Return an explicit navigation error.

Do NOT rely only on an arbitrary maximum redirect depth.

A defensive maximum depth may also exist, but it must not replace actual cycle detection.

---

# Redirect trace

For diagnostics, `ResolvedEntry` or `EntryVisit` may retain:

```text
Requested: B
Redirect trace: B -> C -> D
Resolved: D
```

This is useful for:

- debugging
- editor preview
- validation diagnostics
- future logging

Do not expose the redirect trace to the player UI by default.

---

# NavigationIntent

Forward history should preserve the original navigation request rather than only the resolved target.

Suggested:

```csharp
public sealed record NavigationIntent(
    EntryId RequestedTarget);
```

Example:

```text
A choice requests B
B redirects to C
```

The visit is resolved to C, but the intent remains:

```text
RequestedTarget = B
```

---

# Forward semantics with redirects

After Back, Forward should replay the original navigation intent.

Example:

```text
A
choice -> B
B redirects -> C
```

The visible story history is:

```text
A -> C
```

After Back to A, Forward should:

```text
request B again
    |
    v
resolve redirects again
    |
    v
C
```

This is preferred over blindly restoring an old resolved target snapshot.

It keeps Forward semantics equivalent to re-playing the navigation decision.

---

# Back history semantics with redirects

Redirect-only Entries are not visits.

Example:

```text
A
  choice -> B
             redirect -> C
```

Visible history:

```text
A -> C
```

Back from C must return directly to A.

B must not appear in Back history.

---

# Full entry-enter pipeline

The final pipeline should conceptually be:

```text
NavigationIntent
       |
       v
Load requested Entry
       |
       v
Resolve Redirect chain
using StateBefore
       |
       v
Resolved Entry
       |
       v
Apply Entry.StateOperations
       |
       v
StateAfter
       |
       +-------------------------+
       |                         |
       v                         v
Resolve visible prose      Resolve choices
using StateAfter           using StateAfter
       |                         |
       v                         v
VisibleParagraphs          AvailableChoices
       |
       +------------+
                    |
                    v
                EntryVisit
```

Most logic besides Entry loading should be pure.

---

# Persistence: conditional paragraphs

Extend Paragraph persistence with optional Condition data.

Do not persist only raw condition strings.

The exact relational representation may vary.

A pragmatic schema can use a reusable Conditions table.

---

# Persistence: reusable Conditions model

Because conditions are reused by:

- paragraphs
- choices
- redirects

prefer one reusable persistence model.

Possible logical schema:

```text
Conditions
----------
Id
VariableId
ConditionType
Operator
IntegerValue
BooleanValue
```

Examples:

## Integer

```text
ConditionType = Integer
Operator = GreaterThan
IntegerValue = 3
BooleanValue = NULL
```

## Boolean

```text
ConditionType = Boolean
Operator = Equal
IntegerValue = NULL
BooleanValue = true
```

Foreign key:

```text
VariableId -> StateVariables
```

Use stable IDs if practical.

---

# Condition ownership / lifetime

A Condition used by one authoring construct may either:

1. be persisted as an owned dependent row
2. be referenced via a reusable Condition row

Prefer the simplest model consistent with the current EF architecture.

Do NOT introduce condition deduplication or shared-condition identity merely to save rows.

Two identical authoring conditions may remain two separate persistence records.

---

# Paragraph condition persistence

Paragraph rows may gain an optional:

```text
ConditionId
```

or equivalent owned condition relationship.

No condition means always visible.

---

# Choice condition persistence

Choice rows may gain an optional:

```text
ConditionId
```

No condition means always visible.

---

# Redirect persistence

Add:

```text
RedirectRules
-------------
SourceAct
SourceChapter
SourceScene
SourceEntryCode
Ordinal
TargetAct
TargetChapter
TargetScene
TargetEntryCode
ConditionId
```

Requirements:

- ordered
- source Entry FK
- target Entry FK
- Condition required
- target delete restricted if referenced
- source delete cascades its redirect rules

---

# EF Core mapping

Use explicit `IEntityTypeConfiguration<T>`.

Add mappings for:

- Condition persistence
- optional Paragraph condition
- optional Choice condition
- Redirect rules

Do not leak EF entities into Domain/Application.

Use migrations.

---

# Migration strategy

Create a non-destructive migration based on the actual repository state.

Existing:

- Entries
- Paragraphs
- Choices
- StateVariables
- StateOperations

must remain intact.

Old Paragraphs and Choices simply have no Condition.

Old Entries simply have zero Redirect rules.

Do not recreate user databases from scratch.

---

# Editor prose parsing

The prose parser now needs to recognize:

```text
{{If: CONDITION}}
{{EndIf}}
```

as structural markup.

It must continue to coexist correctly with existing State shorthand directives.

Recommended rules:

- Redirect directives: only before prose begins
- State directives: standalone directives according to existing behavior
- If/EndIf: prose structural blocks
- nested If blocks: not supported in this iteration

The parser must produce clear validation errors for malformed structure.

---

# Malformed conditional prose errors

Detect at minimum:

```text
{{EndIf}} without matching {{If}}
missing {{EndIf}}
nested {{If}}
invalid condition syntax
unknown condition variable
condition type mismatch
```

Do not silently ignore malformed markup.

---

# Interaction with State directives

Example:

```text
{{State: "Queen Tokens" += 1}}

{{If: "Queen Tokens" > 3}}

The Queen smiles.

{{EndIf}}
```

The existing State directive remains a structured StateOperation.

The conditional prose evaluates using StateAfter, so the `+1` operation contributes to the condition.

The state directive itself is not visible prose.

---

# Editor preview state

Conditional authoring requires previewing Entries under arbitrary runtime state.

Add a Preview State panel or equivalent.

Suggested:

```text
Preview State

Queen Tokens    [ 5     ]
Door Found      [ true  ]
Has Met Queen   [ false ]
```

Default values should come from variable initial values.

Allow the author to override them temporarily for preview.

Preview state changes are not persisted.

---

# Preview behavior

Preview should:

1. use the selected Preview State as StateBefore
2. evaluate Redirect rules
3. if the current Entry redirects, show the resolved target or clearly indicate redirect behavior
4. apply current Entry state operations
5. evaluate conditional prose
6. evaluate conditional choices
7. display the resulting player-facing view

Preview must work without saving the current draft first where practical.

---

# Preview redirect behavior

When previewing an Entry with an active redirect, show useful authoring information such as:

```text
This entry redirects to:

Act I / Chapter 2 / Library / 4B

Condition:
Door Found == true
```

Optionally allow opening the target Entry.

Do not silently show unrelated prose from the source Entry if redirect wins.

---

# Whole-gamebook validation

Extend the existing validator.

Add at minimum:

```text
CONDITION_VARIABLE_NOT_FOUND
CONDITION_TYPE_MISMATCH
INVALID_CONDITION_OPERATOR
INVALID_CONDITION_SYNTAX
REDIRECT_TARGET_NOT_FOUND
REDIRECT_CYCLE
```

Also consider:

```text
POTENTIAL_REDIRECT_CYCLE
```

if static analysis cannot prove whether the cycle is runtime-reachable.

---

# Redirect cycle validation

Runtime cycle detection is mandatory regardless of static validation.

Whole-gamebook validation should additionally detect obvious static redirect cycles where possible.

For example:

```text
A -> B
B -> A
```

may be reported as:

```text
POTENTIAL_REDIRECT_CYCLE
```

if conditional reachability cannot be proven.

Do not reject all graph cycles in ordinary Choices.

Choice cycles are valid gamebook structure.

Only redirect routing cycles are relevant here.

---

# Reader UI

No major new reader controls are required.

Reader behavior changes:

- transcript contains frozen visit-specific visible prose
- choices are filtered by current EntryVisit state
- redirects are invisible routing
- Back/Forward respects NavigationIntent and EntryVisit semantics

Do not display raw condition markup.

---

# EntryVisit and current choices

`VisibleParagraphs` should be snapshotted at visit creation.

Choices do not need to be permanently snapshotted for historical transcript because only the current Entry's choices are displayed.

However, for deterministic Back behavior, the current visit's `StateAfter` must be sufficient to re-evaluate the same choices.

Optionally snapshot available choices if that simplifies the current architecture.

---

# Error handling

Extend functional error models as needed.

Possible examples:

```csharp
public sealed record ConditionVariableNotFound(...)
    : NavigationError;

public sealed record ConditionTypeMismatch(...)
    : NavigationError;

public sealed record InvalidCondition(...)
    : EditorErrorBase;

public sealed record RedirectTargetNotFound(...)
    : NavigationError;

public sealed record RedirectCycleDetected(
    ImmutableArray<EntryId> Trace)
    : NavigationError;
```

Reuse existing error abstractions where sensible.

Do not expose EF/SQLite exceptions outside Infrastructure.

---

# Logging

If logging exists:

- log redirect cycles at Warning/Error as appropriate
- Debug-level redirect trace logging is acceptable
- do not log every condition evaluation at Information
- keep logging out of pure condition functions
- do not log full prose unnecessarily

---

# Rx

Do not introduce Rx.

Conditions, redirects, and Entry resolution are deterministic state transitions.

---

# Testing strategy

Add comprehensive tests.

---

# Condition parser tests

Integer valid:

```text
"Queen Tokens" > 3
"Queen Tokens" >= 3
"Queen Tokens" < 3
"Queen Tokens" <= 3
"Queen Tokens" == 3
"Queen Tokens" != 3
```

Boolean valid:

```text
"Door Found" == true
"Door Found" != false
```

Invalid:

```text
Queen Tokens > 3
"Queen Tokens" === 3
"Door Found" > true
"Door Found" == maybe
"Queen Tokens" == true
```

Also test:

- whitespace
- Unicode names
- case-insensitive variable resolution
- missing variable
- type mismatch
- malformed literals

---

# Condition evaluator tests

Integer:

```text
5 > 3   -> true
5 >= 5  -> true
5 < 3   -> false
5 == 5  -> true
5 != 5  -> false
```

Boolean:

```text
true == true    -> true
true != false   -> true
false == true   -> false
```

Test missing state and type mismatch errors.

---

# Conditional prose parser tests

Test:

- one conditional block
- multiple sequential conditional blocks
- ordinary paragraphs before/after
- multiple paragraphs inside block
- missing EndIf
- orphan EndIf
- nested If rejected
- invalid condition rejected
- unknown variable rejected
- type mismatch rejected

---

# Conditional prose runtime tests

Test:

- true condition includes paragraphs
- false condition excludes paragraphs
- later state changes do NOT alter previous visit prose
- Back restores previous visible prose exactly
- Forward recreates deterministic visible prose

---

# Conditional choice tests

Test:

- no condition always visible
- true Integer condition visible
- false Integer condition hidden
- true Boolean condition visible
- false Boolean condition hidden
- post-entry state operations affect choice visibility

---

# Redirect tests

Test:

## No redirect

Requested Entry remains final.

## Matching redirect

Requested B redirects to C.

Only C is visited.

## Multiple rules

First matching rule wins.

## No matching rule

Source Entry is visited normally.

## Redirect chain

```text
B -> C -> D
```

resolves to D.

Only D executes state operations.

## Redirect cycle

```text
A -> B -> A
```

returns `RedirectCycleDetected`.

## Redirect uses StateBefore

A StateOperation on the source Entry does not affect its own redirect decision.

## Resolved Entry operations

Only final Entry state operations execute.

---

# Back/Forward redirect tests

Given:

```text
A
choice -> B
B redirects -> C
```

Test:

- current visible trail is A -> C
- Back from C returns A
- B is not Back history
- Forward replays request for B
- redirect resolves again to C

Also test branching after Back clears old Forward intent.

---

# EntryVisit tests

Verify:

- Intent stores requested target
- Entry stores resolved target
- StateBefore is pre-entry state
- StateAfter reflects resolved Entry operations
- VisibleParagraphs are frozen
- RedirectTrace is correct if implemented

---

# Editor condition control tests

Test:

- Integer variable exposes Integer operators
- Boolean variable exposes Boolean operators
- changing variable type resets invalid draft operator/value
- condition can be removed
- structured condition converts to Domain Condition

---

# Editor redirect tests

Test:

- add rule
- remove rule
- reorder rules
- first-rule ordering preserved
- target picker works
- missing target blocked
- condition editor reused
- dirty state tracks redirect changes

---

# Preview tests

Test:

- preview state defaults to initial values
- Integer preview value override
- Boolean preview value override
- conditional prose responds to Preview State
- conditional choice responds to Preview State
- redirect responds to Preview State
- preview changes are not persisted

---

# EF Core integration tests

Use real SQLite.

Test:

- migration creates condition persistence
- paragraph optional condition round-trip
- choice optional condition round-trip
- redirect rule round-trip
- redirect order preserved
- condition variable FK
- redirect target FK
- deleting referenced variable restricted
- deleting referenced redirect target handled according to configured rule
- malformed typed condition payload prevented where practical
- Entry reconstruction returns correct Conditions
- Unicode variable names

Do NOT use EF Core InMemory provider as a substitute for relational behavior.

---

# Implementation order

## Phase 1 — Shared condition domain

Create:

- Condition hierarchy
- comparison enums
- parser AST
- condition parser
- variable resolver
- pure evaluator
- tests

## Phase 2 — Conditional choices

Extend:

- Choice
- persistence
- editor Choice condition UI
- reader filtering
- tests

This is the smallest vertical slice for proving the condition engine.

## Phase 3 — EntryVisit model

Introduce:

- NavigationIntent
- EntryVisit
- frozen VisibleParagraphs
- ReadingFrame visit trail
- Back/Forward adaptation
- tests

Do this before conditional prose runtime support.

## Phase 4 — Conditional prose

Add:

- If/EndIf parser
- paragraph conditions
- persistence
- editor round-trip
- reader visit-time evaluation
- tests

## Phase 5 — Redirects

Add:

- RedirectRule
- persistence
- editor UI
- redirect syntax shorthand
- resolver
- redirect chains
- cycle detection
- tests

## Phase 6 — Forward intent replay

Ensure Forward stores/replays:

```text
NavigationIntent
```

rather than only resolved target state.

Add redirect-specific navigation tests.

## Phase 7 — Preview State

Add:

- typed preview state editor
- conditional prose preview
- conditional choice preview
- redirect preview

## Phase 8 — Whole-gamebook validation

Add:

- condition variable/type validation
- malformed condition diagnostics
- missing redirect target
- redirect-cycle diagnostics

## Phase 9 — Cleanup

Review:

- shared condition logic
- no duplicate parsers
- visit semantics
- history correctness
- EF leakage
- immutable Domain state
- error handling
- migration safety
- test coverage
- naming

Do not introduce new frameworks during cleanup.

---

# First deliverable

Before editing files, inspect the repository and produce a short implementation plan covering:

1. current Reader navigation/history representation
2. how `EntryVisit` will integrate with the current model
3. current State variable implementation
4. Condition Domain model
5. parser/resolver design
6. conditional Choice integration
7. conditional prose parsing strategy
8. prose historical snapshot strategy
9. RedirectRule model
10. redirect resolution algorithm
11. cycle detection
12. NavigationIntent / Forward replay strategy
13. EF Core schema/migration changes
14. editor reusable ConditionEditor design
15. preview-state design
16. validation changes
17. test plan
18. any ambiguity found in the current implementation

Do not ask for confirmation unless a requirement genuinely blocks implementation.

Run build and tests after every meaningful phase.

Do not knowingly leave the solution broken between phases.

---

# Definition of Done

The feature is complete when:

1. the solution builds cleanly
2. all automated tests pass
3. existing databases migrate without data loss
4. one shared Condition engine exists
5. Integer comparisons support `== != > >= < <=`
6. Boolean comparisons support `== !=`
7. condition names resolve case-insensitively
8. Domain conditions use stable `StateVariableId`
9. condition type mismatches are explicit errors
10. conditional choices can be authored
11. conditional choices persist structurally
12. conditional choices are filtered at runtime
13. choice conditions use post-entry state
14. conditional prose supports `{{If: ...}}`
15. conditional prose requires `{{EndIf}}`
16. conditional blocks support multiple paragraphs
17. nested conditional prose is rejected in this iteration
18. conditional markup is not player-visible
19. prose visibility is evaluated at Entry visit time
20. previously rendered prose never changes retroactively
21. Reader history stores visit-specific visible prose
22. `EntryVisit` preserves state before/after
23. Back restores previous visit transcript and state
24. Forward remains deterministic
25. Entries can define ordered Redirect rules
26. Redirect rules persist structurally
27. first matching Redirect wins
28. Redirect conditions use pre-entry state
29. redirected-away Entries do not execute StateOperations
30. redirected-away Entries do not appear in transcript
31. redirected-away Entries do not appear in Back history
32. Redirect chains are supported
33. Redirect cycles are detected explicitly
34. Redirect target must exist
35. Forward replays original `NavigationIntent`
36. Forward re-resolves Redirect rules
37. branching after Back clears Forward
38. editor reuses one ConditionEditor component
39. Integer condition UI only exposes Integer operators
40. Boolean condition UI only exposes Boolean operators
41. editor supports Choice conditions
42. editor supports Redirect rules
43. editor supports Redirect rule ordering
44. editor supports conditional prose markup
45. editor validates malformed If/EndIf structure
46. editor provides Preview State
47. Preview State supports Integer variables
48. Preview State supports Boolean variables
49. Preview shows conditional prose correctly
50. Preview shows conditional choices correctly
51. Preview shows redirect behavior correctly
52. preview overrides are not persisted
53. whole-gamebook validation detects missing condition variables
54. validation detects condition type mismatch
55. validation detects missing Redirect targets
56. runtime detects Redirect cycles
57. migrations preserve existing Entries, Paragraphs, Choices, and State data
58. EF entities do not leak outside Infrastructure
59. condition evaluation remains pure
60. README documents condition syntax, If/EndIf blocks, conditional choices, Redirect syntax, evaluation order, and history semantics
