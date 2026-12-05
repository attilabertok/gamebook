namespace Gamebook.Domain.Characters;

public sealed record CharacterReferenceRename(CharacterName From, CharacterName To, MentionSyntax Syntax = MentionSyntax.Legacy)
{
    public (string Text, int Count) Apply(string text) =>
        Apply(text, Syntax);

    public (string Text, int Count) Apply(string text, MentionSyntax syntax)
    {
        var speakers = SpeakerTagParser.Rename(text, this);
        var mentions = CharacterMentionParser.Rename(speakers.Text, this, syntax);
        return (mentions.Text, speakers.Count + mentions.Count);
    }
}
