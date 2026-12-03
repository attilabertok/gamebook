namespace Gamebook.Domain.Entries;

public readonly partial record struct SceneId
{
    public static class ErrorMessage
    {
        public const string? SceneIdMustBeConstructedBeforeUse = "SceneId must be constructed before use.";
    }
}
