# Character Reference Loading Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Separate reference-load state from character editing while preserving existing bindings and operation behavior.

**Architecture:** An internal coordinator owns the reference index, load state and versions; the existing view model forwards notifications and retains selection, filters, error formatting and the exclusive-operation gate. The existing version check is preserved, not upgraded into a cross-thread atomicity guarantee.

**Tech Stack:** .NET 10, Avalonia 12, xUnit v3, FluentAssertions.

**Design:** [GBT-012 design](../specs/2026-12-04-character-reference-loading-design.md) · [Task](../../tasks/GBT-012.md)

---

## Chunk 1: Characterize and extract

**Files:**
- Create: `src\Gamebook.Editor\Characters\CharacterReferenceLoadCoordinator.cs`.
- Modify: `src\Gamebook.Editor\Characters\CharactersViewModel.cs`.
- Test: `src\tests\Gamebook.Desktop.Tests.Component\Editor\Characters\CharacterReferenceNavigationTests.cs`, `CharactersViewModelTests.cs`, `CharacterHistoryTests.cs`, `Colors\PendingCharacterColourTests.cs`.
- Test: `src\tests\Gamebook.Desktop.Tests.Acceptance\Editor\Characters\CharactersViewTests.cs`.
- Modify test helper only if needed: `src\tests\Gamebook.Desktop.Testing.Common\Editor\FakeGamebookStore.cs`.
- Update: `docs\feature-ledger.md` and this plan's verification record.

### Task 1: Capture state transitions

- [x] Set GBT-012 to **In progress** in the ledger and update its review date. No flag is needed for a behavior-preserving internal extraction.
- [x] Before extraction, extend `CharacterReferenceNavigationTests`: select a character and load an index containing an observable reference to an old entry. Replace the store's entries with a different reference to that same character, start `DelayNextEntriesLoad`, wait for `WaitForDelayedEntriesLoadToStartAsync`, call `InvalidateReferences`, then release the load. Assert false, the old entry still appears, not-loading status and stale state; retry and assert the new entry replaces the old one. The invalidation must occur before the post-load version check; do not claim atomicity for arbitrary concurrent threads.
- [x] Capture `PropertyChanged` events and assert the existing notifications for `ReferenceScenes`, `ReferenceSummary`, `HasNoReferences`, `IsReferenceIndexStale` and `ReferenceStatus` on loading, stale-result rejection, success, failure and cancellation. On failure, record event order and observed values: `ErrorMessage` changes before the failed `ReferenceStatus` notification and is already populated when that notification is delivered. Check busy-state release. Reuse the cancellation/retry test; add a controlled failed `LoadEntries` result seam only if the existing fake cannot supply one.
- [x] Run:

  ```powershell
  dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~CharacterReferenceNavigationTests|FullyQualifiedName~CharactersViewModelTests|FullyQualifiedName~CharacterHistoryTests|FullyQualifiedName~PendingCharacterColourTests" --nologo
  dotnet test src\tests\Gamebook.Desktop.Tests.Acceptance\Gamebook.Desktop.Tests.Acceptance.csproj --filter "FullyQualifiedName~CharactersViewTests|FullyQualifiedName~CharacterRenameSynchronizationTests" --nologo
  ```

  Characterization and existing tests passed before extraction: 32 component tests and 6 acceptance tests.

### Task 2: Extract load state

- [x] Move `referenceIndex`, `referenceVersion`, `loadedReferenceVersion`, `referenceLoadState` and the load/invalidation transitions into `CharacterReferenceLoadCoordinator`. It receives a reference-load delegate, a state-change callback and a synchronous failure callback that lets the view model set its existing formatted `ErrorMessage` before the failed-state notification. Expose the index/state/staleness needed by the owner and preserve the original success/failure result.
- [x] Preserve the existing transition order: mark loading and notify; capture the version; await load; check cancellation; reject a mismatched version or publish index/version/ready; on failure set the same error before failed-state notification; finally reset loading to not-loaded and notify only if still loading. Preserve `Interlocked`/`Volatile` use; do not add a lock or stronger cross-thread publication guarantee.
- [x] Delegate existing public members and `InvalidateReferences` to the coordinator. Keep grouping, selected-character/filter logic, `NotifyReferences`, error formatting, `RunExclusiveAsync`, history and pending-color handling in the view model. Ensure callback wiring remains per-instance and no new service registration is required.
- [x] Rerun both Task 1 commands. The same status, notification, cancellation, stale-result, navigation and color behavior passed: 32 component tests and 6 acceptance tests.

### Task 3: Verify and record

- [x] Run `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`. Record actual results, test counts and SDK version below.
- [x] Mark GBT-012 **Complete** only after acceptance checks pass; update the ledger date and link this record. Otherwise record the blocker. Commit only this focused slice and evidence if authorized, with the Copilot co-author trailer.

## Verification record

Verified 2026-12-05 with .NET SDK 11.0.100:

- Before extraction, the focused characterization commands passed (32 component
  tests; 6 acceptance tests).
- After extraction, the same focused component and acceptance commands passed
  (32 and 6 tests, respectively).
- `dotnet build Gamebook.slnx --nologo`: succeeded with 0 warnings and 0 errors.
- `dotnet test Gamebook.slnx --nologo`: 863 passed, 0 failed, 0 skipped. The
  baseline was 861 tests; this change adds two focused regression tests.
- No feature flag was introduced because this is a behavior-preserving internal
  extraction.
