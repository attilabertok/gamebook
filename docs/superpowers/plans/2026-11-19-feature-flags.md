# Feature Flags Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Keep incomplete features hidden and inaccessible by default, while allowing developers to enable specific features for evaluation.

**Architecture:** Add a small shared, immutable feature-flag snapshot in `Gamebook.UI`, populated from an explicit registry and process environment once at startup. Pass the same snapshot to the reader and editor composition/session-switch paths; gate each future feature at both its visible entry points and action boundaries. Existing features and persistence behavior remain unchanged.

**Tech Stack:** .NET 10, Avalonia 12, Microsoft.Extensions.DependencyInjection, xUnit v3, FluentAssertions, Avalonia.Headless.

---

## Design and assumptions

**Scope and alternatives**

- **Recommended:** local environment variables, one immutable snapshot per application process, no additional package. It works offline and lets developers try a feature in the same build shipped to users.
- **Alternative:** compile-time flags are simpler but require a new build to test and can make release/debug behavior diverge.
- **Alternative:** a JSON settings file or remote flag service provides richer rollout controls but adds configuration/deployment or network complexity not justified for these desktop apps.

**Contract**

- Register each temporary feature explicitly with a stable uppercase snake-case name, e.g. `BOOK_METADATA`. Its environment variable is `GAMEBOOK_FEATURE_BOOK_METADATA`. No actual `BOOK_METADATA` flag is registered in this infrastructure-only slice: the metadata feature should introduce its own flag when implemented. Do not hide or alter an already completed feature just to demonstrate the mechanism.
- Every registered flag defaults to **off** in Debug and Release. `true` and `false`, case-insensitive and with surrounding whitespace ignored, are the only recognized values. Missing or malformed values mean off; log a warning naming a malformed flag without logging the value. Unregistered names are always off, regardless of environment variables, and cannot accidentally enable a feature.
- Flags are process-wide, not stored in a book database. Both applications use the same names and rules; each process captures its own snapshot at startup. Opening another database must retain the originating process snapshot, rather than re-reading environment variables or reverting to defaults. Environment changes take effect after restart, not mid-session. No UI settings screen, dynamic refresh, remote rollout, per-user targeting or new dependency is required.
- A disabled feature is not visible or reachable by menus, buttons, keyboard shortcuts, commands, navigation or programmatic UI action handlers. Guard the action/entry boundary as well as `IsVisible`; an invisible control or `CanExecute` alone is not enforcement. An enabled flag must expose the same behavior and error/unsaved-work handling the feature would have without a flag.
- Flags are **not security or authorization controls**. Hiding UI does not undo migrations, encrypt data or guarantee compatibility. An unfinished feature must not corrupt existing books, expose inaccessible state to existing readers, or assume a hidden UI prevents data changes. Any flagged persistence/schema change still requires compatible migrations and explicit tests for both states.
- Each temporary flag gets an owner, purpose and removal condition in the registry/comment or documentation. Once complete, remove both branches and the flag in the same cleanup; test the permanent behavior. Avoid long-lived speculative flags.

**Repository context:** Both `src\Gamebook.Desktop\DesktopComposition.cs` and `src\Gamebook.Editor\EditorComposition.cs` build Microsoft DI containers per database, including new ones when a book is switched. The UI project is already shared; `Gamebook.Domain` and `Gamebook.Application` should not depend on a UI-specific environment reader. Reader commands/actions are in `src\Gamebook.Desktop\Services\ReaderCommands.cs` and `ReaderActions.cs`; editor commands and navigation are under `src\Gamebook.Editor\Services\`. Existing structured logging reads an environment variable in `src\Gamebook.Infrastructure\Logging\ApplicationLogHost.Logging.cs`; no general feature management package is currently referenced.

**Working tree:** Inspect current files and existing staged/unstaged changes before editing. Preserve them; do not stash/reset or commit unrelated work. Do not create commits unless explicitly requested.

## Chunk 1: Snapshot and configuration

### Task 1: Baseline and flag registry

**Read:** `src\Gamebook.Desktop\DesktopComposition.cs`, `App.axaml.cs`; `src\Gamebook.Editor\EditorComposition.cs`, `App.axaml.cs`; `src\Gamebook.UI\Gamebook.UI.csproj`; existing composition and session-switch tests.
**Create:** `src\Gamebook.UI\FeatureFlags\FeatureFlagDefinition.cs`, `FeatureFlagSnapshot.cs`; `src\tests\Gamebook.Desktop.Tests\FeatureFlags\FeatureFlagSnapshotTests.cs`.

- [x] Run baseline tests before changes:

```powershell
dotnet test src\tests\Gamebook.Desktop.Tests --filter "FullyQualifiedName~StartupCompositionTests|FullyQualifiedName~DatabaseSelectionWorkflowTests" --nologo
```

Record failures and SDK version. Confirm the filters actually select tests; inspect actual test class names if necessary.

- [x] Write failing tests against the intended API using a synthetic registered `EXAMPLE` definition, not a production feature. Check missing, `true`, `TRUE`, whitespace, `false`, malformed input, unknown names, two flags with different values, and that changing the injected environment lookup after snapshot creation does not change results. Confirm malformed values generate a warning naming the flag but not the value.

Example test shape (use existing xUnit and FluentAssertions conventions):

```csharp
var values = new Dictionary<string, string?>
{
    ["GAMEBOOK_FEATURE_EXAMPLE"] = " true ",
};
var snapshot = FeatureFlagSnapshot.Create(
    [new FeatureFlagDefinition("EXAMPLE")],
    key => values.GetValueOrDefault(key));
