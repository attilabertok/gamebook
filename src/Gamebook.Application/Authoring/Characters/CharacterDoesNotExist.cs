using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.Errors.Guards;
using Gamebook.Domain.Characters;

namespace Gamebook.Application.Authoring.Characters;

public sealed record CharacterDoesNotExist : EditorErrorBase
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
