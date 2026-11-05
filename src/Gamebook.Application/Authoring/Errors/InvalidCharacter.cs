using Gamebook.Application.Authoring.Errors.Guards;

namespace Gamebook.Application.Authoring.Errors;

public sealed record InvalidCharacter : EditorError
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
