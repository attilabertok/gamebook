namespace Gamebook.Domain.Entries;

public readonly partial record struct ChapterId
{
    public static class ErrorMessage
    {
        public const string ChapterIdMustBeConstructedBeforeUse = "ChapterId must be constructed before use.";
    }
}
