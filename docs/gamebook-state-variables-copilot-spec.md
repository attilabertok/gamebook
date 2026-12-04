# Task: Add typed persistent game state variables and entry state operations to the Gamebook reader and editor

Extend the existing Gamebook solution so that each gamebook database can define typed state variables.

This iteration must support two variable types:

- integer
- boolean

Every state variable has:

- a stable identifier
- a unique human-readable name
- a type
- an initial value of that type

Entries can define ordered state operations that modify those variables whenever the entry is entered.

The reader must track state as part of game navigation.

Back and Forward navigation must correctly restore/replay state so that the game state always corresponds to the currently active reading path.

The editor must allow authors to:

- define integer and boolean state variables
- choose a variable type when creating it
- define a correctly typed initial value
- rename variables safely
- edit initial values
- delete unused variables
- inspect variable usages
- add ordered state operations to entries
- use a simple inline authoring syntax as a shorthand for state operations

Do not implement min/max constraints, strings, enums, arithmetic expressions between variables, comparisons, conditional choices, or conditional prose yet.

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

The solution already uses:

- .NET 10
- modern C#
- Avalonia UI
- EF Core
- SQLite
- `Microsoft.EntityFrameworkCore.Sqlite`
- immutable domain state
- explicit application boundaries
- functional error handling with `Result<T, TError>` and `Option<T>`
- xUnit v3
- immutable reader/navigation state
- an editor with mutable draft state over immutable domain objects

Preserve the existing architecture.

---

# High-level design

Treat runtime game state as a deterministic function of:

```text
typed initial variable values
+
the ordered entries in the current reading trail
+
the ordered state operations on each visited entry
```

The reader must never attempt to "reverse" state operations when navigating Back.

Instead:

- Back restores a shorter reading trail
- runtime state is rebuilt from initial values by replaying the remaining trail

Forward must behave as re-entering the entry:

- the entry is appended to the trail again
- its state operations execute again

This is deliberately designed so future state operations do not need to be invertible.

---

# Scope of this iteration

Support these variable types:

```text
Integer
Boolean
```

Support these operations:

## Integer

```text
+= <non-negative integer>
-= <non-negative integer>
```

Examples:

```text
Queen Tokens += 2
Suspicion -= 1
```

## Boolean

```text
= true
= false
```

Examples:

```text
Has Met Queen = true
Door Is Open = false
```

Do NOT implement yet:

- integer minimum values
- integer maximum values
- clamping
- range checking
- integer direct assignment
- multiplication/division
- boolean toggle
- strings
- enums
- comparisons
- conditional state changes
- conditional choices
- conditional prose
- expressions referencing other variables

The domain representation should remain extensible enough to add these later.

---

# Domain: state variable identity

Introduce a stable identity for state variables.

Use a strongly typed ID, approximately:

```csharp
public readonly record struct StateVariableId(Guid Value);
```

Entry state operations must refer to variables by stable ID rather than human-readable name.

This allows safe rename operations.

---

# Domain: typed state variable definitions

Prefer a type-safe representation that makes an invalid variable definition difficult or impossible to construct.

A discriminated-union-like record hierarchy is preferred.

For example:

```csharp
public abstract record StateVariableDefinition(
    StateVariableId Id,
    string Name);

public sealed record IntegerStateVariableDefinition(
    StateVariableId Id,
    string Name,
    int InitialValue)
    : StateVariableDefinition(Id, Name);

public sealed record BooleanStateVariableDefinition(
    StateVariableId Id,
    string Name,
    bool InitialValue)
    : StateVariableDefinition(Id, Name);
```

A design using an explicit `StateVariableType` plus a typed value union is also acceptable if it preserves the same invariants.

Avoid a weak model such as:

```csharp
string Type;
object InitialValue;
```

Do not use `object` as the primary domain representation.

---

# Variable name rules

Variable names must:

- not be null
- not be empty
- not consist only of whitespace
- be unique within the gamebook

Treat uniqueness as case-insensitive.

Therefore these conflict:

```text
Queen Tokens
queen tokens
QUEEN TOKENS
```

Preserve the user's canonical display spelling.

---

# Variable type stability

For this iteration, a variable's type is immutable after creation.

An existing variable may be:

- renamed
- given a new initial value of the same type

but may NOT be changed from:

```text
Integer -> Boolean
```

or:

```text
Boolean -> Integer
```

Changing type can invalidate all existing operations and should be implemented later as an explicit refactoring operation if needed.

The editor should make the type read-only after the variable has been persisted.

---

# Domain: state values

Represent runtime values using a typed discriminated-union-like model.

For example:

```csharp
public abstract record StateValue;

public sealed record IntegerStateValue(int Value)
    : StateValue;

public sealed record BooleanStateValue(bool Value)
    : StateValue;
```

Avoid:

```csharp
ImmutableDictionary<StateVariableId, object>
```

and avoid stringly typed state values.

---

# Domain: state operations

Model state changes as explicit domain data.

Use a discriminated-union-like record hierarchy.

For this iteration:

