using FluentAssertions;
using FluentAssertions.Primitives;
using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

public class DatabaseFilePickerResultAssertions(DatabaseFilePickerResultBase instance) :
    ReferenceTypeAssertions<DatabaseFilePickerResultBase, DatabaseFilePickerResultAssertions>(instance)
{
    protected override string Identifier => "database file picker result";

    public AndConstraint<DatabaseFilePickerResultAssertions> BeSelectedWithPath(
        string expectedPath,
        string because = "",
        params object[] becauseArgs)
    {
        Subject.Should().BeOfType<DatabaseFilePickerResultBase.Selected>().Which.Path.Should().Be(expectedPath, because, becauseArgs);

        return new AndConstraint<DatabaseFilePickerResultAssertions>(this);
    }
}
