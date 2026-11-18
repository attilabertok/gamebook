namespace Gamebook.UI;

public interface IBusyStateCapabilityFactory
{
    BusyStateCapability Create(string parentViewModelName, Action? onBusyChanged = null);
}
