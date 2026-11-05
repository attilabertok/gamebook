namespace Gamebook.Application.Authoring.Errors.Guards;

internal static partial class EditorErrorGuards
{
    internal static class ErrorMessage
    {
        public const string EntryIdMustNotBeDefault = "EntryId must not be default.";
        public const string MessageMustNotBeBlank = "Message must not be blank.";
        public const string CollectionMustNotBeDefault = "Collection must not be default.";
        public const string CollectionMustNotContainNullItems = "Collection must not contain null items.";
    }
}
