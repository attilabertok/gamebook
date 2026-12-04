using System.ComponentModel;
using System.Runtime.InteropServices;
using Gamebook.Infrastructure.BookFiles.Validation;
using Microsoft.Data.Sqlite;

namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public sealed partial class GamebookDatabaseUpgradeService
{
    private static string PublishBackup(string privatePath, string databasePath)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Durable backup publication requires a Windows filesystem.");
        }

        for (var suffix = 0; ; suffix++)
        {
            var path = suffix == 0 ? $"{databasePath}.pre-upgrade.bak" : $"{databasePath}.pre-upgrade.{suffix}.bak";
            if (Path.Exists(path + "-journal") || Path.Exists(path + "-wal") || Path.Exists(path + "-shm"))
            {
                continue;
            }

            // Publish on the same volume without replacement and wait for the rename to reach disk.
            if (NativeMethods.MoveFileExW(privatePath, path, NativeMethods.MoveFileWriteThrough))
            {
                return path;
            }

            var error = Marshal.GetLastPInvokeError();
            if (error != NativeMethods.ErrorFileExists && error != NativeMethods.ErrorAlreadyExists && !Directory.Exists(path))
            {
                throw new Win32Exception(error);
            }
        }
    }

    private async Task<string> CreateVerifiedBackupAsync(SqliteConnection owner, GamebookDatabaseClassificationBase.Upgradeable source)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(source.DatabasePath))!;
        var privatePath = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        await using (File.Open(privatePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
        }

        try
        {
            await using (var destination = ExistingConnection(privatePath, SqliteOpenMode.ReadWrite))
            {
                destination.Open();
                backup(owner, destination);
                if (!Equals(Scalar(destination, "PRAGMA journal_mode=DELETE"), "delete"))
                {
                    throw new IOException("Could not make the backup standalone.");
                }
            }

            // Once the online copy returns, finish verifying and publishing it even if cancellation arrived.
            await using (var snapshot = ExistingConnection(privatePath, SqliteOpenMode.ReadOnly))
            {
                snapshot.Open();
                var state = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(snapshot, privatePath, CancellationToken.None);
                if (state is not GamebookDatabaseClassificationBase.Upgradeable saved ||
                    !saved.AppliedMigrationIds.SequenceEqual(source.AppliedMigrationIds) ||
                    !Equals(Scalar(snapshot, "PRAGMA quick_check"), "ok"))
                {
                    throw new InvalidDataException("The backup failed verification.");
                }
            }

            await using (var file = File.Open(privatePath, FileMode.Open, FileAccess.Write, FileShare.Read))
            {
                file.Flush(flushToDisk: true);
            }

            return privatePath;
        }
        catch
        {
            foreach (var extension in new[] { "-wal", "-shm", "-journal", string.Empty })
            {
                try
                {
                    File.Delete(privatePath + extension);
                }
                catch (IOException)
                {
                    // Cleanup must preserve the recovery outcome and any published backup.
                }
                catch (UnauthorizedAccessException)
                {
                    // An incomplete private file is never reported as a usable backup.
                }
            }

            throw;
        }
    }

    private static class NativeMethods
    {
        public const int ErrorFileExists = 80;
        public const int ErrorAlreadyExists = 183;
        public const uint MoveFileWriteThrough = 0x8;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MoveFileExW(string source, string destination, uint flags);
    }
}
