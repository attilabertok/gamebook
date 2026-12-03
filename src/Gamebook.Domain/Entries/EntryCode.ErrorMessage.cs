namespace Gamebook.Domain.Entries;

public readonly partial record struct EntryCode
{
    public static class ErrorMessage
    {
        public const string EntryCodeMustBeConstructedBeforeUse = "EntryCode must be constructed before use.";
    }
}
