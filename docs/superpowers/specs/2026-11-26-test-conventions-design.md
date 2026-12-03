# Test conventions design

## Status

Approved and implemented in bounded slices. See the [inventory, adoption decisions and verification](../../reviews/2026-11-26-test-conventions-review.md).

Run a suite with `dotnet test Gamebook.slnx --filter Category=Unit`, substituting `Component` or `Acceptance` for the other boundaries. New theories can combine the seeded Gamebook fixture with explicit examples using `[GamebookInlineAutoData(...)]`. The shipped integration is `AutoFixture.Xunit3` 4.19.0. Domain identifier guard checks use `AutoFixture.Idioms` 4.18.1.

## Context

The repository currently keeps tests under `src/tests` with separate
Domain, Application, Infrastructure, Desktop, and shared-testing projects.
Tests already use xUnit v3, FluentAssertions, AutoFixture, Bogus, Avalonia
headless infrastructure, and shared custom assertions, but naming, file
organization, data generation, and test-type boundaries are not uniform.

Unit fixtures group existing tests by the production member they exercise.
Every method group is a public nested class that inherits its enclosing fixture.

## Goals

- Preserve the `src/tests` root and existing shared test infrastructure.
- Classify tests by behavior as unit, component, or acceptance.
- Create or split projects only when a real boundary and useful tests exist.
- Give each unit-test subject a public partial fixture and each tested member its own derived nested class.
- Rename existing and new test methods to the agreed behavior-oriented form.
- Use FluentAssertions, custom assertions, Bogus, and AutoFixture consistently.
- Use attribute-driven AutoFixture data with `[AutoData]` and
  `[InlineAutoData]` through `AutoFixture.Xunit3` version `4.18.1`, subject to
  restore/build confirmation. Record the compatibility result centrally in
  `Directory.Packages.props`; if that package/version is incompatible with the
  repository's xUnit v3 runner, record the failed decision and select the
  smallest compatible replacement before migration.
- Evaluate `AutoFixture.Conventions` in a focused pilot before making it a
  repository-wide requirement.
- Preserve test strength, deterministic behavior, headless setup, and
  persistence isolation.

## Non-goals

- Moving the test root from `src/tests` to `tests`.
- Creating empty Unit/Component/Acceptance projects for every production
  project.
- Rewriting assertions merely for style when the existing assertion is clear.
- Weakening behavior coverage or replacing integration/UI tests with units.
- Changing production behavior as part of the convention design.

## Test taxonomy

Classify tests by the boundary they exercise:

- **Unit:** logic isolated from persistence, UI, and filesystem/environment
  boundaries, including Infrastructure policies exercised only through test
  doubles.
- **Component:** persistence, dependency-injection composition, Avalonia
  headless controls, filesystem, database, or multi-class boundary tests.
- **Acceptance:** feature-oriented flows spanning user-visible behavior and
  multiple application boundaries.

