# Character Mention Aliases Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add `@[Character name](alias)` mentions while preserving legacy mentions, shared rendering, validation, indexing, navigation, and rename behavior.

**Architecture:** Replace the regex-only mention tokenization with a single-pass scanner in the Domain parser. Keep semantic character-existence validation in existing Application consumers; expose target and rendered text separately so the shared UI renderer can style and navigate using the target while displaying the alias. Preserve malformed and escaped source text without adding persistence changes.

**Tech Stack:** .NET 10, C#, xUnit v3, FluentAssertions, Avalonia headless tests, existing `Gamebook.Domain`, `Gamebook.Application`, and `Gamebook.UI` projects.

---

## File map

- Modify `src/Gamebook.Domain/CharacterMentionParser.cs` — scan legacy, aliased, escaped, and malformed mention syntax; render and rename through the scanner.
- Modify `src/Gamebook.Domain/CharacterMentionOccurrence.cs` — expose target/reference text and rendered display text while preserving source position and length.
- Modify `src/tests/Gamebook.Domain.Tests/CharacterMentionParserTests.cs` — parser, rendering, malformed-boundary, escape, and rename regressions.
- Modify `src/Gamebook.UI/CharacterTextRenderer.cs` — display alias text while resolving palette and navigation against the target.
- Modify `src/tests/Gamebook.Desktop.Tests/SharedStoryRendererTests.cs` — shared renderer colour, accessible text, and navigation regressions.
- Modify `src/tests/Gamebook.Application.Tests/Authoring/CharacterReferenceIndexTests.cs` — target indexing and alias excerpt coverage.
- Modify `src/tests/Gamebook.Application.Tests/Authoring/GamebookValidationTests.cs` — unknown-target validation coverage.
- Modify `docs/tasks/GBT-004.md` and `docs/feature-ledger.md` only if implementation evidence or acceptance wording changes during execution; do not duplicate the plan checklist there.

## Chunk 1: Domain scanner and parser behavior

**Files:**
- Modify: `src/Gamebook.Domain/CharacterMentionParser.cs`
- Modify: `src/Gamebook.Domain/CharacterMentionOccurrence.cs`
- Test: `src/tests/Gamebook.Domain.Tests/CharacterMentionParserTests.cs`

- [ ] **Step 1: Add failing occurrence and rendering assertions for the new syntax**

  Extend `CharacterMentionParserTests` with deterministic strings covering:

  - `P @[Atalides](Captain) Q @[Mira]` returns occurrences with exact
    coordinates: the aliased `Atalides` occurrence has `Start == 2` and
    `Length == 20` (including `(Captain)`), and the legacy `Mira` occurrence
    has `Start == 25` and `Length == 7`.
  - `@[Atalides](The captain)` returns one occurrence whose target/name is
    `Atalides` and rendered text is `The captain`.
  - `@[Atalides]` retains the target and renders `Atalides`.
  - Multiple legacy and aliased mentions preserve source order.
  - `CharacterMentionParser.RenderText` removes syntax and keeps only aliases
    for aliased mentions.

- [ ] **Step 2: Run the focused parser tests and confirm they fail**

  Run from `D:\dev\gamebook`:

  ```powershell
  dotnet test .\src\tests\Gamebook.Domain.Tests\Gamebook.Domain.Tests.csproj --filter "FullyQualifiedName~CharacterMentionParserTests"
  ```

  Expected: FAIL because the current regex parser does not consume an alias or
  expose rendered alias text.

- [ ] **Step 3: Add failing malformed, escaped, and rename cases**

  Add assertions for:

  - `@@[Atalides](alias)` is not returned by `Find` and renders exactly as
    `@[Atalides](alias)`.
  - `@[Atalides]()` renders exactly unchanged; `@[Atalides](alias` renders
    exactly unchanged; `@[Atalides](a(b))` renders exactly unchanged; and
    aliases containing `\n` or `\r` render     exactly unchanged. Each produces no partial mention and no legacy fallback.
    For the newline case, use `@[Name](a\r\nb) X @[Mira]` and assert that the
    later legacy mention starts at index `16`, proving invalid input does not
    shift later source coordinates.
  - `@[Atalides](alias)` preserves the exact alias and updates only the target
    when renamed.
  - An aliased mention targeting a different character remains unchanged by
    rename, alongside the existing escaped-literal coverage.
  - Unknown target text is still syntactically returned by `Find`; semantic
    existence is tested by Application validation, not the parser.

- [ ] **Step 4: Run the focused parser tests and confirm the new cases fail**

  Run the same focused `dotnet test` command. Expected: FAIL in the new cases
  for alias parsing, malformed-boundary handling, escaped aliases, and alias
  preservation during rename.

