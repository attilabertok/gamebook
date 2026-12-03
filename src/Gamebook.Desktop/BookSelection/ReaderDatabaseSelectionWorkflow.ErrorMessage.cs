namespace Gamebook.Desktop.BookSelection;

public sealed partial class ReaderDatabaseSelectionWorkflow
{
    public static class ErrorMessage
    {
        public const string OpeningUnavailableMessage = "Opening database files is not available on this system.";
        public const string NonLocalSelectionMessage = "The selected database must be a local file.";
        public const string TheDatabaseSelectionResultIsNotRecognized = "The database selection result is not recognized.";
    }
}
