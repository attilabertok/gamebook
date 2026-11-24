using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;
using Microsoft.Win32.SafeHandles;
using SQLitePCL;

namespace Gamebook.Infrastructure.Persistence;

public static class GamebookDatabaseFileIdentity
{
    private const FileShare IdentitySharing = FileShare.ReadWrite | FileShare.Delete;

    public static GamebookDatabaseValidationResult? FindSelectionConflict(string selectedPath, string? activePath)
    {
        if (activePath is null)
        {
            return null;
        }

        var selectedFullPath = Path.GetFullPath(selectedPath);
        var activeFullPath = Path.GetFullPath(activePath);
        if (string.Equals(selectedFullPath, activeFullPath, StringComparison.Ordinal))
        {
            return new GamebookDatabaseValidationResult.AlreadyOpen();
        }

        try
        {
            using var selected = File.OpenHandle(selectedFullPath, access: FileAccess.Read, share: IdentitySharing);
            return CompareToActiveFile(selected, selectedPath, activeFullPath);
        }
        catch (IOException exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new GamebookDatabaseValidationResult.Invalid(new GamebookDatabaseNotFound(selectedPath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Unavailable(selectedPath, activeFullPath);
        }
    }

    internal static GamebookDatabaseValidationResult? FindOwnedSelectionConflict(
        SqliteConnection owner,
        string selectedPath,
        string? activePath)
    {
        if (activePath is null)
        {
            return null;
        }

        if (!OperatingSystem.IsWindows()
            || owner.Handle is not { } connection
            || NativeMethods.GetSqliteFileHandle(connection, "main", NativeMethods.Win32GetHandle, out var handle) != raw.SQLITE_OK)
        {
            return Unavailable(selectedPath, activePath);
        }

        // The open SQLite connection owns this handle until it closes the source.
        using var selected = new SafeFileHandle(handle, ownsHandle: false);
        return selected.IsInvalid ? Unavailable(selectedPath, activePath) : CompareToActiveFile(selected, selectedPath, activePath);
    }

    private static GamebookDatabaseValidationResult? CompareToActiveFile(
        SafeFileHandle selected,
        string selectedPath,
        string activePath)
    {
        try
        {
            using var active = File.OpenHandle(activePath, access: FileAccess.Read, share: IdentitySharing);
            if (!OperatingSystem.IsWindows() || !TryGetWindowsFileId(selected, out var selectedId) || !TryGetWindowsFileId(active, out var activeId))
            {
                return Unavailable(selectedPath, activePath);
            }

            return selectedId == activeId ? new GamebookDatabaseValidationResult.AlreadyOpen() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Unavailable(selectedPath, activePath);
        }
    }

    private static GamebookDatabaseValidationResult.Invalid Unavailable(string selectedPath, string activePath) =>
        new(new GamebookDatabaseIdentityUnavailable(selectedPath, activePath));

    private static bool TryGetWindowsFileId(SafeFileHandle handle, out WindowsFileId fileId) =>
        NativeMethods.GetFileInformationByHandleEx(handle, NativeMethods.FileIdInfo, out fileId, Marshal.SizeOf<WindowsFileId>()) != 0
        && fileId.HasIdentifier;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct WindowsFileId(ulong VolumeSerialNumber, ulong FileIdLow, ulong FileIdHigh)
    {
        public bool HasIdentifier => FileIdLow != 0 || FileIdHigh != 0;
    }

    private static class NativeMethods
    {
        public const int FileIdInfo = 18;
        public const int Win32GetHandle = 29;

        [DllImport("kernel32.dll", ExactSpelling = true)]
        public static extern int GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass, out WindowsFileId info, int size);

        [DllImport("e_sqlite3", EntryPoint = "sqlite3_file_control", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi, ExactSpelling = true)]
        public static extern int GetSqliteFileHandle(sqlite3 connection, string database, int op, out IntPtr handle);
    }
}