- [ ] **Step 5: Implement the single-pass scanner and occurrence data**

  In `CharacterMentionOccurrence`, add the rendered/display text while keeping
  the target/reference name and source `Start`/`Length`.

  In `CharacterMentionParser`, implement a scanner that:

  - advances through the input without throwing;
  - treats `@@[` as an escaped literal token;
  - parses a non-empty `@[...]` target using the existing bracket constraints;
  - if immediately followed by `(`, accepts only a non-empty alias containing
    no `(`, `)`, `\r`, or `\n`, followed by `)`;
  - treats an invalid alias suffix as a literal complete candidate instead of
    falling back to a legacy mention;
  - emits source positions and complete source lengths;
  - uses the same token stream for `Find`, `RenderText`, and `Rename`.

  Define and test source coordinates explicitly: `Start` is the zero-based
  index of `@`, and `Length` includes the complete aliased suffix through the
  closing `)` (or only through `]` for legacy mentions). Include concrete
  assertions for a prefixed string and two occurrences so an implementation
  cannot accidentally report display-text length or omit the alias suffix.

  Keep legacy rendering and rename output unchanged. For aliased rename,
  produce `@[newTarget](originalAlias)`.

- [ ] **Step 6: Run the focused parser tests and confirm they pass**

  Run:

  ```powershell
  dotnet test .\src\tests\Gamebook.Domain.Tests\Gamebook.Domain.Tests.csproj --filter "FullyQualifiedName~CharacterMentionParserTests"
  ```

  Expected: PASS for all parser, rendering, malformed-input, escape, and
  rename cases.

- [ ] **Step 7: Commit the domain scanner slice**

  ```powershell
  git add src/Gamebook.Domain/CharacterMentionParser.cs src/Gamebook.Domain/CharacterMentionOccurrence.cs src/tests/Gamebook.Domain.Tests/CharacterMentionParserTests.cs
  git commit -m "feat: parse character mention aliases"
  ```

## Chunk 2: Shared rendering, colour, and navigation

**Files:**
- Modify: `src/Gamebook.UI/CharacterTextRenderer.cs`
- Modify: `src/Gamebook.UI/CharacterMentionButton.cs`
- Test: `src/tests/Gamebook.Desktop.Tests/SharedStoryRendererTests.cs`

- [ ] **Step 1: Add failing shared-renderer tests for visible alias text**

  Extend `SharedStoryRendererTests` with a palette entry for `Atalides` and
  render `Stay with @[Atalides](the captain)`. Assert that:

  - the visible text contains `the captain`, not `@[Atalides](the captain)`;
  - the styled run/control uses the palette colour resolved from `Atalides`;
  - an aliased unknown target renders its alias as plain, uncoloured text;
  - legacy `@[Atalides]` still displays `Atalides`.

- [ ] **Step 2: Add failing interactive assertions for target identity**

  In the existing clickable renderer test path, render an aliased mention with
  an `openCharacter` callback. Assert that the button displays the alias but
  clicking it invokes the callback with `Atalides`, not `the captain`.
  Set and assert `AutomationProperties.Name` through
  `ControlAutomationPeer.GetName()` so accessibility identifies
  `Atalides`, not the visual alias. Preserve the existing tooltip identity
  (`Open character: Atalides`) while the visual content is the alias.

- [ ] **Step 3: Run the focused renderer tests and confirm they fail**

  Run from `D:\dev\gamebook`:

  ```powershell
  dotnet test .\src\tests\Gamebook.Desktop.Tests\Gamebook.Desktop.Tests.csproj --filter "FullyQualifiedName~SharedStoryRendererTests"
  ```

  Expected: FAIL because the current renderer uses `mention.Name` as both
  visible content and target.

- [ ] **Step 4: Pass target and display text through the shared renderer**

  Update `CharacterTextRenderer.Append` so palette lookup and the callback use
  the occurrence target/reference, while the non-clickable `Run` and clickable
  button content use the occurrence display text.

  Update `CharacterMentionButton` to accept target and display text separately:
  retain the target in its tooltip and click callback, set the visual content
  to the alias, set `AutomationProperties.Name` to the target, and preserve
  the existing baseline/layout behavior. Do not create a second parser or
  renderer path.

- [ ] **Step 5: Run the focused renderer tests and confirm they pass**

  Run the same focused `SharedStoryRendererTests` command. Expected: PASS for
  alias display, target colour, target callback, tooltip/accessibility identity,
  legacy rendering, and existing baseline behavior.