```csharp
public abstract record StateOperation;

public sealed record AdjustIntegerState(
    StateVariableId Variable,
    int Delta)
    : StateOperation;

public sealed record SetBooleanState(
    StateVariableId Variable,
    bool Value)
    : StateOperation;
```

Examples:

```text
Queen Tokens += 2
```

becomes:

```csharp
new AdjustIntegerState(queenTokensId, +2)
```

```text
Queen Tokens -= 3
```

becomes:

```csharp
new AdjustIntegerState(queenTokensId, -3)
```

```text
Has Met Queen = true
```

becomes:

```csharp
new SetBooleanState(hasMetQueenId, true)
```

```text
Door Is Open = false
```

becomes:

```csharp
new SetBooleanState(doorIsOpenId, false)
```

Do not model boolean assignment as an integer operation.

Do not implement boolean toggle in this iteration.

---

# Operation/variable type compatibility

A state operation must be compatible with the target variable's declared type.

Valid:

```text
Integer variable + AdjustIntegerState
Boolean variable + SetBooleanState
```

Invalid:

```text
Boolean variable + AdjustIntegerState
Integer variable + SetBooleanState
```

Type mismatch must produce an explicit validation/application error rather than silently coercing a value.

---

# Entry changes

Extend `Entry` with ordered state operations.

Conceptually:

```csharp
public sealed record Entry(
    EntryId Id,
    ImmutableArray<Paragraph> Paragraphs,
    ImmutableArray<Choice> Choices,
    ImmutableArray<StateOperation> StateOperations);
```

Preserve operation ordering through `Ordinal`.

Ordering must remain deterministic even though some current operations happen to commute.

---

# Domain: game state

Represent runtime game state immutably.

Suggested model:

```csharp
public sealed record GameState(
    ImmutableDictionary<StateVariableId, StateValue> Values);
```

Provide pure functions approximately like:

```csharp
public static Result<GameState, StateEvaluationError> CreateInitialState(
    ImmutableArray<StateVariableDefinition> definitions);

public static Result<GameState, StateEvaluationError> Apply(
    GameState state,
    ImmutableDictionary<StateVariableId, StateVariableDefinition> definitions,
    StateOperation operation);

public static Result<GameState, StateEvaluationError> Apply(
    GameState state,
    ImmutableDictionary<StateVariableId, StateVariableDefinition> definitions,
    ImmutableArray<StateOperation> operations);
```

The exact API may differ.

Important requirements:

- immutable input/output
- no hidden global state
- no database access
- deterministic results
- explicit type validation
- independently unit testable

If the current functional infrastructure makes a non-`Result` API cleaner while invalid persisted states are guaranteed elsewhere, that is acceptable, but type mismatches must never silently succeed.

---

# Initial state

Initial runtime state is created from typed variable definitions.

Example:

```text
Queen Tokens     Integer  0
Suspicion        Integer  5
Has Met Queen    Boolean  false
Door Is Open     Boolean  true
```

produces logically:

```text
Queen Tokens  -> IntegerStateValue(0)
Suspicion     -> IntegerStateValue(5)
Has Met Queen -> BooleanStateValue(false)
Door Is Open  -> BooleanStateValue(true)
```

The starting entry is then entered normally, including its state operations.

Example:

```text
Initial Queen Tokens = 3
Initial Has Met Queen = false

Starting entry:
Queen Tokens += 2
Has Met Queen = true
```

results in:

```text
Queen Tokens = 5
Has Met Queen = true
```

after the game starts.

---

# State evaluation invariant

The key invariant is:

> Current runtime state equals the result of applying every visited entry's ordered state operations to the typed initial state, in reading-trail order.

Conceptually:

```text
InitialState
    |> Apply(entry1.StateOperations)
    |> Apply(entry2.StateOperations)
    |> Apply(entry3.StateOperations)
```

The exact implementation may cache derived state, but behavior must be equivalent to replay.

---

# Integer operation semantics

Integer operations apply only to integer variables.

Examples:

```text
Current Queen Tokens = 3
Queen Tokens += 2
Result = 5
```

and:

```text
Current Queen Tokens = 3
Queen Tokens -= 2
Result = 1
```

No min/max checking is required in this iteration.

No explicit overflow policy is required beyond normal safe integer handling already used by the codebase.

Do not silently convert a boolean value to an integer.

---

# Boolean operation semantics

Boolean operations apply only to boolean variables.

Examples:

```text
Current Has Met Queen = false
Has Met Queen = true
Result = true
```

and:

```text
Current Door Is Open = true
Door Is Open = false
Result = false
```

Reassigning the same value is valid:

```text
Has Met Queen = true
Has Met Queen = true
```

The second operation leaves the value `true`.

Do not implement toggle semantics.

---

# Repeated entry visits

State operations execute every time an entry is entered.

Example:

```text
Initial Queen Tokens = 0
Initial Has Met Queen = false

A:
    Queen Tokens += 1
    Has Met Queen = true

B:
    no state operations
```

Navigation:

```text
A -> B -> A
```

must yield:

```text
after first A:
    Queen Tokens = 1
    Has Met Queen = true

after B:
    Queen Tokens = 1
    Has Met Queen = true

after second A:
    Queen Tokens = 2
    Has Met Queen = true
```

