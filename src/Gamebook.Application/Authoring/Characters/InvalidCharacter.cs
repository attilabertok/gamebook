using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.Errors.Guards;

namespace Gamebook.Application.Authoring.Characters;

public sealed record InvalidCharacter : EditorErrorBase
{
    public InvalidCharacter(string message)
    {
        Message = message;
    }

    public string Message
    {
        get;
        init
        {
            EditorErrorGuards.ValidateMessage(value, nameof(value));
            field = value;
        }
    }
}
