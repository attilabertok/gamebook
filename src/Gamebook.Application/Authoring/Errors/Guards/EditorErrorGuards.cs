using Gamebook.Application.Authoring.ValidationIssues;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring.Errors.Guards;

internal static partial class EditorErrorGuards
{
    public static void ValidateEntryId(EntryId entryId, string paramName)
    {
        try
        {
            _ = entryId.Act;
        }
        catch (InvalidOperationException exception)
        {
            throw new ArgumentException(ErrorMessage.EntryIdMustNotBeDefault, paramName, exception);
        }
    }

    public static void ValidateCharacterName(CharacterName name, string paramName)
    {
        if (name is null)
        {
            throw new ArgumentNullException(paramName);
        }
    }

    public static void ValidateMessage(string message, string paramName)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException(ErrorMessage.MessageMustNotBeBlank, paramName);
        }
    }

    public static void ValidateIssues(ImmutableArray<EntryValidationIssue> issues, string paramName)
    {
        if (issues.IsDefault)
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotBeDefault, paramName);
        }

        if (issues.Any(issue => issue is null))
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotContainNullItems, paramName);
        }
    }

    public static void ValidateReferences(ImmutableArray<EntryReference> references, string paramName)
    {
        if (references.IsDefault)
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotBeDefault, paramName);
        }

        if (references.Any(reference => reference is null))
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotContainNullItems, paramName);
        }
    }
}