snapshot.IsEnabled("EXAMPLE").Should().BeTrue();
values["GAMEBOOK_FEATURE_EXAMPLE"] = "false";
snapshot.IsEnabled("EXAMPLE").Should().BeTrue();
snapshot.IsEnabled("UNKNOWN").Should().BeFalse();
```

- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests --filter "FullyQualifiedName~FeatureFlagSnapshotTests" --nologo`. Expected: failure because the feature-flag types are not yet present.
- [x] Implement the minimal immutable snapshot. Validate registry names at construction (`[A-Z][A-Z0-9_]*`) and reject duplicates so configuration errors fail at startup rather than silently aliasing flags. Use an ordinal dictionary; `IsEnabled` must return false for an unknown name. Inject `Func<string, string?>` for deterministic tests; production supplies `Environment.GetEnvironmentVariable`. Parse with `bool.TryParse(value?.Trim(), out var enabled)` and default to false. Add a warning callback or logger for malformed values; do not log the supplied value. Copy definitions and resolved values into immutable/private state so later mutation of input collections cannot change the snapshot.
- [x] Run the focused tests again. Add a test proving a caller cannot mutate the supplied registry or values after construction to alter the snapshot.

### Task 2: Wire a single snapshot through each app and book switch

**Modify:** `src\Gamebook.Desktop\DesktopComposition.cs`, `src\Gamebook.Desktop\App.axaml.cs`, `src\Gamebook.Editor\EditorComposition.cs`, `src\Gamebook.Editor\App.axaml.cs`, and the existing candidate/session-switch construction paths as identified in Task 1.
**Create/modify tests:** `src\tests\Gamebook.Desktop.Tests\FeatureFlags\FeatureFlagCompositionTests.cs`; relevant existing reader/editor startup and switch tests.

- [x] Write failing composition tests proving each app resolves the same snapshot instance in its initial provider and in its replacement provider, even if the environment changes between them. The test should inject a synthetic registry/lookup; do not mutate global environment variables in parallel tests. Also verify the actual production registry has no accidental enabled unfinished features and the DI provider validates successfully.
- [x] Implement one startup snapshot for each app process, constructed once from the explicit registry and injected into every database-specific provider. Keep existing public/test constructors callable or update their direct call sites deliberately; keep `ValidateOnBuild` and `ValidateScopes`. Capture/propagate the snapshot through the existing root-switch candidate factory rather than reading the environment again. A switch failure must leave the active root and its snapshot intact.
- [x] Run:

```powershell
dotnet test src\tests\Gamebook.Desktop.Tests --filter "FullyQualifiedName~FeatureFlagCompositionTests|FullyQualifiedName~StartupCompositionTests|FullyQualifiedName~DatabaseSelectionWorkflowTests" --nologo
```

Expected: selected tests pass, including the switch case; existing reader/editor startup and book-switch behavior is unchanged.

## Chunk 2: Flagged feature contract and lifecycle

### Task 3: Prove visibility and action-boundary gating

**Tests:** `src\tests\Gamebook.Desktop.Tests\FeatureFlags\FeatureFlagGatingTests.cs`; use a small test-only feature/view model and Avalonia.Headless control in the test file. Do not add a visible experimental production feature.

