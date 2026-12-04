using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;

namespace Gamebook.Desktop.Tests.Unit.Editor.Entries;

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
