using Microsoft.Extensions.Logging;

namespace Gamebook.UI.Operations;

public partial class BusyStateCapabilityFactory(ILoggerFactory loggerFactory) : IBusyStateCapabilityFactory
{
    public BusyStateCapability Create(string parentViewModelName, Action? onBusyChanged = null)
    {
        return new BusyStateCapability(parentViewModelName, onBusyChanged, CreateBusyStateLogger());
    }
}
