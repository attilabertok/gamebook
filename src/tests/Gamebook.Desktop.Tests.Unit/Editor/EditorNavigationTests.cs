using FluentAssertions;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class EditorNavigationTests
{
    [Fact]
    public void IsDirty_compares_the_current_draft_to_its_snapshot()
    {
        var editor = EditorTestSupport.CreateEditor(new FakeGamebookStore());

        editor.NewEntry();
        editor.Prose = "Draft prose.";

        editor.IsDirty.Should().BeTrue();

        editor.Prose = string.Empty;

        editor.IsDirty.Should().BeFalse();
    }
}