- [x] Write tests for a synthetic flag in both states: off means the menu/button is not visible, command availability is false, shortcut/navigation cannot invoke it, and calling the guarded action directly causes no side effect; on means the entry point is visible and the action executes once. Include failed/cancelled action behavior so enabling a flag does not change operation guard semantics.
- [x] Add the smallest reusable production abstraction **only if** these tests and existing UI patterns establish a real shared need. Otherwise keep gating in the future feature's view model/action and document the pattern in Task 4. Do not introduce an unused flag-specific control, framework, or generic command wrapper merely to satisfy the test.
- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests --filter "FullyQualifiedName~FeatureFlagGatingTests" --nologo`; confirm both states pass. Also run existing `ReaderCommandTests` and `EditorCommandTests`; finished features must behave exactly as before.

### Task 4: Document and integrate with future work

**Modify:** `README.md`; add concise implementation guidance to `.github\copilot-instructions.md` only if consistent with existing contributor guidance.
**Read:** `docs\superpowers\plans\2026-11-18-gamebook-metadata-and-preview.md`, `docs\superpowers\plans\2026-11-18-automatic-book-schema-upgrades.md`.

- [x] Document opt-in before launching either application, for example:

```powershell
$env:GAMEBOOK_FEATURE_BOOK_METADATA = 'true'
dotnet run --project .\src\Gamebook.Editor\Gamebook.Editor.csproj
```

Clearly label this name as **illustrative until the feature registers it**, and state that restarting is required. Document how to unset it (`Remove-Item Env:\GAMEBOOK_FEATURE_BOOK_METADATA`), and note that settings are per process/environment, not per database or security controls.
- [x] Document the feature author checklist: register a default-off named flag with removal condition; propagate the snapshot to every feature entry point; guard UI and executable actions; test off/on, shortcuts, direct action and data compatibility; remove the flag after release readiness. Never silently gate mandatory database migration or validation behind a UI flag: coordinating metadata and upgrade work must preserve compatibility and backup safety regardless of visibility.
- [x] If the metadata plan is still only a plan, note this dependency in its implementation handoff rather than implementing that feature here. Do not modify its behavior or introduce an automatically enabled flag.

## Chunk 3: Final verification

### Task 5: Regression and release checks

- [x] Run the focused tests and:

```powershell
dotnet build Gamebook.slnx --nologo
dotnet test Gamebook.slnx --nologo
```

Confirm all tests pass, builds have no new warnings, and startup/provider replacement works in both apps. Report the installed SDK; if .NET 10 SDK is unavailable, do not claim a .NET 10 SDK run.
- [x] Inspect the final diff and verify only this feature's files were changed, with all prior user changes preserved. Document actual validation results and any GUI checks not performed. No commit unless requested.

## Verification record

- The 48 existing startup composition and database-selection tests passed before implementation. The new snapshot tests failed to compile until the shared API was added.
- Exact, case-insensitive comparisons after trimming enforce the two allowed values. A regression showed that `bool.TryParse` also accepted a NUL-padded `true` from an injected settings source. The final test also follows a malformed value through the production diagnostic sink and verifies that only the registered name survives.
- The production registry is empty. The metadata implementation handoff is recorded in the [feature ledger](../../feature-ledger.md) and the [author instructions](../../../README.md#feature-flags).
- Both apps loaded a generated entry from a second SQLite book and retained the exact snapshot from startup, even after the injected setting changed. Failed candidate construction kept each original provider active. [Composition tests](../../../src/tests/Gamebook.Desktop.Tests/FeatureFlags/FeatureFlagCompositionTests.cs)
- Avalonia.Headless exercised pointer activation, keyboard shortcuts, command execution and direct navigation with a test-only feature. Cancellation and error reporting used the existing operation guard. Removing the action check reproduced a disabled feature executing through direct navigation. No native GUI session was run for this infrastructure change.
- On 2026-11-25 the Debug and Release solution builds succeeded with no new warnings. The bounded full Debug suite passed all 728 tests (74 domain, 60 application, 147 infrastructure and 447 desktop). The bounded focused Release run passed all 87 tests covering flags, safe logging, startup, book selection and commands. Both runs had zero skips. The projects targeted .NET 10 using the installed SDK `11.0.100-rc.3.26522.148`. Verification using the .NET 10 SDK remains outstanding.
