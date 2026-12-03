namespace Gamebook.Infrastructure.BookPreferences;

internal sealed class PhysicalPreferenceFileSystem : IDatabaseSelectionPreferenceStoreFileSystem
{
    public string ReadAllText(string path) => File.ReadAllText(path);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void WriteAllText(string path, string contents) => File.WriteAllText(path, contents);

    public void ReplaceAtomically(string temporaryPath, string destinationPath)
    {
        if (File.Exists(destinationPath))
        {
            File.Replace(temporaryPath, destinationPath, destinationBackupFileName: null);
            return;
        }

        File.Move(temporaryPath, destinationPath);
    }

    public void DeleteFile(string path) => File.Delete(path);
}
