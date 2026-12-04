namespace Gamebook.UI.Operations;

public interface IBusyStateCapabilityFactory
{
    BusyStateCapability Create(string parentViewModelName, Action? onBusyChanged = null);
}
