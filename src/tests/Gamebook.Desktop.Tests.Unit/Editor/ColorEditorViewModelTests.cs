using AutoFixture;
using Gamebook.Editor.ViewModels;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

public partial class ColorEditorViewModelTests
{
    private static GamebookFixture CreateFixture()
    {
        var fixture = new GamebookFixture();
        fixture.Customize<ColorEditorViewModel>(composer => composer.OmitAutoProperties());
        return fixture;
    }
}
