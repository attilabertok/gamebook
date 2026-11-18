namespace Gamebook.Domain.Ids;

public readonly partial record struct ActId
{
    public static class ErrorMessage
    {
        public const string ActIdMustBeConstructedBeforeUse = "ActId must be constructed before use.";
    }
}
