using FluentAssertions;
using FluentAssertions.Primitives;
using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

public class DatabaseFilePickerResultAssertions(DatabaseFilePickerResult instance) :
    ReferenceTypeAssertions<DatabaseFilePickerResult, DatabaseFilePickerResultAssertions>(instance)
{
    protected override string Identifier => "database file picker result";

    public AndConstraint<DatabaseFilePickerResultAssertions> BeSelectedWithPath(
        string expectedPath,
        string because = "",
        params object[] becauseArgs)
    {
        Subject.Should().BeOfType<DatabaseFilePickerResult.Selected>().Which.Path.Should().Be(expectedPath, because, becauseArgs);

        return new AndConstraint<DatabaseFilePickerResultAssertions>(this);
    }
}
