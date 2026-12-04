# Humanizer User-Facing Text Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Correct editor count grammar and evaluate an output-preserving Humanizer replacement for excerpt truncation.

**Architecture:** Use Humanizer directly in the editor presentation layer, without a shared formatting service or changes to domain data. Keep the existing confirmation workflows, validation filters, search content and authored text; only the approved display wording changes.

**Tech Stack:** .NET 10, Avalonia 12, Humanizer.Core 3.0.10, xUnit v3, FluentAssertions, Avalonia.Headless.

**Design:** [Approved GBT-007 design](../specs/2026-12-04-humanizer-user-facing-text-design.md) · [Task](../../tasks/GBT-007.md)

---

## Chunk 1: Editor text formatting

### File map and execution constraints

- Modify `Directory.Packages.props` and `src\Gamebook.Editor\Gamebook.Editor.csproj`: central package version and direct editor reference.
- Modify `src\Gamebook.Editor\Characters\CharacterReferencesViewModel.cs`: scene/entry totals.
- Modify `src\Gamebook.Editor\Dialogs\DialogService.cs`: line and usage-count confirmations.
- Modify `src\Gamebook.Editor\Validation\ValidationResultsViewModel.cs`: error/warning count labels.
- Potentially modify `src\Gamebook.Editor\Navigation\EntryBrowser\EntrySearchItem.cs`: excerpt only if exact behavior is preserved.
- Extend `src\tests\Gamebook.Desktop.Tests.Component\Editor\Characters\CharacterReferenceNavigationTests.cs`, `Editor\Dialogs\EditorDialogServiceTests.cs`, `Editor\Validation\ValidationResultsViewModelTests.cs` and `Editor\Entries\EntryCreationFlowTests.cs`.
- Review `THIRD-PARTY-NOTICES.md` and the selected package's license; add the appropriate notice if required by the license or repository policy.
- Update `docs\feature-ledger.md` when work starts and after acceptance; record actual results here, not predicted results.

Work in an isolated worktree or coordinate with the owner of the current
workspace. The checkout may contain unrelated active edits; never stash, reset,
overwrite or commit them. Do not start implementation without the user's
authorization. Run commands from the worktree root. The current UI has no
localized resources; the English inflector is not a localization solution.
No feature flag is required for these corrections and the equivalent refactor.

### Task 1: Add the dependency and reference totals

- [x] Set GBT-007 to **In progress** in the ledger, update its review date and retain its design and plan links.
- [x] Add `<PackageVersion Include="Humanizer.Core" Version="3.0.10" />` to `Directory.Packages.props` and `<PackageReference Include="Humanizer.Core" />` to the editor project. Confirm the current stable version, .NET support and license; use a different version only after checking its documented APIs. Add license notices as required. Restore as part of the next test command.
- [x] Add focused cases to `CharacterReferenceNavigationTests.cs` for `0 scenes · 0 entries`, `1 scene · 1 entry`, `1 scene · 2 entries` and `2 scenes · 1 entry`, constructing `CharacterSceneReferences` and `CharacterEntryReferences` with valid fixture-generated entry IDs. Assert through `CharactersViewModel.ReferenceSummary` or, if its internal visibility is already available, `CharacterReferencesViewModel.Summarize`; use independent counts. These are behavior-preserving characterization cases, so they need not fail first.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~CharacterReferenceNavigationTests" --nologo`. Expected: existing and new cases pass.
- [x] Replace the two manual noun branches in `Summarize` using `using Humanizer;` and numeric quantities:

  ```csharp
  var entryCount = scenes.Sum(scene => scene.Entries.Length);
  return $"{ "scene".ToQuantity(scenes.Length) } · { "entry".ToQuantity(entryCount) }";
  ```

- [x] Rerun the same filter. All cases must pass, including the independent counts. Check numeric formatting under at least one non-English current culture without claiming localized nouns; restore the culture after the test. Verify the result still uses numeric counts.

### Task 2: Character confirmation grammar

- [x] Extend `EditorDialogServiceTests.cs` with a capturing `EditorDialogFactory` override of `CreateConfirmation(ConfirmationRequest request)`. Under an Avalonia headless test, install a visible `IClassicDesktopStyleApplicationLifetime.MainWindow` as the application lifetime's main window, invoke each `DialogService` confirmation overload, capture the actual request and displayed text, then close/cancel the dialog and restore the previous lifetime/window in `finally`. The owner lookup is global: a standalone visible window alone does not reach the factory. Preserve existing collection isolation.
- [x] For line-count delete, assert complete messages for 0, 1 and 2, using e.g. `Mira`: `Delete 'Mira'? 0 lines use this character and will no longer be coloured. This cannot be undone.`, `Delete 'Mira'? 1 line uses this character and will no longer be coloured. This cannot be undone.`, and the corresponding `2 lines use` sentence. For line-count rename, assert complete messages for 0, 1 and 2. Verify cancel/confirm defaults and cancellation semantics do not change.
- [x] For both `CharacterUsageCounts` overloads, assert complete rename and delete sentences for `(0, 0)`, `(1, 2)` and `(2, 1)`. For example, rename must include `1 speaker line and 2 inline mentions will be updated. Ordinary narration is unchanged.` and delete must include `2 speaker lines and 1 inline mention will refer to an undefined character. Story text is retained. This cannot be undone.` Verify the character names and opening question too.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~EditorDialogServiceTests" --nologo`. Expected: new singular-grammar assertions fail against the old implementation.
- [x] In `DialogService.cs`, use `"line".ToQuantity(lineCount)` for line counts and choose `uses` only for `lineCount == 1`, otherwise `use`. For live confirmations prefer `"speaker line".ToQuantity(usage.SpeakerLines)` and `"inline mention".ToQuantity(usage.Mentions)` only if the focused tests prove the selected version inflects the phrase correctly; otherwise interpolate the numeric count, the qualifier and the separately inflected final noun. Do not alter confirmation title, buttons, default action, owner checks or cancellation.
- [x] Rerun the dialog filter. All new and existing cases pass; confirm the assertions inspect the text supplied to and rendered by the real confirmation dialog rather than only a new helper.

