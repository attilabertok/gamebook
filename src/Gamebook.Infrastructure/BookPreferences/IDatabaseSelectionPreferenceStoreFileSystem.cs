namespace Gamebook.Infrastructure.BookPreferences;

internal interface IDatabaseSelectionPreferenceStoreFileSystem
{
    string ReadAllText(string path);

    void CreateDirectory(string path);

    void WriteAllText(string path, string contents);

    void ReplaceAtomically(string temporaryPath, string destinationPath);

    void DeleteFile(string path);
}
