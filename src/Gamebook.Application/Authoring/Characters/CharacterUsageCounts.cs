namespace Gamebook.Application.Authoring.Characters;

public sealed record CharacterUsageCounts(int SpeakerLines, int Mentions)
{
    public int Total => SpeakerLines + Mentions;
}
