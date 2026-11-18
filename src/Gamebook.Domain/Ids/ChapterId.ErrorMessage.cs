namespace Gamebook.Domain.Ids;

public readonly partial record struct ChapterId
{
    public static class ErrorMessage
    {
        public const string ChapterIdMustBeConstructedBeforeUse = "ChapterId must be constructed before use.";
    }
}
