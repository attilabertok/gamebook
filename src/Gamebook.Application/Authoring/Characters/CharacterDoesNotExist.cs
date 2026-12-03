using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.Errors.Guards;

namespace Gamebook.Application.Authoring.Characters;

public sealed record CharacterDoesNotExist : EditorError
{
    public CharacterDoesNotExist(CharacterName name)
    {
        Name = name;
    }

    public CharacterName Name
    {
        get;
        init
        {
            EditorErrorGuards.ValidateCharacterName(value, nameof(value));
            field = value;
        }
    }
}