Do not deduplicate operations based on entry identity.

---

# Reader navigation semantics

State must participate in navigation behavior.

---

# Forward navigation into a new entry

When following a choice:

1. load the target entry
2. append it to the current trail
3. apply its ordered state operations
4. make the resulting frame current
5. clear the abandoned Forward branch

Example:

```text
Initial:
Queen Tokens = 0
Has Key = false

A:
Queen Tokens += 1

B:
Has Key = true

C:
Queen Tokens += 2
```

Navigation:

```text
A -> B -> C
```

produces:

```text
Queen Tokens = 3
Has Key = true
```

---

# Back navigation

Back must restore the runtime state corresponding to the previous trail.

Do NOT attempt to invert operations.

Example:

```text
Initial:
Queen Tokens = 0
Has Key = false

A:
Queen Tokens += 1

B:
Has Key = true

C:
Queen Tokens += 2
```

Current:

```text
Trail:
A -> B -> C

State:
Queen Tokens = 3
Has Key = true
```

Back to B:

```text
Trail:
A -> B

State:
Queen Tokens = 1
Has Key = true
```

Back again to A:

```text
Trail:
A

State:
Queen Tokens = 1
Has Key = false
```

The boolean assignment on B disappears naturally because B is no longer in the active trail.

This must be achieved by replay/rebuild or an equivalent snapshot known to obey the same invariant.

---

# Forward navigation

Forward behaves as re-entering the stored entry.

From:

```text
A
```

Forward into B must execute:

```text
Has Key = true
```

again.

Forward into C must execute C's operations again.

Do not implement Forward as an opaque stale-state replacement that bypasses entry operation semantics.

---

# Branching after Back

Given:

```text
A -> B -> C
```

then Back to B and navigate to D:

```text
A -> B -> D
```

Forward must be cleared.

Current runtime state must include only operations from:

```text
A
B
D
```

C must no longer affect any integer or boolean state.

---

# Restart / Home

Restart must:

1. preserve the existing confirmation behavior
2. reset the trail to the starting entry
3. clear Back/Forward history
4. recreate every variable from its typed initial value
5. execute the starting entry's state operations

State after Restart must equal a fresh game start.

---

# ReadingFrame / ReaderState integration

A valid representation is:

```csharp
public sealed record ReadingFrame(
    ImmutableArray<Entry> Trail,
    GameState State);
```

with the invariant:

```text
State == EvaluateState(definitions, Trail)
```

If state is cached in the frame, every transition must preserve this invariant.

A helper such as:

```csharp
public static Result<ReadingFrame, StateEvaluationError> RebuildFrame(
    ImmutableArray<StateVariableDefinition> definitions,
    ImmutableArray<Entry> trail);
```

is appropriate.

Appending a newly loaded entry may apply only its operations incrementally.

Back may rebuild state from the shortened trail.

Do not refactor existing navigation-history representation merely for aesthetics if it already works.

Behavior matters more than the exact stack representation.

---

# Gamebook definition loading

The reader now needs gamebook-level metadata containing typed variable definitions.

Conceptually:

```csharp
public sealed record GamebookDefinition(
    EntryId StartingEntry,
    ImmutableArray<StateVariableDefinition> StateVariables);
```

If starting-entry configuration already exists elsewhere, integrate rather than duplicate it.

Load all variable definitions before initializing runtime state.

---

# Persistence schema

Extend the EF Core/SQLite schema to persist typed variables and typed operations.

Do not use one opaque JSON/string column as the primary relational representation.

---

# StateVariables table

Logical schema:

```text
StateVariables
--------------
Id
Name
ValueType
InitialIntegerValue
InitialBooleanValue
```

Suggested semantics:

```text
Id                  stable variable ID
Name                human-readable unique name
ValueType           Integer | Boolean
InitialIntegerValue nullable integer
InitialBooleanValue nullable boolean
```

For an Integer variable:

```text
ValueType = Integer
InitialIntegerValue = <value>
InitialBooleanValue = NULL
```

For a Boolean variable:

```text
ValueType = Boolean
InitialIntegerValue = NULL
InitialBooleanValue = <true/false>
```

Requirements:

- primary key on `Id`
- name required
- case-insensitive unique variable name
- type required
- exactly one initial-value column populated consistently with `ValueType`
- stable IDs

Use an EF Core check constraint if practical.

SQLite may physically store booleans as integers; that provider detail must not leak into Domain.

---

# EntryStateOperations table

Logical schema:

```text
EntryStateOperations
--------------------
Act
Chapter
Scene
EntryCode
Ordinal
VariableId
OperationType
IntegerDelta
BooleanValue
```

Operation examples:

## Integer adjustment

```text
OperationType = AdjustInteger
IntegerDelta = +2 or -2
BooleanValue = NULL
```

## Boolean assignment

```text
OperationType = SetBoolean
IntegerDelta = NULL
BooleanValue = true or false
```

Requirements:

- ordered by `Ordinal`
- FK to Entry
- FK to StateVariable
- operation type required
- exactly the relevant operation payload populated
- deleting an Entry may cascade-delete its own state operations
- deleting a referenced variable must be restricted

