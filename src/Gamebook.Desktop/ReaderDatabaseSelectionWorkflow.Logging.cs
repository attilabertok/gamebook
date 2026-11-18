using Gamebook.UI.Operations;

namespace Gamebook.Desktop;

public sealed partial class ReaderDatabaseSelectionWorkflow
{
    private static InvalidOperationException DescribeSelectionFailure(InvalidOperationException exception) =>
        OperationFailureLogging.MarkExpected(exception, "DatabaseSelectionRejected");
}
