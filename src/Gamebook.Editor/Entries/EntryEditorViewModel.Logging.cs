using Gamebook.Application.Authoring.Errors;
using Gamebook.UI.Operations;

namespace Gamebook.Editor.Entries;

public sealed partial class EntryEditorViewModel
{
    private static InvalidOperationException DescribeExpectedFailure(InvalidOperationException exception, EditorError error) =>
        OperationFailureLogging.MarkExpected(exception, error.GetType().Name);
}
