using System.Collections.Immutable;
using Microsoft.Extensions.Logging;

namespace Gamebook.UI;

public class BusyStateCapabilityFactory(ILoggerFactory loggerFactory) : IBusyStateCapabilityFactory
{
    private readonly ILoggerFactory loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));

    public BusyStateCapability Create(string parentViewModelName, Action? onBusyChanged = null)
    {
        return new BusyStateCapability(parentViewModelName, onBusyChanged, loggerFactory.CreateLogger<BusyStateCapability>());
    }
}
