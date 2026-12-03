using Gamebook.UI.Operations;

namespace Gamebook.Editor.BookSelection;

public sealed partial class EditorDatabaseSelectionWorkflow
{
    private static InvalidOperationException DescribeSelectionFailure(InvalidOperationException exception) =>
        OperationFailureLogging.MarkExpected(exception, "DatabaseSelectionRejected");

    private static InvalidOperationException DescribeCreationFailure(InvalidOperationException exception) =>
        OperationFailureLogging.MarkExpected(exception, "DatabaseCreationFailed");
}
