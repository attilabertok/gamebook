using Avalonia.Platform.Storage;
using FluentAssertions;
using FluentAssertions.Primitives;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

public class FilePickerSaveOptionsAssertions(FilePickerSaveOptions instance)
    : ReferenceTypeAssertions<FilePickerSaveOptions, FilePickerSaveOptionsAssertions>(instance)
{
    protected override string Identifier => "file picker save options";

    [CustomAssertion]
    public AndConstraint<FilePickerSaveOptionsAssertions> HavePatternsEquivalentTo(
        IEnumerable<string> expectedPatterns,
        string because = "",
        params object[] becauseArgs)
    {
        Subject.Should().NotBeNull();

        Subject!.FileTypeChoices!
            .SelectMany(x => x.Patterns!)
            .Should()
            .BeEquivalentTo(expectedPatterns, because, becauseArgs);

        return new AndConstraint<FilePickerSaveOptionsAssertions>(this);
    }

    [CustomAssertion]
    public AndConstraint<FilePickerSaveOptionsAssertions> HaveDefaultExtension(
        string expectedExtension,
        string because = "",
        params object[] becauseArgs)
    {
        Subject.Should().NotBeNull();
        Subject!.DefaultExtension.Should().Be(expectedExtension, because, becauseArgs);

        return new AndConstraint<FilePickerSaveOptionsAssertions>(this);
    }
}
