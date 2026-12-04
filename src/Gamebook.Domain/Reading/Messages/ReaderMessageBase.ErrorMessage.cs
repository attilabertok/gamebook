namespace Gamebook.Domain.Reading.Messages;

public abstract partial record ReaderMessageBase
{
    public static class ErrorMessage
    {
        public const string EntryIdMustNotBeDefault = "EntryId must not be default.";
    }
}
