using Avalonia.Platform.Storage;
using FluentAssertions;
using FluentAssertions.Collections;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

public class FilePickerFileTypeCollectionAssertions(IEnumerable<FilePickerFileType> instance)
    : GenericCollectionAssertions<FilePickerFileType>(instance)
{
    protected override string Identifier => "file picker type collection";

    [CustomAssertion]
    public AndConstraint<FilePickerFileTypeCollectionAssertions>
        BeEquivalentTo(
            IEnumerable<FilePickerFileType> expected,
            string because = "",
            params object[] becauseArgs)
    {
        Subject.Should().NotBeNull();

        Subject.Should().BeEquivalentTo(expected.SelectMany(e => e.Patterns!), because, becauseArgs);

        return new AndConstraint<FilePickerFileTypeCollectionAssertions>(this);
    }
}
