namespace Gamebook.Infrastructure.Tests.Component.Persistence;

internal sealed class TemporaryDatabaseDirectory : IDisposable
{
    private readonly string directoryPath;

    public TemporaryDatabaseDirectory(string testName)
    {
        directoryPath = Path.Combine(
            AppContext.BaseDirectory,
            testName,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directoryPath);
    }

    public string GetPath(string fileName) => Path.Combine(directoryPath, fileName);

    public IReadOnlyList<string> GetFilePaths() =>
        [.. Directory.GetFiles(directoryPath).OrderBy(path => path, StringComparer.Ordinal)];

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (Directory.Exists(directoryPath))
        {
            Directory.Delete(directoryPath, recursive: true);
        }
    }
}
