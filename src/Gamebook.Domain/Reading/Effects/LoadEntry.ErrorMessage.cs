namespace Gamebook.Domain.Reading.Effects;

public sealed partial record LoadEntry
{
    public static class ErrorMessage
    {
        public const string EntryIdMustNotBeDefault = "EntryId must not be default.";
    }
}
