namespace Gamebook.Infrastructure.Persistence;

internal interface IDatabaseSelectionPreferenceStoreExclusiveAccess
{
    void Execute(Action action);
}
