using Gamebook.Application.Authoring.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Editor.ViewModels;

public sealed partial class CharactersViewModel
{
    private readonly ILogger<CharactersViewModel> logger;

    private static ILogger<CharactersViewModel> ResolveLogger(ILogger<CharactersViewModel>? logger) => logger ?? NullLogger<CharactersViewModel>.Instance;

    private Task<bool> ReportFailureAsync(EditorError error)
    {
        LogCharacterRejection(error);
        return ReportFailureAsync(FormatError(error));
    }

    private void LogCharacterRejection(EditorError error) => LogCharacterOperationRejected(error.GetType().Name);

    [LoggerMessage(EventId = 4010, Level = LogLevel.Warning, Message = "Character operation rejected: {FailureKind}")]
    private partial void LogCharacterOperationRejected(string failureKind);

    [LoggerMessage(EventId = 4011, Level = LogLevel.Error, Message = "Character operation failed")]
    private partial void LogCharacterOperationFailed(Exception exception);
}