Use check constraints if practical.

Do NOT cascade-delete state operations when deleting a variable.

---

# EF Core entities and configuration

Infrastructure may define mutable persistence entities.

Use explicit `IEntityTypeConfiguration<T>` mappings.

Configure:

- keys
- required fields
- enum/type conversion
- indexes
- case-insensitive variable-name uniqueness
- composite Entry foreign key
- StateVariable foreign key
- delete behavior
- nullable typed payload columns
- useful check constraints
- operation ordinals

Do not leak EF entities outside Infrastructure.

---

# Migration strategy

Create a non-destructive EF Core migration based on the repository's actual current migration state.

The repository may be in either of these situations:

1. the previous integer-only state-variable migration has not yet been implemented
2. an integer-only implementation/migration already exists

Inspect the repository first.

If no state tables exist yet:

- create the typed schema directly

If integer-only state tables already exist:

- evolve them non-destructively
- existing variables become `Integer`
- existing initial integer values are preserved
- existing adjustments become `AdjustInteger`
- existing deltas are preserved

Do not drop and recreate user data merely to add boolean support.

Existing gamebooks from before state support must remain valid with zero variables and zero state operations.

---

# Entry loading

The EF Core entry loader must reconstruct:

```text
Entry
    |
    +-- Paragraphs
    +-- Choices
    +-- Typed StateOperations
```

State operations must:

- load in `Ordinal` order
- map persistence variable ID to `StateVariableId`
- materialize as the correct operation subtype
- reject/report malformed persisted type combinations

Use `AsNoTracking()` for reader queries.

Avoid N+1 behavior.

---

# Editor: state variable management

Add or extend a State Variables editor.

Suggested layout:

```text
┌─ State Variables ─────────────────────────────────────────────────┐
│                                                                  │
│ Name                  Type       Initial value                    │
│ ---------------------------------------------------------------- │
│ Queen Tokens          Integer    [ 0     ]               [Delete]│
│ Has Met Queen         Boolean    [ false ▼]              [Delete]│
│ Suspicion             Integer    [ 5     ]               [Delete]│
│ Door Is Open          Boolean    [ true  ▼]              [Delete]│
│                                                                  │
│ [+ Add variable]                                               │
│                                                                  │
│                                                 [Close]           │
└──────────────────────────────────────────────────────────────────┘
```

Support:

- list variables
- show type
- add variable
- rename variable
- edit typed initial value
- inspect usages
- delete unused variable

---

# Adding variables

New-variable UI should include:

```text
Name:          [ Queen Tokens ]
Type:          [ Integer ▼     ]
Initial value: [ 0             ]
```

or:

```text
Name:          [ Has Met Queen ]
Type:          [ Boolean ▼     ]
Initial value: [ false ▼       ]
```

For Boolean initial values, prefer a checkbox, toggle, or `true/false` selector rather than a free-form text field.

For Integer initial values, use an integer-compatible input.

Validate:

- name required
- name case-insensitively unique
- type required
- initial value valid for the selected type

---

# Editing existing variables

For existing variables:

- Name is editable
- Initial value is editable
- Type is read-only

Renaming preserves the stable ID.

Changing an initial boolean value must accept only:

```text
true
false
```

Changing an initial integer value must accept a valid integer.

---

# Deleting variables

Before deletion:

1. query all entry state operations referencing the variable
2. if usages exist, block deletion
3. show usages

Example:

```text
Cannot delete variable "Has Met Queen".

It is used by 3 entries:

Act I / Chapter 2 / Library / 4A
Act I / Chapter 3 / Hall / 7B
Act II / Chapter 1 / Garden / 9

[Open usage] [Close]
```

Do not cascade-delete usages.

---

# Variable usage model

Use an application DTO/value that can describe typed usages.

For example:

```csharp
public sealed record StateVariableUsage(
    EntryId Entry,
    int Ordinal,
    StateOperation Operation);
```

This should be useful for:

- delete validation
- usage browser
- diagnostics
- future refactoring tools

---

# Editor: entry State Changes

Extend the existing State Changes section so it adapts to variable type.

Suggested examples:

```text
State Changes
┌───────────────────────────────────────────────────────────────┐
│ Queen Tokens       +=       2               ↑ ↓  Remove     │
│ Has Met Queen       =       true            ↑ ↓  Remove     │
│ Suspicion          -=       1               ↑ ↓  Remove     │
│ Door Is Open        =       false           ↑ ↓  Remove     │
└───────────────────────────────────────────────────────────────┘
[+ Add state change]
```

Each row must:

- select a variable
- inspect its type
- present only operations valid for that type
- edit the correctly typed operand
- move up/down
- remove

---

# Structured operation editor behavior

## Integer variable selected

Show:

```text
Operator: += | -=
Amount: non-negative integer
```

## Boolean variable selected

Show:

```text
Operator: =
Value: true | false
```

Do not expose:

```text
+=
-=
```

for Boolean variables.

Do not expose:

```text
= true
= false
```

for Integer variables in this iteration.

