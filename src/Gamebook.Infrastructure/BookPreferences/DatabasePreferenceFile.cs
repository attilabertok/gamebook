using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Gamebook.Infrastructure.BookPreferences;

internal static class DatabasePreferenceFile
{
    public static bool TryNormalizeBookPath(string? path, [NotNullWhen(true)] out string? fullPath)
    {
        fullPath = null;
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return false;
        }

        try
        {
            var normalized = Path.GetFullPath(path);
            var root = Path.GetPathRoot(normalized);
            if (root is null || Path.GetFileName(path) is "" or "." or "..")
            {
                return false;
            }

            var segments = normalized[root.Length..].Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
            var invalid = Path.GetInvalidFileNameChars();
            if (segments.Any(segment => segment.IndexOfAny(invalid) >= 0))
            {
                return false;
            }

            fullPath = normalized;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public static void WriteAtomically(IDatabaseSelectionPreferenceStoreFileSystem fileSystem, string path, string contents)
    {
        var directory = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("The preference path must have a parent directory.");
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        fileSystem.CreateDirectory(directory);

        try
        {
            fileSystem.WriteAllText(temporaryPath, contents);
            fileSystem.ReplaceAtomically(temporaryPath, path);
        }
        finally
        {
            DeleteSilently(fileSystem, temporaryPath);
        }
    }

    public static void DeleteSilently(IDatabaseSelectionPreferenceStoreFileSystem fileSystem, string path)
    {
        try
        {
            fileSystem.DeleteFile(path);
        }
        catch (Exception exception) when (IsInvalidPreference(exception))
        {
        }
    }

    public static bool IsInvalidPreference(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException;
}
