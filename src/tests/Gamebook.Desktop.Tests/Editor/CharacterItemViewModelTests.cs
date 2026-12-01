using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;
using GameBook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

[Trait("Category", "Unit")]
public sealed class CharacterItemViewModelTests(ITestOutputHelper output)
{
    [Fact]
    public void EditName_normalizes_null_and_notifies_only_when_the_value_changes()
    {
        var fixture = CreateFixture();
        var item = fixture.Create<CharacterItemViewModel>();
        var changes = ObserveChanges(item);
        var changing = new List<string?>();
        var namesBeforeChange = new List<string>();

        // Compile the same probe before and after this sealed type gains the optional interface.
        if ((object)item is INotifyPropertyChanging observable)
        {
            observable.PropertyChanging += (_, args) =>
            {
                changing.Add(args.PropertyName);
                namesBeforeChange.Add(item.EditName);
            };
        }

        item.EditName = null!;
        item.EditName.Should().BeEmpty();
        item.EditName = string.Empty;
        changes.Should().Equal(nameof(CharacterItemViewModel.EditName));
        Report("normalized-name", item, changes);
        output.WriteLine("MVVM-PILOT-API:" + JsonSerializer.Serialize(new
        {
            BaseType = item.GetType().BaseType!.FullName,
            OriginalName = item.Name.Value,
            Interfaces = item.GetType().GetInterfaces().Select(type => type.FullName).Order().ToArray(),
            PublicMembers = item.GetType().GetMembers(BindingFlags.Public | BindingFlags.Instance).Select(member => member.ToString()).Order().ToArray(),
            PropertyChanging = changing,
            NamesBeforeChange = namesBeforeChange,
        }));
    }

    [Fact]
    public void Editing_and_reverting_color_updates_pending_state_and_dependents()
    {
        var fixture = CreateFixture();
        var item = fixture.Create<CharacterItemViewModel>();
        var original = item.PersistedColor;
        var changed = DifferentColor(original);
        var changes = ObserveChanges(item);
        item.ColorEditor.Hex = changed.Hex;
        item.Color.Should().Be(changed);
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
        Report("edited-colour", item, changes);

        changes.Clear();
        item.Revert();
        item.Color.Should().Be(original);
        item.IsColorPending.Should().BeFalse();
        item.HasPendingColour.Should().BeFalse();
        item.CanApplyColour.Should().BeFalse();
        Report("reverted-colour", item, changes);
    }

    [Fact]
    public void Invalid_hex_and_mark_persisted_preserve_notifications_and_pending_state()
    {
        var fixture = CreateFixture();
        var item = fixture.Create<CharacterItemViewModel>();
        var changes = ObserveChanges(item);
        item.ColorEditor.Hex = "#" + fixture.Data.Random.String2(8);
        item.HasPendingColour.Should().BeTrue();
        item.CanApplyColour.Should().BeFalse();
        changes.Should().Contain(nameof(CharacterItemViewModel.HasPendingColour));
        changes.Should().Contain(nameof(CharacterItemViewModel.CanApplyColour));
        Report("invalid-colour", item, changes);

        changes.Clear();
        item.ColorEditor.Hex = DifferentColor(item.PersistedColor).Hex;
        Report("corrected-colour", item, changes);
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
        Report("persisted-colour", item, changes);

        changes.Clear();
        item.MarkPersisted(item.Color);
        changes.Should().Equal(
            nameof(CharacterItemViewModel.PersistedColor),
            nameof(CharacterItemViewModel.IsColorPending),
            nameof(CharacterItemViewModel.HasPendingColour),
            nameof(CharacterItemViewModel.CanApplyColour));
        Report("persisted-equal-colour", item, changes);
    }

    private static GamebookFixture CreateFixture()
    {
        var fixture = new GamebookFixture();
        fixture.Customize<CharacterItemViewModel>(composer => composer.OmitAutoProperties());
        return fixture;
    }

    private static NameColor DifferentColor(NameColor color) =>
        NameColor.FromRgb((byte)(color.R ^ byte.MaxValue), color.G, color.B);

    private static List<string?> ObserveChanges(CharacterItemViewModel item)
    {
        var changes = new List<string?>();
        item.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        return changes;
    }

    private void Report(string scenario, CharacterItemViewModel item, List<string?> changes) =>
        output.WriteLine("MVVM-PILOT:" + JsonSerializer.Serialize(new
        {
            Scenario = scenario,
            PropertyChanged = changes,
            item.EditName,
            Color = item.Color.Hex,
            PersistedColor = item.PersistedColor.Hex,
            item.ColorEditor.Hex,
            item.ColorEditor.HexError,
            item.IsColorPending,
            item.HasPendingColour,
            item.CanApplyColour,
        }));
}