Place Domain tests in the Unit project. Place Application and Infrastructure
tests in the Unit or Component project. Place Desktop tests in the Unit,
Component or Acceptance project. Split classes that exercise multiple levels
at the test-method boundary. Keep shared fixtures in test-only support code.
Each runnable project names its level and supplies its own assembly category.
The [project map](../../../README.md#build-and-test) lists the runnable
projects.

## File and class organization

Keep shared setup on the outer fixture and group unit tests by member.

```csharp
// EntryDraftParserTests.cs
public partial class EntryDraftParserTests
{
    // Shared setup and common properties.
}

// EntryDraftParserTests.ParseParagraphs.cs
public partial class EntryDraftParserTests
{
    public sealed class ParseParagraphs : EntryDraftParserTests
    {
        [Fact]
        public void Should_ReturnNoParagraphs_When_InputIsEmpty()
        {
            EntryDraftParser.ParseParagraphs(string.Empty).Should().BeEmpty();
        }
    }
}
```

Use the member name for the nested class and the file suffix. Use
`Constructor` for constructors. Property groups can name the accessor, as
in `SetG` for the green channel setter, because the compiler treats
`.G.cs` as generated code. Put all facts and
theories on those concrete nested classes. An outer fixture with a test
method would expose it to every derived class during xUnit discovery.

## Naming and assertions

New and migrated test methods use:

```text
Should_ExpectedAction[_When_InitialCondition]
```

`ExpectedAction` and `InitialCondition` use PascalCase without additional
underscores. Existing test methods are renamed during their migration, not
left as permanent exceptions. Preserve the test's behavior and improve the
name to describe the observable outcome and meaningful condition.

Use FluentAssertions and existing custom assertions rather than assertion
trainwrecks. Add a custom assertion only when it expresses a domain/test
concept reused by multiple tests.

## Data generation and fixtures

- Use Bogus for arbitrary realistic data.
- Use AutoFixture for SUT and dependency construction.
- Use `[AutoData]` and `[InlineAutoData]` through the compatible xUnit v3
  integration package, with repository customizations for `GamebookFixture`,
  domain value objects, loggers, and common test dependencies.
- Keep explicit hand-authored values where they communicate a boundary,
  protocol, error case, UI state, or persistence scenario better than random
  data.
- Evaluate `AutoFixture.Conventions` in a pilot. Adopt it more broadly only
  if it reduces boilerplate without hiding important setup or making failures
  obscure.
- Record package/version decisions centrally in `Directory.Packages.props`.

The current solution already centralizes AutoFixture, Bogus, and
FluentAssertions package references, but adoption is uneven across test files.
The audit records current usage before proposing migration; it must not add
fixture attributes or generated data merely for stylistic consistency.

The AutoData pilot must include at least one representative pure
Domain/Application test and one dependency-injected test. It is accepted only
if it reduces setup boilerplate, preserves deterministic assertions, keeps
failure output understandable, and passes the affected project tests. If the
pilot fails any criterion, record the reason and retain explicit fixture setup
for that category.

## Migration method

Create `docs/reviews/2026-11-26-test-conventions-review.md` as the audit
artifact. Its baseline inventory must enumerate and classify every current
test project and source file under `src/tests` (currently five projects,
including `GameBook.Testing.Common`, with the exact source-file count captured
when the audit runs). Record taxonomy classification, target project, naming
changes, partial-file split, fixture conversion, package decision, and
exceptions. Migrate one bounded project or
feature slice at a time:

1. classify tests and record the target boundary;
2. create/update only the required test project;
3. rename methods;
4. put unit cases in member-specific partial files with directly derived nested classes;
5. introduce AutoData attributes and customizations where useful;
6. run focused tests and verify test discovery;
7. run the broader suite after the slice.

Shared builders and custom assertions remain in `GameBook.Testing.Common`.
Production code is not changed by the design or audit.

## Verification and acceptance

Every migration slice must verify:

- affected project tests pass;
- renamed tests are discovered;
- project references and test runtime setup remain correct;
- generated data is deterministic where required;
- headless UI and persistence isolation remain intact;
- assertions still verify the original behavior.

The complete task is accepted when:

- every existing test project and file is classified;
- the report contains an ordered migration backlog;
- all migrated tests follow the naming convention;
- unit fixtures compile with their member groups and preserve xUnit case discovery;
- AutoData package/customization decisions are recorded;
- AutoFixture.Conventions has a pilot result;
- FluentAssertions, Bogus, and shared assertions are used consistently;
- focused and full test suites pass for completed slices.

## Alternatives considered

### Full structural migration

Moving everything immediately would produce high churn, obscure behavioral
changes, and create empty or artificial project boundaries.

### Convention-only cleanup

Naming and fixture cleanup without taxonomy would leave the current mixed
boundary problem unresolved.

### Chosen: audit and bounded migrations

This preserves the current `src/tests` structure, makes conventions
enforceable, and lets each project or feature migration remain reviewable and
testable.
