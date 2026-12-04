using System.Runtime.InteropServices;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;
using Microsoft.Data.Sqlite;
using Microsoft.Win32.SafeHandles;
using SQLitePCL;

namespace Gamebook.Infrastructure.BookFiles.Validation;

public static class GamebookDatabaseFileIdentity
{
    private const FileShare IdentitySharing = FileShare.ReadWrite | FileShare.Delete;

    public static GamebookDatabaseValidationResultBase? FindSelectionConflict(string selectedPath, string? activePath) =>
        FindSelectionConflict(activePath is null ? null : new GamebookSelectionPaths(selectedPath, activePath));

    internal static GamebookDatabaseValidationResultBase? FindSelectionConflict(GamebookSelectionPaths? paths)
    {
        if (paths is null)
        {
            return null;
        }

        var selectedFullPath = Path.GetFullPath(paths.SelectedPath);
        paths = paths with { ActivePath = Path.GetFullPath(paths.ActivePath) };
        if (string.Equals(selectedFullPath, paths.ActivePath, StringComparison.Ordinal))
        {
            return new GamebookDatabaseValidationResultBase.AlreadyOpen();
        }

        try
        {
            using var selected = File.OpenHandle(selectedFullPath, access: FileAccess.Read, share: IdentitySharing);
            return CompareToActiveFile(selected, paths);
        }
        catch (IOException exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new GamebookDatabaseValidationResultBase.Invalid(new GamebookDatabaseNotFound(paths.SelectedPath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Unavailable(paths);
        }
    }

    internal static GamebookDatabaseValidationResultBase? FindOwnedSelectionConflict(
        SqliteConnection owner,
        GamebookSelectionPaths? paths)
    {
        if (paths is null)
        {
            return null;
        }

        if (!OperatingSystem.IsWindows()
            || owner.Handle is not { } connection
            || NativeMethods.GetSqliteFileHandle(connection, "main", NativeMethods.Win32GetHandle, out var handle) != raw.SQLITE_OK)
        {
            return Unavailable(paths);
        }

        // The open SQLite connection owns this handle until it closes the source.
        using var selected = new SafeFileHandle(handle, ownsHandle: false);
        return selected.IsInvalid ? Unavailable(paths) : CompareToActiveFile(selected, paths);
    }

    private static GamebookDatabaseValidationResultBase? CompareToActiveFile(
        SafeFileHandle selected,
        GamebookSelectionPaths paths)
    {
        try
        {
            using var active = File.OpenHandle(paths.ActivePath, access: FileAccess.Read, share: IdentitySharing);
            if (!OperatingSystem.IsWindows() || !TryGetWindowsFileId(selected, out var selectedId) || !TryGetWindowsFileId(active, out var activeId))
            {
                return Unavailable(paths);
            }

            return selectedId == activeId ? new GamebookDatabaseValidationResultBase.AlreadyOpen() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Unavailable(paths);
        }
    }

    private static GamebookDatabaseValidationResultBase.Invalid Unavailable(GamebookSelectionPaths paths) =>
        new(new GamebookDatabaseIdentityUnavailable(paths.SelectedPath, paths.ActivePath));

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