If the user changes the selected variable from one type to another while editing a draft row, reset or convert the operation draft safely rather than retaining an incompatible operand.

Prefer reset with an explicit default.

---

# State operation draft model

Use mutable editor draft state.

Do not use `object` if avoidable.

A discriminated editor draft model is preferred.

For example:

```csharp
public abstract class StateOperationDraftViewModel
{
    public StateVariableDefinition? Variable { get; set; }
}

public sealed class IntegerStateOperationDraftViewModel
    : StateOperationDraftViewModel
{
    public IntegerAdjustmentOperator Operator { get; set; }
    public int Amount { get; set; }
}

public sealed class BooleanStateOperationDraftViewModel
    : StateOperationDraftViewModel
{
    public bool Value { get; set; }
}
```

An alternative single ViewModel with explicitly typed optional fields is acceptable if validation remains clear and invalid combinations are prevented.

---

# Integer amount rules

For Integer operations:

- amount must be an integer
- amount must be >= 0
- negative literals are invalid
- direction comes from `+=` or `-=`

Valid:

```text
+= 2
-= 2
+= 0
```

Invalid:

```text
+= -2
-= -3
```

---

# Boolean value rules

For Boolean operations:

- only `true` or `false` are valid
- canonical authoring format uses lowercase
- parser may accept case-insensitive `true`/`false` if convenient
- no `1`/`0` coercion
- no `yes`/`no` coercion
- no toggle operator

---

# Inline state directive syntax

Support authoring shorthand for both variable types.

## Integer

```text
{{State: "Queen Tokens" += 2}}
{{State: "Suspicion" -= 1}}
```

## Boolean

```text
{{State: "Has Met Queen" = true}}
{{State: "Door Is Open" = false}}
```

The inline syntax is an AUTHORING SHORTHAND.

It is not the canonical persisted representation.

Structured typed state operations are the source of truth.

---

# State directive grammar

Support approximately:

```text
StateDirective
    := "{{" WS? "State" WS? ":" WS?
       QuotedVariableName WS?
       StateExpression WS? "}}"

StateExpression
    := IntegerAdjustment
     | BooleanAssignment

IntegerAdjustment
    := IntegerOperator WS? Integer

IntegerOperator
    := "+=" | "-="

BooleanAssignment
    := "=" WS? BooleanLiteral

BooleanLiteral
    := "true" | "false"

QuotedVariableName
    := '"' ... '"'

Integer
    := digit+

WS
    := whitespace
```

Valid examples:

```text
{{State:"Queen Tokens"+=2}}
{{State: "Queen Tokens" += 2}}
{{ State: "Queen Tokens" -= 10 }}

{{State:"Has Met Queen"=true}}
{{State: "Has Met Queen" = true}}
{{ State: "Door Is Open" = false }}
```

Canonical formatting:

```text
{{State: "Queen Tokens" += 2}}
{{State: "Has Met Queen" = true}}
```

---

# Directive parsing model

Separate syntax parsing from variable/type resolution.

A useful syntax-level AST/draft may be:

```csharp
public abstract record ParsedStateDirective(
    string VariableName);

public sealed record ParsedIntegerAdjustment(
    string VariableName,
    IntegerAdjustmentOperator Operator,
    int Amount)
    : ParsedStateDirective(VariableName);

public sealed record ParsedBooleanAssignment(
    string VariableName,
    bool Value)
    : ParsedStateDirective(VariableName);
```

Pure parser:

```csharp
public static Result<ParsedStateDirective, StateDirectiveParseError>
    ParseStateDirective(string source);
```

Then resolution:

```csharp
public static Result<StateOperation, StateDirectiveResolutionError>
    Resolve(
        ParsedStateDirective directive,
        ImmutableArray<StateVariableDefinition> variables);
```

Resolution must:

1. resolve variable name case-insensitively
2. verify directive operation matches declared variable type
3. construct the typed domain `StateOperation`

---

# Directive type mismatch examples

Given:

```text
Has Met Queen : Boolean
Queen Tokens  : Integer
```

these are invalid:

```text
{{State: "Has Met Queen" += 1}}
{{State: "Queen Tokens" = true}}
```

Produce an explicit type mismatch error.

Do not coerce values.

---

# Unknown variables

If prose contains:

```text
{{State: "Unknown Variable" = true}}
```

or:

```text
{{State: "Unknown Variable" += 2}}
```

and no variable exists:

- do not create it silently
- do not persist a broken operation
- return an explicit validation/resolution error

---

# Directive extraction from prose

If the user writes:

```text
You take two coins from the table.

{{State: "Queen Tokens" += 2}}

The Queen recognizes you.

{{State: "Has Met Queen" = true}}

She gestures toward the door.
```

saving should produce:

```text
Paragraphs:
    You take two coins from the table.

    The Queen recognizes you.

    She gestures toward the door.

StateOperations:
    Queen Tokens += 2
    Has Met Queen = true
```

The directive text must not become reader-visible prose.

---

# Canonical editor representation after reload

After save/reload, the editor does not need to inject directives back into prose.

It may show:

```text
Text:
    You take two coins from the table.

    The Queen recognizes you.

    She gestures toward the door.

State Changes:
    Queen Tokens    +=   2
    Has Met Queen    =   true
```

