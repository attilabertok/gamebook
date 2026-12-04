using Gamebook.Editor.Characters.Colors;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Characters.Colors;

public partial class ColorEditorViewModelTests
{
    private static GamebookFixture CreateFixture()
    {
        var fixture = new GamebookFixture();
        fixture.Customize<ColorEditorViewModel>(composer => composer.OmitAutoProperties());
        return fixture;
    }
}
