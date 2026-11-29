using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using GameBook.Testing.Common;

namespace Gamebook.Application.Tests.Authoring;

public sealed class CharacterReferenceIndexTests
{
    [Fact]
    public void Index_distinguishes_speakers_mentions_and_full_scene_locations()
    {
        var fixture = new GamebookFixture();
        var speaker = fixture.Create<CharacterName>().Value;
        var mentioned = fixture.Create<CharacterName>().Value;
        var id = fixture.Create<EntryId>();
        var otherAct = new ActId(id.Act.Value + fixture.Create<EntryCode>().Value);
        var first = new Entry(id, [new Paragraph($"[{speaker}]: @[{mentioned}]\n@[{speaker}]"), new Paragraph($"@[{mentioned}]")], []);
        var second = new Entry(
            new EntryId(otherAct, id.Chapter, id.Scene, id.Code),
            [new Paragraph($"[{speaker.ToUpperInvariant()}]: {fixture.Data.Lorem.Sentence()}")],
            []);

        var index = CharacterReferenceIndex.Build([first, second]);
        var references = index.ForName(speaker.ToLowerInvariant());

        references.Should().HaveCount(3);
        references.Count(reference => reference.Kind == CharacterReferenceKind.Speaker).Should().Be(2);
        index.UsageFor(speaker).SpeakerLines.Should().Be(2);
        index.UsageFor(speaker).Mentions.Should().Be(1);
        references.Select(reference => reference.Location.EntryId.Act).Distinct().Should().HaveCount(2);
        var mentions = index.ForName(mentioned);
        mentions.Should().OnlyContain(reference => reference.Kind == CharacterReferenceKind.Mention);
        mentions.Select(reference => reference.Location).Should().Equal(
            new CharacterReferenceLocation(id, 0, 0), new CharacterReferenceLocation(id, 1, 0));
        references.Should().Contain(reference => reference.Location == new CharacterReferenceLocation(id, 0, 1));
        index.ForName(fixture.Create<CharacterName>().Value).Should().BeEmpty();
    }
}
