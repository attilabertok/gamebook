# Character Rename Rewrite Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Isolate paragraph rewriting and length checks without changing the SQLite rename transaction.

**Architecture:** A private helper processes the existing tracked paragraph list in order and returns either the count or the existing error. The caller retains the context, immediate transaction, existence checks, persistence, commit and exception translation.

**Tech Stack:** .NET 10, EF Core, SQLite, xUnit v3, FluentAssertions.

**Design:** [GBT-011 design](../specs/2026-12-04-character-rename-rewrite-design.md) · [Task](../../tasks/GBT-011.md)

---

## Chunk 1: Characterize and extract

**Files:**
- Modify: `src\Gamebook.Infrastructure\Authoring\EfAuthoringPersistence.cs`.
- Test: `src\tests\Gamebook.Infrastructure.Tests.Component\Authoring\EfGamebookStoreTests.cs`.
- Update: `docs\feature-ledger.md` and this plan's verification record.

### Task 1: Prove rollback before extraction

- [x] Set GBT-011 to **In progress** in the ledger and update its review date. No feature flag is required for an internal behavior-preserving refactoring.
- [x] Retain the existing rename tests for speakers, mentions, escapes, case-only names, missing/duplicate characters and overflow. Add two real SQLite tests that start with persisted `[Ann]: ...` and `Ann`, rename to `Anna`, then deterministically interrupt **after paragraph `SaveChangesAsync` and before character update/commit**. Use `TestDbContextFactory` and an EF interceptor configured only for the rename, not setup or verification.
- [x] For the first test throw a deterministic provider/controlled exception at that boundary and assert the current translated/propagated result. For the second cancel the supplied token at that boundary and assert `OperationCanceledException`. Assert the interceptor was reached, dispose the operation and use a fresh normal context/store to verify both paragraph text and character row are unchanged. Use no delays or races; if the seam cannot produce the intended boundary, resolve that before extraction.
- [x] Run:

  ```powershell
  dotnet test src\tests\Gamebook.Infrastructure.Tests.Component\Gamebook.Infrastructure.Tests.Component.csproj --filter "FullyQualifiedName~EfGamebookStoreTests" --nologo
  ```

  Expected: all characterization passes on the original code. Do not assert rollback for a cancellation that arrives after successful commit.

### Task 2: Extract the rewrite

- [x] In `EfAuthoringPersistence`, extract the existing paragraph loop into a private helper taking the loaded paragraphs and `CharacterReferenceRename`; return `Result<int, EditorErrorBase>` or an equally explicit existing result type. Preserve one `rename.Apply` per paragraph, original enumeration order, exact `TextMaxLength` message, accumulated count and tracked mutation timing.
- [x] In `RenameCharacter`, call the helper after the existing query; return its `InvalidCharacter` failure before `SaveChangesAsync`, and use the success count after the unchanged paragraph save, character update and transaction commit. Keep the existing catch filters, immediate transaction and token propagation exactly as before.
- [x] Rerun the Task 1 command. Expected: all tests pass, including failure and cancellation rollback.

### Task 3: Verify and record

- [x] Run `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`. Record results, test counts and SDK version below.
- [x] Mark GBT-011 **Complete** only after acceptance checks pass; update the ledger date and link this record. Otherwise record the blocker. Commit only this focused slice and evidence if authorized, with the Copilot co-author trailer.

## Verification record

2026-12-05, Windows, .NET SDK 11.0.100, .NET runtime 10.0.15:

- The Task 1 focused command passed 19 tests before extraction and 19 after,
  with no failures or skips. The interceptor observed the saved rewritten
  paragraph and original character within the transaction before interruption;
  fresh stores confirmed rollback for provider failure and cancellation.
- `dotnet build Gamebook.slnx --nologo`: succeeded, 0 warnings, 0 errors.
- `dotnet test Gamebook.slnx --nologo`: 861 passed, 0 failed, 0 skipped
  across eight test projects.
