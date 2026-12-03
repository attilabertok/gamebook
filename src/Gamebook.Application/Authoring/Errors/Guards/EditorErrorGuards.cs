using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;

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

    public static void ValidateItems<T>(ImmutableArray<T> items, string paramName)
        where T : class
    {
        if (items.IsDefault)
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotBeDefault, paramName);
        }

        if (items.Any(item => item is null))
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotContainNullItems, paramName);
        }
    }
}