This is intentional.

Inline directives are an input shorthand, not a round-tripped markup format.

---

# Combining inline and structured operations

When saving:

1. parse prose
2. extract inline directives
3. resolve variable names
4. validate operation/variable type compatibility
5. convert directives to typed domain state operations
6. remove directive-only lines from prose
7. combine them with explicitly configured structured State Changes

Use a deterministic ordering rule.

Recommended:

> Explicit structured operations first, then extracted inline operations in textual occurrence order.

If the existing implementation already established a different deterministic rule, preserve it and document it.

Do not silently reorder operations.

---

# State directive placement

For the first iteration, support directives as standalone logical lines/blocks.

Prefer:

```text
Narrative text.

{{State: "Has Met Queen" = true}}

More narrative text.
```

Do not spend excessive complexity supporting mid-sentence directives.

If unsupported, return a clear authoring error.

---

# Persistence abstraction changes

Extend the authoring abstraction with typed variable operations.

Use typed domain definitions rather than weak `object` parameters.

Possible shape:

```csharp
public interface IGamebookStore
{
    Task<Result<ImmutableArray<StateVariableDefinition>, EditorErrorBase>>
        GetStateVariables(CancellationToken cancellationToken);

    Task<Result<IntegerStateVariableDefinition, EditorErrorBase>>
        CreateIntegerStateVariable(
            string name,
            int initialValue,
            CancellationToken cancellationToken);

    Task<Result<BooleanStateVariableDefinition, EditorErrorBase>>
        CreateBooleanStateVariable(
            string name,
            bool initialValue,
            CancellationToken cancellationToken);

    Task<Result<Unit, EditorErrorBase>>
        UpdateStateVariable(
            StateVariableDefinition variable,
            CancellationToken cancellationToken);

    Task<Result<Unit, EditorErrorBase>>
        DeleteStateVariable(
            StateVariableId id,
            CancellationToken cancellationToken);

    Task<Result<ImmutableArray<StateVariableUsage>, EditorErrorBase>>
        GetStateVariableUsages(
            StateVariableId id,
            CancellationToken cancellationToken);

    // existing entry methods...
}
```

The exact API may be refined to fit the current application.

Do not introduce a generic repository.

---

# Transaction semantics

Saving an entry with typed state operations must be atomic.

Either all of these save:

- metadata
- paragraphs
- choices
- state operations

or none do.

Variable create/update/delete operations must preserve referential and type consistency.

---

# Error handling

Extend existing functional errors as needed.

Possible errors include:

```csharp
public sealed record StateVariableNotFound(
    StateVariableId Id)
    : EditorErrorBase;

public sealed record DuplicateStateVariableName(
    string Name)
    : EditorErrorBase;

public sealed record StateVariableInUse(
    StateVariableId Id,
    ImmutableArray<StateVariableUsage> Usages)
    : EditorErrorBase;

public sealed record InvalidStateDirective(
    string Source,
    string Reason)
    : EditorErrorBase;

public sealed record StateOperationTypeMismatch(
    StateVariableId Variable,
    string ExpectedType,
    string ActualOperationType)
    : EditorErrorBase;
```

Reuse existing error abstractions where sensible.

Do not leak EF Core or SQLite exceptions outside Infrastructure.

---

# Whole-gamebook validation

Extend validation with typed-state rules.

Add at minimum:

## Error

```text
STATE_VARIABLE_NOT_FOUND
```

An operation references a missing variable.

## Error

```text
STATE_OPERATION_TYPE_MISMATCH
```

An operation is incompatible with the declared variable type.

## Error

```text
INVALID_STATE_DIRECTIVE
```

Raw/editor authoring text contains malformed syntax.

## Error

```text
DUPLICATE_STATE_VARIABLE_NAME
```

## Error

```text
INVALID_STATE_INITIAL_VALUE
```

Persisted/draft initial value does not match the variable type.

## Warning

```text
STATE_VARIABLE_UNUSED
```

A variable exists but no entry operation uses it.

Unused variables do not block gameplay.

---

# Reader UI

This iteration does NOT require displaying variable values to the player.

The runtime must track both integer and boolean values correctly.

Expose state cleanly enough that a later UI can display, for example:

```text
Queen Tokens: 4
Has Met Queen: Yes
Door Is Open: No
```

Do not add that panel unless it is trivial and consistent with the current reader UI.

---

# Domain purity

State calculation belongs in the functional core.

Pure operations include conceptually:

```csharp
CreateInitialState(...)
Apply(...)
EvaluateState(...)
RebuildFrame(...)
```

They must not:

- query EF Core
- use Avalonia
- log
- mutate collections
- use static mutable state
- depend on wall-clock time

---

# Testing strategy

Add comprehensive tests.

---

# Domain tests: typed initial state

Test:

- Integer definition produces `IntegerStateValue`
- Boolean definition produces `BooleanStateValue`
- integer initial value preserved
- boolean `true` preserved
- boolean `false` preserved
- multiple types coexist in the same `GameState`

---

# Domain tests: integer operations

