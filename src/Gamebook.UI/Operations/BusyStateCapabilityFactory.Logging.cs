using Microsoft.Extensions.Logging;

namespace Gamebook.UI.Operations;

public partial class BusyStateCapabilityFactory
{
    private readonly ILoggerFactory loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));

    private ILogger<BusyStateCapability> CreateBusyStateLogger() => loggerFactory.CreateLogger<BusyStateCapability>();
}
