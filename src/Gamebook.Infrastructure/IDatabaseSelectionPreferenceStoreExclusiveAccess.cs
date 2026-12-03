namespace Gamebook.Infrastructure;

internal interface IDatabaseSelectionPreferenceStoreExclusiveAccess
{
    void Execute(Action action);
}
