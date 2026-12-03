namespace Gamebook.Infrastructure.BookPreferences;

public interface IDatabaseSelectionPreferenceStore
{
    string? Load();

    void Save(string databasePath);
}
