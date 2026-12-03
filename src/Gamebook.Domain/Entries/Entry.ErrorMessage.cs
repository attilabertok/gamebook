namespace Gamebook.Domain.Entries;

public sealed partial record Entry
{
    public static class ErrorMessage
    {
        public const string CollectionMustNotBeDefault = "Collection must not be default.";
        public const string CollectionMustNotContainNullItems = "Collection must not contain null items.";
    }
}
