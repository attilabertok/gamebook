namespace Gamebook.Infrastructure.Persistence;

public interface IRecentBookStore
{
    IReadOnlyList<string> Load();

    void Record(string databasePath);
}
