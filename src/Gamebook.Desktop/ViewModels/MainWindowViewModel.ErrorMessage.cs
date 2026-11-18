using Gamebook.Domain.Errors;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    public sealed class ErrorMessage
    {
        public const string CouldNotLoadEntryIds = "Could not load entry ids.";
        public const string CouldNotLoadTheConfiguredStartEntry = "Could not load the configured start entry.";
        public const string CouldNotSaveTheConfiguredStartEntry = "Could not save the configured start entry.";
        public const string TheSelectedDatabaseDoesNotHaveAConfiguredStartEntry = "The selected database does not have a configured start entry.";
        public const string CouldNotRestoreThePreviousConfiguredStartEntry = "Could not restore the previous configured start entry.";
        public const string StartEntryRollbackFailure = "StartEntryRollbackFailure";
        public const string UnknownReaderError = "Unknown reader error.";

        public static string CreateStartEntryLoadFailureMessage(EntryId selectedStartEntryId)
            => string.Format(Template.CouldNotLoadTheConfiguredStartEntry, selectedStartEntryId.Format());

        public static string CreateChoiceTargetLoadFailureMessage(Choice choice)
            => string.Format(Template.CouldNotLoadTheSelectedChoiceTarget, choice.Target.Format());

        public static string CreateStartEntryReloadFailureMessage(EntryId currentStart)
            => string.Format(Template.CouldNotReloadTheConfiguredStartEntry, currentStart.Format());

        public static string CreateMissingEntryMessage(EntryNotFound notFound)
            => string.Format(Template.MissingEntry, notFound.Id.Format());

        public sealed class Template
        {
            public const string CouldNotLoadTheConfiguredStartEntry = "Could not load the configured start entry {0}.";
            public const string CouldNotLoadTheSelectedChoiceTarget = "Could not load the selected choice target {0}.";
            public const string CouldNotReloadTheConfiguredStartEntry = "Could not reload the configured start entry {0}.";
            public const string MissingEntry = "Missing entry {0}";
        }
    }
}
