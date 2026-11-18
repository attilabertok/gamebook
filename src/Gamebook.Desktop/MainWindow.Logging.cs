using Gamebook.Desktop.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop;

public partial class MainWindow
{
    private readonly ILoggerFactory loggerFactory;

    private static ILoggerFactory CreateDesignTimeLoggerFactory() => NullLoggerFactory.Instance;

    private ILogger<ReaderActions> CreateReaderActionsLogger() => loggerFactory.CreateLogger<ReaderActions>();
}
