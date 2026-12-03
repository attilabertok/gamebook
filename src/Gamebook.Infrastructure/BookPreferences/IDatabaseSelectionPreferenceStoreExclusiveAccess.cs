namespace Gamebook.Infrastructure.BookPreferences;

internal interface IDatabaseSelectionPreferenceStoreExclusiveAccess
{
    void Execute(Action action);
}