Test:

- `+=` applies positive Delta
- `-=` applies negative Delta
- multiple adjustments compose
- original state remains unchanged

---

# Domain tests: boolean operations

Test:

```text
false -> set true -> true
true -> set false -> false
true -> set true -> true
false -> set false -> false
```

Verify original immutable state remains unchanged.

---

# Domain tests: type safety

Test:

- integer adjustment against Boolean variable fails
- boolean assignment against Integer variable fails
- missing variable fails
- no coercion occurs

---

# Trail evaluation tests

Given:

```text
Initial:
Queen Tokens = 0
Has Key = false

A:
Queen Tokens += 1

B:
Has Key = true

C:
Queen Tokens += 2
```

assert:

```text
[A]
Queen Tokens = 1
Has Key = false

[A,B]
Queen Tokens = 1
Has Key = true

[A,B,C]
Queen Tokens = 3
Has Key = true
```

---

# Navigation tests

Test:

- entering an entry applies integer operations
- entering an entry applies boolean operations
- starting entry applies both operation types
- repeated visits execute operations repeatedly
- Back restores integer state
- Back restores boolean state
- Forward re-applies integer operations
- Forward re-applies boolean assignments
- branch after Back removes abandoned integer effects
- branch after Back removes abandoned boolean effects
- Restart recreates typed initial state and re-applies starting-entry operations

---

# Directive parser tests

Valid Integer examples:

```text
{{State:"Queen Tokens"+=2}}
{{State: "Queen Tokens" += 2}}
{{ State: "Queen Tokens" -= 10 }}
```

Valid Boolean examples:

```text
{{State:"Has Met Queen"=true}}
{{State: "Has Met Queen" = true}}
{{ State: "Door Is Open" = false }}
```

Invalid syntax examples:

```text
{{State: Queen Tokens += 2}}
{{State: "Queen Tokens" ++ 2}}
{{State: "Queen Tokens" += -2}}
{{State: "Queen Tokens" += abc}}
{{State: "Has Met Queen" = maybe}}
{{State: "Has Met Queen" = 1}}
{{State: "Has Met Queen"}}
```

Type-resolution failures:

```text
Boolean variable:
{{State: "Has Met Queen" += 1}}

Integer variable:
{{State: "Queen Tokens" = true}}
```

Also test:

- whitespace variations
- Unicode variable names
- malformed braces
- missing operator
- missing operand
- unknown variable
- case-insensitive variable lookup
- canonical formatting

---

# Entry authoring tests

Test:

- structured integer `+=` becomes positive `AdjustIntegerState`
- structured integer `-=` becomes negative `AdjustIntegerState`
- structured boolean true becomes `SetBooleanState(..., true)`
- structured boolean false becomes `SetBooleanState(..., false)`
- Integer UI rejects negative amount
- Boolean UI does not expose arithmetic operator
- Integer UI does not expose Boolean assignment
- changing selected variable type resets incompatible draft state
- operation order preserved
- integer directive removed from prose
- boolean directive removed from prose
- directives become typed operations
- narrative prose preserved
- mixed directive order preserved
- unknown variable blocks save
- operation/type mismatch blocks save
- structured + inline ordering follows documented rule

---

# Variable editor tests

Test:

- create Integer variable
- create Boolean variable
- duplicate name rejected across types
- rename Integer variable preserves ID
- rename Boolean variable preserves ID
- edit Integer initial value
- edit Boolean initial value
- variable type is immutable after creation
- deleting unused variable succeeds
- deleting used Integer variable blocked
- deleting used Boolean variable blocked
- usages returned correctly

---

# EF Core integration tests

Use the real SQLite provider.

Do NOT use EF Core InMemory provider as a substitute for relational behavior.

Test:

- migration creates/evolves typed StateVariables schema
- migration creates/evolves typed EntryStateOperations schema
- old Integer data migrates to Integer type if applicable
- Integer variable round-trip
- Boolean false round-trip
- Boolean true round-trip
- case-insensitive name uniqueness
- Integer adjustment round-trip
- Boolean assignment round-trip
- mixed operation ordering
- Entry reconstruction creates correct operation subtypes
- StateVariable FK enforced
- used variable delete restricted
- Entry delete removes its own operations as intended
- malformed type/payload combinations prevented by constraints where practical
- Unicode variable names
- transactional Entry save with mixed state operations

---

# Editor dirty state

Existing dirty-state behavior must include changes to:

- state operation added
- state operation removed
- selected variable
- Integer operator
- Integer amount
- Boolean value
- operation order
- variable name
- variable initial value

Preserve existing Save / Discard / Cancel behavior.

---

# Preview

Preview uses the current unsaved draft.

Integer and Boolean directives must not appear in reader-visible prose.

Preview does NOT need to execute or display runtime state in this iteration.

---

# Logging

If logging exists:

- do not log every variable change at Information by default
- Debug-level state-transition logging is acceptable
- avoid logging full prose
- keep loggers out of pure state functions

---

# Rx

Do not introduce Rx for game state.

Navigation and state application remain deterministic state transitions.

---

# Implementation order

## Phase 1 — Typed Domain state

