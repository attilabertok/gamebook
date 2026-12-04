using System.Text.Json;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters;

public partial class CharacterItemViewModelTests(ITestOutputHelper output)
{
    protected ITestOutputHelper Output { get; } = output;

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
        Output.WriteLine("MVVM-PILOT:" + JsonSerializer.Serialize(new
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