### Task 3: Validation summary grammar

- [x] Extend `ValidationResultsViewModelTests.cs` with `ValidationIssue` instances for empty, singular and mixed plural severity counts. Assert exact `No issues found`, `1 Error · 2 Warnings · 2 Info` and `2 Errors · 1 Warning · 1 Info`, preserving input category order. Assert `SeverityFilters` and selecting a severity still filter the same results. Existing `EditorValidationWorkflowTests` should retain `1 Error` and `1 Warning`.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~ValidationResultsViewModelTests|FullyQualifiedName~EditorValidationWorkflowTests" --nologo`. Expected: plural assertions fail against current `2 Error` / `2 Warning`.
- [x] In `ValidationResultsViewModel.Summary`, use numeric Humanizer quantities for `Error` and `Warning` and preserve `$"{count} Info"` for Info. Preserve `GroupBy` ordering and ` · `; do not use transformed labels in `SeverityFilters` or `MatchesSeverity`.
- [x] Rerun the validation filter and require all cases to pass.

### Task 4: Characterize and evaluate excerpt truncation

- [x] In `EntryCreationFlowTests.cs`, add exact expected excerpts for normalized empty and whitespace text; 119, 120 and 121 ASCII characters; Unicode before the boundary; and a supplementary character straddling the current UTF-16 cut. Construct the expected result from the **existing** rule: normalized input at most 120 UTF-16 code units unchanged, otherwise the first 119 code units followed by `…`. Use C# escape sequences for surrogate-boundary fixtures. Include whitespace normalization and keep the existing search-beyond-excerpt test; add a rename case showing excerpt recomputation without changing unrelated content.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests.Component\Gamebook.Desktop.Tests.Component.csproj --filter "FullyQualifiedName~EntryCreationFlowTests" --nologo`. Expected: all characterization tests pass before changing production code.
- [x] Evaluate `normalized.Truncate(MaximumExcerptLength)` from Humanizer 3.0.10 against those exact cases. If all results match, use it in `EntrySearchItem.ExcerptFrom` and rerun the same filter. Address nullable annotations without changing empty/null semantics. If any case differs, retain the original code and record the precise mismatch and decision in the verification record; do not silently change Unicode behavior.

### Task 5: Complete verification and tracking

- [x] Run a combined component filter for all four modified fixtures, then `dotnet build Gamebook.slnx --nologo` and `dotnet test Gamebook.slnx --nologo`. Use a short worktree path on Windows if nested SQLite test paths exceed platform limits. Record command results, test counts, SDK version, any failures and the excerpt decision below. Also check `git diff --check`.
- [x] Inspect direct package references, release license/notice, changed files, UI confirmation actions and `README.md` only if a user-visible explanation is needed. Keep unrelated work out of commits.
- [x] When all acceptance checks pass, mark GBT-007 **Complete**, update the ledger review date, and link this plan's verification record. If any acceptance check is unavailable or fails, leave the status non-complete and record the blocker.
- [x] Commit focused, verified slices only when authorized; use `Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>` in each commit message.

## Verification record

Verified on Windows on 2026-12-04.

- The original four component fixtures passed all 15 existing cases. Before the wording fixes, five new dialog cases reproduced the incorrect singular forms, and two validation cases reproduced the missing plurals. The new reference and excerpt cases passed against the original implementations.
- The headless test application supplies a desktop lifetime before Avalonia locks it during service registration. The dialog tests temporarily set its main window, check the text and default action in a visible dialog, and exercise button and token cancellation.
- The combined filter for the four modified fixtures and `EditorValidationWorkflowTests` passed all 50 cases. Reference totals retained numeric counts under `hu-HU`. The reader and shared UI audit found no additional counted nouns requiring this dependency.
- Humanizer's fixed-length truncation matched the original whitespace normalization and 119/120/121 UTF-16 code-unit boundary cases, including a cut between surrogate halves. The editor now uses `Truncate`. The tests also cover search beyond the excerpt and excerpt recomputation after a rename.
- Restored the direct editor reference from NuGet and included the MIT copyright and component notices in the shipped notices file. [Humanizer.Core 3.0.10](https://www.nuget.org/packages/Humanizer.Core/3.0.10) · [Upstream license](https://github.com/Humanizr/Humanizer/blob/90f0cb1d7427635f38b46350bb1dc5fca2164f2d/license.txt)
- `dotnet build Gamebook.slnx --nologo -t:Rebuild --disable-build-servers` passed with .NET SDK 10.0.404, zero warnings and zero errors. An earlier SDK 11.0.100 rebuild and all 836 solution tests also passed targeting .NET 10.
- `dotnet test Gamebook.slnx --no-build --nologo --logger trx --disable-build-servers` passed all 836 tests across eight projects with SDK 10.0.404 and runtime 10.0.15. The TRX files recorded zero failures and zero skipped tests. `git diff --check` passed.
