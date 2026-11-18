namespace Gamebook.Domain;

public sealed record CharacterReferenceRename(CharacterName From, CharacterName To)
{
    public (string Text, int Count) Apply(string text)
    {
        var speakers = SpeakerTagParser.Rename(text, From.Value, To.Value);
        var mentions = CharacterMentionParser.Rename(speakers.Text, From.Value, To.Value);
        return (mentions.Text, speakers.Count + mentions.Count);
    }
}
