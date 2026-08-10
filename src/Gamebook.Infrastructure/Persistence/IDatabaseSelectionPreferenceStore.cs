namespace Gamebook.Infrastructure.Persistence;

public interface IDatabaseSelectionPreferenceStore
{
    string? Load();

    void Save(string databasePath);
}
