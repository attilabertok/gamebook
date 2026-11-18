# CommunityToolkit Character Item Trial Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Evaluate whether CommunityToolkit.Mvvm reduces `CharacterItemViewModel` boilerplate without changing its behavior.

**Architecture:** Replace the view model's hand-written `INotifyPropertyChanged` implementation with `ObservableObject` and its `SetProperty` helper. Keep its explicit dependent notifications, color editor subscription, public API and application behavior unchanged. The trial is limited to this one editor view model; do not change commands, DI, other view models or the reader.

**Tech Stack:** .NET 10, Avalonia 12, CommunityToolkit.Mvvm 8.4.2, xUnit v3, FluentAssertions 7, StyleCop.

**Status:** All four tasks implemented and evaluated on `spike/communitytoolkit-character-item` (2026-11-18). Recommendation: retain the narrow pilot and plan staged notification adoption. See [decision and planning handoff](../../communitytoolkit-mvvm-pilot-report.md) for measured behavior/API/source changes, 541 passing tests, native evidence, SDK limits and next-agent inputs. Existing work remains uncommitted as required by this plan.

**Checkout caveat:** concurrent edits subsequently moved the toolkit into the shared base/UI library. They were preserved and evaluated separately: 544 tests and the same behavior observations pass. The report distinguishes that broader current checkout from the exact original one-class pilot; no concurrent application code was overwritten.

---

## Chunk 1: Trial and evaluation

### File map and safety

- Modify `Directory.Packages.props`: centrally manage `CommunityToolkit.Mvvm` version 8.4.2.
- Modify `src\Gamebook.Editor\Gamebook.Editor.csproj`: reference the toolkit without a version.
- Modify `src\Gamebook.Editor\ViewModels\CharacterItemViewModel.cs`: use the toolkit without changing the externally observable behavior.
- Create `src\tests\Gamebook.Desktop.Tests\Editor\CharacterItemViewModelTests.cs`: characterize notification and pending-color behavior.
- Existing relevant tests: `src\tests\Gamebook.Desktop.Tests\Editor\CharactersViewModelTests.cs`, `ColorEditorViewModelTests.cs`, and `PendingCharacterColourTests.cs`.

The worktree already contains user changes, including in the package manifest and target view model. Read the current files and status before editing; preserve and integrate those changes. Do not stash, reset, overwrite the worktree, commit unrelated content, or assume a clean branch. Record the baseline view-model source in a session artifact outside the repository so the trial can be compared or selectively undone without losing existing work. Do not create a commit unless explicitly requested.

### Task 1: Establish the baseline

- [x] Inspect the files listed above and record the status of the trial files:

```powershell
git status --short -- Directory.Packages.props src\Gamebook.Editor\Gamebook.Editor.csproj src\Gamebook.Editor\ViewModels\CharacterItemViewModel.cs src\tests\Gamebook.Desktop.Tests\Editor\CharacterItemViewModelTests.cs
```

- [x] Record the target view-model file's current contents and line count in the session workspace. The comparison must be against this current worktree version, not `HEAD`:

```powershell
Get-Content src\Gamebook.Editor\ViewModels\CharacterItemViewModel.cs | Measure-Object -Line
```

- [x] Run the existing focused tests:

```powershell
dotnet test src\tests\Gamebook.Desktop.Tests --no-restore --filter "FullyQualifiedName~CharactersViewModelTests|FullyQualifiedName~ColorEditorViewModelTests|FullyQualifiedName~PendingCharacterColourTests" --nologo
```

Expected: all selected tests pass. If dependencies are missing, restore once and rerun. If another baseline failure occurs, record it; do not attribute it to the trial or silently fix unrelated code.

### Task 2: Characterize behavior before migration

**Files:** Create `src\tests\Gamebook.Desktop.Tests\Editor\CharacterItemViewModelTests.cs`.

- [x] Add these tests against the existing implementation:

