using Gamebook.Desktop.Navigation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Reading;

public partial class MainWindow
{
    private readonly ILoggerFactory loggerFactory;

    private static ILoggerFactory CreateDesignTimeLoggerFactory() => NullLoggerFactory.Instance;

    private ILogger<ReaderActions> CreateReaderActionsLogger() => loggerFactory.CreateLogger<ReaderActions>();
}
