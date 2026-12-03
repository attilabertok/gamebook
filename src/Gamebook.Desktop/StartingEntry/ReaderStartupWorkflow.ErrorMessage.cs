using Gamebook.Domain.Errors;

namespace Gamebook.Desktop.StartingEntry;

public sealed partial class ReaderStartupWorkflow
{
    internal static class ErrorMessage
    {
        public const string CouldNotLoadEntryIds = "Could not load entry ids.";
        public const string CouldNotLoadTheConfiguredStartEntry = "Could not load the configured start entry.";
        public const string CouldNotSaveTheConfiguredStartEntry = "Could not save the configured start entry.";
        public const string CouldNotRestoreThePreviousConfiguredStartEntry = "Could not restore the previous configured start entry.";
        public const string StartEntryRollbackFailure = "StartEntryRollbackFailure";
        public const string UnknownReaderError = "Unknown reader error.";

        public static string CreateMissingEntryMessage(EntryNotFound notFound) => $"Missing entry {notFound.Id.Format()}";
    }
}