Create or extend:

- `StateVariableId`
- typed StateVariable definitions
- typed StateValue hierarchy
- `StateOperation`
- `AdjustIntegerState`
- `SetBooleanState`
- `GameState`
- pure state application/evaluation
- Entry state operations
- type mismatch errors
- unit tests

## Phase 2 — EF Core / SQLite

Add or evolve:

- typed variable persistence
- typed operation persistence
- EF mappings
- non-destructive migration
- loading/mapping
- authoring persistence
- integration tests

## Phase 3 — Reader runtime

Integrate:

- typed gamebook definitions
- typed initial state
- integer state application
- boolean state application
- Back rebuild
- Forward replay
- Restart
- navigation tests

## Phase 4 — Editor variable management

Add/extend:

- variable Type selector during creation
- Integer initial-value editor
- Boolean initial-value editor
- immutable type after creation
- rename
- usage lookup
- safe delete

## Phase 5 — Structured Entry state changes

Add/extend:

- variable selector
- type-aware operation editor
- `+=` / `-=` for Integer
- `= true` / `= false` for Boolean
- ordering
- dirty state
- persistence

## Phase 6 — Inline directive shorthand

Add/extend:

- typed parser AST
- Integer parser
- Boolean parser
- variable resolution
- type compatibility validation
- prose extraction
- save integration
- tests

## Phase 7 — Whole-gamebook validation

Add:

- missing variable
- type mismatch
- invalid directive
- invalid typed initial value
- duplicate name
- unused variable warning

## Phase 8 — Cleanup

Review:

- no `object`-based Domain state
- immutable runtime state
- navigation invariants
- EF Core leakage
- migration safety
- transaction boundaries
- parser purity
- error handling
- naming
- tests

Do not introduce additional frameworks during cleanup.

---

# First deliverable

Before editing files, inspect the repository and produce a short implementation plan covering:

1. whether the previous Integer-only state implementation already exists
2. current reader navigation representation
3. typed runtime-state representation
4. Back rebuild strategy
5. Forward replay strategy
6. typed variable Domain model
7. typed operation Domain model
8. EF Core schema shape
9. non-destructive migration strategy
10. editor typed-variable management UI
11. editor type-aware state-operation UI
12. inline parser grammar and AST
13. operation/variable type validation
14. structured/inline ordering rule
15. validation changes
16. test plan
17. architectural ambiguities found in the current implementation

Do not ask for confirmation unless a requirement is genuinely ambiguous or blocks implementation.

Run build and tests after every meaningful phase.

Do not knowingly leave the solution broken between phases.

---

# Definition of Done

The feature is complete when:

1. the solution builds cleanly
2. all automated tests pass
3. existing databases migrate without data loss
4. gamebooks can define Integer variables
5. gamebooks can define Boolean variables
6. all variables have stable IDs
7. variable names are case-insensitively unique across all types
8. Integer variables have Integer initial values
9. Boolean variables have Boolean initial values
10. persisted variable type cannot be changed through ordinary editing
11. entries persist ordered typed state operations
12. Integer `+=` works
13. Integer `-=` works
14. Boolean `= true` works
15. Boolean `= false` works
16. incompatible operation/variable combinations are rejected
17. operations execute whenever an Entry is entered
18. repeated visits execute operations repeatedly
19. starting-entry operations execute
20. Back restores Integer state for the previous trail
21. Back restores Boolean state for the previous trail
22. Back does not depend on operation inversion
23. Forward re-enters the stored Entry
24. Forward re-applies Integer operations
25. Forward re-applies Boolean assignments
26. navigating after Back clears Forward
27. abandoned branches no longer affect either variable type
28. Restart recreates typed initial state and re-applies starting-entry operations
29. runtime GameState is immutable
30. Domain state does not use `object` as its primary value representation
31. state evaluation is implemented with pure functions
32. EF entities remain inside Infrastructure
33. variable references use stable IDs
34. rename does not break references
35. editor can create Integer variables
36. editor can create Boolean variables
37. editor can rename variables
38. editor can edit typed initial values
39. editor blocks deleting used variables
40. editor displays variable usages
41. editor can add/remove/reorder typed Entry state changes
42. editor only offers type-compatible operations
43. dirty-state handling covers typed state edits
44. `{{State: "Name" += 2}}` is supported for Integer variables
45. `{{State: "Name" -= 2}}` is supported for Integer variables
46. `{{State: "Name" = true}}` is supported for Boolean variables
47. `{{State: "Name" = false}}` is supported for Boolean variables
48. invalid directives produce explicit errors
49. unknown variable names produce explicit errors
50. directive/variable type mismatch produces explicit errors
51. directives do not appear in reader-visible prose
52. structured typed operations are the canonical persisted representation
53. reload need not inject directives back into prose
54. mixed operation ordering is deterministic
55. whole-gamebook validation detects missing variable references
56. validation detects type mismatches
57. validation detects duplicate variable names
58. validation can report unused variables
59. no min/max, Boolean toggle, or conditional logic is added in this iteration
60. README explains Integer and Boolean variables, supported operations, navigation semantics, and inline authoring syntax
