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
        var first = new Entry(id, [new Paragraph($"[{speaker}]: @[{mentioned}]\n@[{speaker}]")], []);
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
        references.Select(reference => reference.EntryId.Act).Distinct().Should().HaveCount(2);
        index.ForName(mentioned).Should().ContainSingle().Which.Kind.Should().Be(CharacterReferenceKind.Mention);
        index.ForName(fixture.Create<CharacterName>().Value).Should().BeEmpty();
    }
}
