namespace Gamebook.Domain.Messages;

public abstract partial record ReaderMessage
{
    public sealed class ErrorMessage
    {
        public const string EntryIdMustNotBeDefault = "EntryId must not be default.";
    }
}
