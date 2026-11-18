namespace Gamebook.Domain.Errors;

public sealed partial record EntryNotFound
{
    public static class ErrorMessage
    {
        public const string EntryIdMustNotBeDefault = "EntryId must not be default.";
    }
}
