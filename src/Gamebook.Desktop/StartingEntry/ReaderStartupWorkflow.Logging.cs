using Gamebook.Domain.Errors;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.StartingEntry;

public sealed partial class ReaderStartupWorkflow
{
    private readonly ILoggerFactory loggerFactory;

    private static Exception DescribeExpectedFailure(Exception exception, ReaderErrorBase error) => OperationFailureLogging.MarkExpected(exception, error.GetType().Name);

    private ILogger<EntryPickerViewModel> CreatePickerLogger() => loggerFactory.CreateLogger<EntryPickerViewModel>();
}