- [ ] **Step 6: Run adjacent mention rendering tests**

  ```powershell
  dotnet test .\src\tests\Gamebook.Desktop.Tests\Gamebook.Desktop.Tests.csproj --filter "FullyQualifiedName~SharedStoryRendererTests|FullyQualifiedName~ChoiceMentionTests|FullyQualifiedName~EntryMentionLayoutTests"
  ```

  Expected: PASS, confirming the shared change does not regress choice
  rendering, wrapping, keyboard activation, selected-choice transcript
  behavior, baseline alignment, or mention accessibility identity.

- [ ] **Step 7: Verify all shared-renderer entry points**

  Confirm the alias tests exercise the common renderer as reached from the
  reader, editor draft preview, and editor playtest. If an existing test
  fixture does not reach one of those entry points, add the smallest focused
  test in that existing project rather than duplicating parser assertions.

- [ ] **Step 8: Commit the shared rendering slice**

  ```powershell
  git add src/Gamebook.UI/CharacterTextRenderer.cs src/Gamebook.UI/CharacterMentionButton.cs src/tests/Gamebook.Desktop.Tests/SharedStoryRendererTests.cs
  git commit -m "feat: render character mention aliases"
  ```

## Chunk 3: Application consumers, verification, and evidence

**Files:**
- Test: `src/tests/Gamebook.Application.Tests/Authoring/CharacterReferenceIndexTests.cs`
- Test: `src/tests/Gamebook.Application.Tests/Authoring/GamebookValidationTests.cs`
- Modify: `docs/feature-ledger.md`
- Modify: `docs/tasks/GBT-004.md` only if acceptance evidence needs a link

- [ ] **Step 1: Add failing reference-index tests**

  Build an entry containing `@[Atalides](the captain)` and assert that
  `CharacterReferenceIndex.Build` records `Atalides` as the referenced
  character while its excerpt contains `the captain` and not the source
  markup. Add a legacy mention assertion to prove existing summaries remain
  unchanged.

- [ ] **Step 2: Add failing validation tests**

  Add one valid aliased target and one unknown target. Assert that validation
  accepts the valid target and reports the same unknown-character issue used
  for legacy mentions. Do not make the alias text itself a character lookup.

- [ ] **Step 3: Run focused Application tests and confirm the new cases fail**

  ```powershell
  dotnet test .\src\tests\Gamebook.Application.Tests\Gamebook.Application.Tests.csproj --filter "FullyQualifiedName~CharacterReferenceIndexTests|FullyQualifiedName~GamebookValidationTests"
  ```

  Expected: FAIL only in the new alias assertions before the domain and shared
  renderer slices are integrated.

- [ ] **Step 4: Verify Application consumers pass without production changes**

  Run the focused Application command again after the domain scanner is
  available. `CharacterReferenceIndex` should continue using the occurrence
  target and `RenderText` should supply the alias excerpt; `GamebookValidation`
  should continue resolving occurrence names. Only change Application code if
  the existing contracts cannot express these already-designed semantics.

- [ ] **Step 5: Run the complete affected test set**

  From `D:\dev\gamebook`, run:

  ```powershell
  dotnet test .\src\tests\Gamebook.Domain.Tests\Gamebook.Domain.Tests.csproj
  dotnet test .\src\tests\Gamebook.Application.Tests\Gamebook.Application.Tests.csproj
  dotnet test .\src\tests\Gamebook.Desktop.Tests\Gamebook.Desktop.Tests.csproj
  ```

  Expected: all three projects pass with no new analyzer or formatting
  diagnostics.

- [ ] **Step 6: Run build and inspect the final diff**

  ```powershell
  dotnet build .\Gamebook.slnx
  git diff --check
  git status --short
  ```

  Expected: the solution builds successfully, `git diff --check` reports no
  whitespace errors, and only the intended implementation, test, plan, and
  ledger files are changed.

- [ ] **Step 7: Record verified evidence and complete the ledger item**

  Update `docs/feature-ledger.md` only after the acceptance checks pass:

  - change `GBT-004` from `Planned` to `Complete`;
  - link this implementation plan and the relevant parser/renderer test files;
  - state that legacy, aliased, escaped, malformed, rename, validation,
    palette, and navigation checks passed.

- [ ] **Step 8: Commit the verification and ledger evidence**

  ```powershell
  git add docs/feature-ledger.md docs/superpowers/plans/2026-11-26-character-mention-aliases.md src/tests/Gamebook.Application.Tests/Authoring/CharacterReferenceIndexTests.cs src/tests/Gamebook.Application.Tests/Authoring/GamebookValidationTests.cs
  git commit -m "test: verify character mention aliases"
  ```

