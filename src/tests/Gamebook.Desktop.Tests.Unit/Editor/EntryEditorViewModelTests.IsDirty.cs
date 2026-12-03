using FluentAssertions;

namespace Gamebook.Desktop.Tests.Editor;

public partial class EntryEditorViewModelTests
{
    public sealed class IsDirty : EntryEditorViewModelTests
    {
        [Fact]
        public void Should_ReportADirtyDraftOnlyWhileItDiffersFromItsSnapshot()
        {
            var editor = EditorTestSupport.CreateEditor(new FakeGamebookStore());

            editor.NewEntry();
            editor.Prose = "Draft prose.";

            editor.IsDirty.Should().BeTrue();

            editor.Prose = string.Empty;

            editor.IsDirty.Should().BeFalse();
        }
    }
}
