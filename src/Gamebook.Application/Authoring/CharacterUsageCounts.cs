namespace Gamebook.Application.Authoring;

public sealed record CharacterUsageCounts(int SpeakerLines, int Mentions)
{
    public int Total => SpeakerLines + Mentions;
}
