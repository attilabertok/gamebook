namespace Gamebook.Domain.Ids;

public readonly partial record struct SceneId
{
    public static class ErrorMessage
    {
        public const string? SceneIdMustBeConstructedBeforeUse = "SceneId must be constructed before use.";
    }
}
