namespace Gamebook.Domain.Effects;

public sealed partial record LoadEntry
{
    public sealed class ErrorMessage
    {
        public const string EntryIdMustNotBeDefault = "EntryId must not be default.";
    }
}
