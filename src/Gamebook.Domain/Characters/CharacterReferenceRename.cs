namespace Gamebook.Domain.Characters;

public sealed record CharacterReferenceRename(CharacterName From, CharacterName To)
{
    public (string Text, int Count) Apply(string text)
    {
        var speakers = SpeakerTagParser.Rename(text, this);
        var mentions = CharacterMentionParser.Rename(speakers.Text, this);
        return (mentions.Text, speakers.Count + mentions.Count);
    }
}
