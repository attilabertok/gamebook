using Gamebook.Application.Authoring.Errors;
using Gamebook.UI.Operations;

namespace Gamebook.Editor.Workspace;

public sealed partial class MainWindowViewModel
{
    private static InvalidOperationException DescribeExpectedFailure(InvalidOperationException exception, EditorErrorBase error) =>
        OperationFailureLogging.MarkExpected(exception, error.GetType().Name);
}