```csharp
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class CharacterItemViewModelTests
{
    [Fact]
    public void EditName_normalizes_null_and_notifies_only_when_the_value_changes()
    {
        var item = CreateItem();
        var changes = new List<string?>();
        item.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        item.EditName = null!;
        item.EditName.Should().BeEmpty();
        item.EditName = string.Empty;

        changes.Should().Equal(nameof(CharacterItemViewModel.EditName));
    }

    [Fact]
    public void Editing_and_reverting_color_updates_pending_state_and_dependents()
    {
        var item = CreateItem();
        var original = item.PersistedColor;
        var changes = new List<string?>();
        item.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        item.ColorEditor.Hex = "#123456";

        item.Color.Should().Be(NameColor.FromRgb(0x12, 0x34, 0x56));
        item.IsColorPending.Should().BeTrue();
        item.HasPendingColour.Should().BeTrue();
        item.CanApplyColour.Should().BeTrue();
        changes.Should().Contain(
            [
                nameof(CharacterItemViewModel.Color),
                nameof(CharacterItemViewModel.SwatchBrush),
                nameof(CharacterItemViewModel.IsColorPending),
                nameof(CharacterItemViewModel.HasPendingColour),
                nameof(CharacterItemViewModel.CanApplyColour),
            ]);

        item.Revert();

        item.Color.Should().Be(original);
        item.IsColorPending.Should().BeFalse();
        item.HasPendingColour.Should().BeFalse();
        item.CanApplyColour.Should().BeFalse();
    }

    [Fact]
    public void Invalid_hex_and_mark_persisted_preserve_notifications_and_pending_state()
    {
        var item = CreateItem();
        var changes = new List<string?>();
        item.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        item.ColorEditor.Hex = "#invalid";
        item.HasPendingColour.Should().BeTrue();
        item.CanApplyColour.Should().BeFalse();
        changes.Should().Contain(nameof(CharacterItemViewModel.HasPendingColour));
        changes.Should().Contain(nameof(CharacterItemViewModel.CanApplyColour));

        item.ColorEditor.Hex = "#123456";
        changes.Clear();
        item.MarkPersisted(item.Color);

        item.IsColorPending.Should().BeFalse();
        item.HasPendingColour.Should().BeFalse();
        item.CanApplyColour.Should().BeFalse();
        changes.Should().Equal(
            nameof(CharacterItemViewModel.PersistedColor),
            nameof(CharacterItemViewModel.IsColorPending),
            nameof(CharacterItemViewModel.HasPendingColour),
            nameof(CharacterItemViewModel.CanApplyColour));

        changes.Clear();
        item.MarkPersisted(item.Color);
        changes.Should().Contain(nameof(CharacterItemViewModel.PersistedColor));
    }

    private static CharacterItemViewModel CreateItem()
    {
        var name = CharacterName.Create("Ann").Match(
            static value => value,
            static error => throw new InvalidOperationException(error.Message));
        return new CharacterItemViewModel(new Character(name, NameColor.Default));
    }
}
```

- [x] Run `dotnet test src\tests\Gamebook.Desktop.Tests --no-restore --filter "FullyQualifiedName~CharacterItemViewModelTests" --nologo`. Expected: all three tests pass **before** migration. These are characterization tests for existing behavior, so a red run is not expected; investigate any failure rather than changing the asserted behavior to accommodate the toolkit.

### Task 3: Migrate one view model

**Files:** `Directory.Packages.props`, `src\Gamebook.Editor\Gamebook.Editor.csproj`, `src\Gamebook.Editor\ViewModels\CharacterItemViewModel.cs`.

- [x] Add the centrally managed version alongside the existing package versions:

```xml
<PackageVersion Include="CommunityToolkit.Mvvm" Version="8.4.2" />
```

Add the project reference alongside the existing package references:

```xml
<PackageReference Include="CommunityToolkit.Mvvm" />
```

- [x] Restore after the manifest changes:

```powershell
dotnet restore Gamebook.slnx
```

Expected: restore succeeds without package version conflicts. Investigate rather than changing unrelated versions if it fails.

- [x] In `CharacterItemViewModel.cs`, remove `using System.Runtime.CompilerServices;`, add `using CommunityToolkit.Mvvm.ComponentModel;`, and change the class declaration to:

```csharp
public sealed class CharacterItemViewModel : ObservableObject
```

Remove the class's own `PropertyChanged` event and private `OnPropertyChanged` method; keep `using System.ComponentModel;` for the color editor's `PropertyChangedEventArgs`. Replace only the `EditName` setter body with:

```csharp
set => SetProperty(ref editName, value ?? string.Empty);
```

Keep all other properties and existing `OnPropertyChanged(nameof(...))` calls intact; they now use `ObservableObject`'s protected method. In particular, do not suppress the existing notifications when `MarkPersisted` receives the same color. Do not change the color editor, event subscription, swatch or UI bindings.

Source-generated properties are deliberately not used in this initial trial: the `EditName` setter must normalize null *before* comparison and assignment, and `MarkPersisted` intentionally raises notifications even for an equal value. Consider generated properties only if their public accessors, normalization and notifications can be shown equivalent by the characterization tests; do not trade behavior for fewer lines.

- [x] Run the characterization and existing focused tests:

```powershell
dotnet test src\tests\Gamebook.Desktop.Tests --no-restore --filter "FullyQualifiedName~CharacterItemViewModelTests|FullyQualifiedName~CharactersViewModelTests|FullyQualifiedName~ColorEditorViewModelTests|FullyQualifiedName~PendingCharacterColourTests" --nologo
```

Expected: all selected tests pass. Fix trial-caused failures without weakening the assertions.

### Task 4: Verify and decide

- [x] Run the editor/desktop test project and the solution build:

```powershell
dotnet test src\tests\Gamebook.Desktop.Tests --no-restore --nologo
dotnet build Gamebook.slnx --no-restore --nologo
```

Expected: all tests pass, build succeeds, and there are no new toolkit or StyleCop warnings. Compare any existing warnings with the baseline.

- [x] Compare the final view-model file with the saved pre-trial version: count source lines removed, note whether `ObservableObject` made the notification logic clearer, and identify any additional package/analyzer or maintenance cost. Report actual results rather than assuming fewer lines mean a better design.

- [x] Recommend **retain** only if behavior is preserved and the reduction in boilerplate is worth the dependency; otherwise recommend **revert the trial**. Reverting, if chosen, must selectively undo only this trial's changes while preserving all pre-existing work. Do not extend the trial to commands or other view models without a separate decision.
