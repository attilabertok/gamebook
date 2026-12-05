using System.Collections.Frozen;

namespace Gamebook.Infrastructure.Logging;

internal static class DiagnosticEventCatalog
{
    private static readonly FrozenSet<(int Id, string Template)> Events = new[]
    {
        (1001, "Application window ready"),
        (1002, "Book activated: {BookId}"),
        (1003, "Application resources could not be released during shutdown"),
        (1004, "The application window could not be shown during startup"),
        (1005, "Startup host discarded"),
        (1010, "Application services initialized"),
        (1011, "Application services could not initialize"),
        (1012, "Application startup cleanup failed"),
        (1020, "Application starting"),
        (1021, "Application shutting down"),
        (1022, "Application terminated unexpectedly"),
        (1023, "Unobserved background task failed"),
        (1024, "Unhandled process exception; terminating: {IsTerminating}"),
        (2001, "UI callback {OperationName} returned in {ElapsedMilliseconds} ms"),
        (2002, "UI operation {OperationName} cancelled"),
        (2003, "UI operation {OperationName} rejected: {FailureKind}"),
        (2004, "UI operation {OperationName} failed"),
        (3001, "Reading started at entry {EntryKey}"),
        (3002, "Reading restarted at entry {EntryKey}"),
        (3003, "Choice target requested: {EntryKey}"),
        (3004, "Character palette unavailable; using default text colours: {FailureKind}"),
        (3005, "Character palette unavailable; using default text colours"),
        (3006, "Previous starting entry could not be restored after initialization failed"),
        (3010, "Reader action {ReaderAction} finished: {Outcome}"),
        (3011, "Reader action {ReaderAction} cancelled"),
        (4001, "Entry {EntryKey} saved with {ParagraphCount} paragraphs and {ChoiceCount} choices"),
        (4002, "Entry save rejected: {FailureKind}"),
        (4003, "Entry {EntryKey} deleted"),
        (4010, "Character operation rejected: {FailureKind}"),
        (4011, "Character operation failed"),
        (5001, "Database migration started"),
        (5002, "Database migration completed in {ElapsedMilliseconds} ms"),
        (5010, "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}"),
        (5011, "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}"),
        (5012, "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}"),
        (5013, "Loading character palette failed with database code {DatabaseErrorCode}"),
        (5020, "Book database created: {BookId}"),
        (5021, "Book database creation failed"),
        (5030, "Book database upgraded: {BookId}"),
        (5031, "Book database upgrade failed during {DatabaseOperation}: {BookId}"),
        (5032, "Book database upgrade canceled during {DatabaseOperation}: {BookId}"),
        (5033, "Book database upgrade rejected during {DatabaseOperation}: {BookId}"),
        (5060, "Recent books could not be read"),
        (5061, "Recent books could not be saved after opening a book"),
        (6001, "Property changed: {PropertyName}"),
        (6002, "Property value changed: {PropertyName}"),
        (6010, "{ParentViewModelName} entering busy state. Busy count: {BusyCount}"),
        (6011, "{ParentViewModelName} exiting busy state. Busy count: {BusyCount}"),
        (6020, "Ignoring invalid setting for feature flag {FlagName}. The feature is disabled."),
    }.ToFrozenSet();

    public static bool Contains(int eventId, string template) => Events.Contains((Id: eventId, Template: template));
}
