using Gamebook.UI.Operations;

namespace Gamebook.Desktop.BookSelection;

public sealed partial class ReaderDatabaseSelectionWorkflow
{
    private static InvalidOperationException DescribeSelectionFailure(InvalidOperationException exception) =>
        OperationFailureLogging.MarkExpected(exception, "DatabaseSelectionRejected");
}
