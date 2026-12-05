# Book Validation Checks Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Separate local and graph validation checks without changing any reported issue.

**Architecture:** Keep `Validate`'s guards and shared data construction; move its first ordered loop and second ordered loop into private helpers, preserving append order and all existing rule logic.

**Tech Stack:** .NET 10, xUnit v3, FluentAssertions.

**Design:** [GBT-013 design](../specs/2026-12-04-book-validation-checks-design.md) · [Task](../../tasks/GBT-013.md)

---

## Chunk 1: Characterize and extract

**Files:**
- Modify: `src\Gamebook.Application\Authoring\BookValidation\GamebookValidation.cs`.
- Test: `src\tests\Gamebook.Application.Tests.Unit\Authoring\BookValidation\GamebookValidationTests.Validate.cs` and `GamebookValidationTests.ReachableFrom.cs`.
- Update: `docs\feature-ledger.md` and this plan's verification record.

### Task 1: Capture issue ordering

- [x] Set GBT-013 to **In progress** in the ledger and update its review date. No flag is needed for this internal behavior-preserving refactoring.
- [x] Before extraction add a mixed-issue test in `GamebookValidationTests.Validate.cs`. Supply entries in reverse ID order: start `1` with a blank-text choice targeting missing `9`, and disconnected `2` with `[Bob]: hi`, `[BOB]: again`, `@[Cid] @[CID]`, and no choices. Supply no known characters. Assert the exact `ValidationIssue` sequence, including full severity, code, message and ID:

  1. `invalid-choice` and `broken-target` on `1`, in that order.
  2. One `unknown-character-mention` for `Cid`, one `unknown-speaker` for `Bob`, and `ending` on `2`, in that order.
  3. `unreachable-entry` and `no-inbound-reference` on `2`, in that order.

  Use the actual `CreateEntryId` formatting for exact expected messages, and ensure the fixture's start entry has a nonempty paragraph so it does not add an `empty-entry` warning. Preserve the existing configured-start exemption and reachability tests.
- [x] Run:

  ```powershell
  dotnet test src\tests\Gamebook.Application.Tests.Unit\Gamebook.Application.Tests.Unit.csproj --filter "FullyQualifiedName~GamebookValidationTests" --nologo
  ```

  Expected: characterization passes before extraction. If observed output differs from the proposed sequence, investigate the existing parser and input fixture and capture actual behavior rather than changing production behavior to match the plan.

### Task 2: Split the passes

- [x] Extract the first ordered `foreach` and its existing body into a private entry-local helper, passing the existing entry map, known-speaker set and issue builder. Extract the second ordered `foreach` into a private graph helper, passing the start ID, map, reachable set, inbound references and the same builder.
- [x] Call the local helper first and the graph helper second. Leave guard calls, dictionary construction, `OrderEntries`, issue creation, exception behavior and graph algorithms unchanged. Do not add a validation framework or public API.
- [x] Rerun the Task 1 command. Expected: all individual rule, reachability and exact mixed-order assertions pass.

### Task 3: Verify and record

- [x] Run `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`. Record actual results, test counts and SDK version below.
- [x] Mark GBT-013 **Complete** only after acceptance checks pass; update the ledger date and link this record. Otherwise record the blocker.
- [ ] Commit this focused slice and evidence if authorized, with the Copilot co-author trailer.

## Verification record

- SDK: 11.0.100.
- Characterization and post-extraction focused run: `dotnet test src\tests\Gamebook.Application.Tests.Unit\Gamebook.Application.Tests.Unit.csproj --filter "FullyQualifiedName~GamebookValidationTests" --nologo` passed (12 tests).
- Build: `dotnet build Gamebook.slnx --nologo` succeeded with 0 warnings and 0 errors.
- Full suite: `dotnet test Gamebook.slnx --nologo` passed (859 tests across all test projects).
