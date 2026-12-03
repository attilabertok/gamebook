using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Application.Tests.Unit.Authoring;

public partial class CharacterReferenceIndexTests
{
    public sealed class Build : CharacterReferenceIndexTests
    {
        [Theory]
        [GamebookAutoData]
        public void Should_DistinguishSpeakerAndMentionLocationsAcrossActs(EntryId id, EntryCode otherActSuffix, string prose)
        {
            const string speaker = "Ann";
            const string mentioned = "Bob";
            var otherAct = new ActId(id.Act.Value + otherActSuffix.Value);
            var first = new Entry(id, [new Paragraph($"[{speaker}]: @[{mentioned}]\n@[{speaker}]"), new Paragraph($"@[{mentioned}]")], []);
            var second = new Entry(
                new EntryId(otherAct, id.Chapter, id.Scene, id.Code),
                [new Paragraph($"[{speaker.ToUpperInvariant()}]: {prose}")],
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
            index.ForName("Cara").Should().BeEmpty();
        }
    }
}
