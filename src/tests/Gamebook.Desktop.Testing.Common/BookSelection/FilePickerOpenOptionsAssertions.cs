using Avalonia.Platform.Storage;
using FluentAssertions;
using FluentAssertions.Primitives;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

public class FilePickerOpenOptionsAssertions(FilePickerOpenOptions instance)
    : ReferenceTypeAssertions<FilePickerOpenOptions, FilePickerOpenOptionsAssertions>(instance)
{
    protected override string Identifier => "file picker open options";

    [CustomAssertion]
    public AndConstraint<FilePickerOpenOptionsAssertions> HavePatternsEquivalentTo(
        IEnumerable<string> expectedPatterns)
    {
        Subject.Should().NotBeNull();

        Subject!.FileTypeFilter!
            .SelectMany(x => x.Patterns!)
            .Should()
            .BeEquivalentTo(expectedPatterns);

        return new AndConstraint<FilePickerOpenOptionsAssertions>(this);
    }
}
