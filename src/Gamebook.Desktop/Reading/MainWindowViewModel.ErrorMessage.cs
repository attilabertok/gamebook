using Gamebook.Domain.Entries;

namespace Gamebook.Desktop.Reading;

public sealed partial class MainWindowViewModel
{
    public sealed class ErrorMessage
    {
        public const string TheSelectedDatabaseDoesNotHaveAConfiguredStartEntry = "The selected database does not have a configured start entry.";

        public static string CreateStartEntryLoadFailureMessage(EntryId selectedStartEntryId)
            => string.Format(Template.CouldNotLoadTheConfiguredStartEntry, selectedStartEntryId.Format());

        public static string CreateChoiceTargetLoadFailureMessage(Choice choice)
            => string.Format(Template.CouldNotLoadTheSelectedChoiceTarget, choice.Target.Format());

        public static string CreateStartEntryReloadFailureMessage(EntryId currentStart)
            => string.Format(Template.CouldNotReloadTheConfiguredStartEntry, currentStart.Format());

        public sealed class Template
        {
            public const string CouldNotLoadTheConfiguredStartEntry = "Could not load the configured start entry {0}.";
            public const string CouldNotLoadTheSelectedChoiceTarget = "Could not load the selected choice target {0}.";
            public const string CouldNotReloadTheConfiguredStartEntry = "Could not reload the configured start entry {0}.";
        }
    }
}
