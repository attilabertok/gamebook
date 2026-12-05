using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common.AutoData;
using static Gamebook.Application.Testing.Common.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Unit.Authoring.Characters;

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

        [Fact]
        public void Should_IndexTheBracketedNameAndRenderTheAlias()
        {
            var entry = CreateEntry("1", paragraphs: [new Paragraph("@[Mira](Ivo)")]);

            var index = CharacterReferenceIndex.Build([entry], MentionSyntax.Aliases);
            var mention = index.ForName("Mira").Should().ContainSingle().Which;

            mention.Kind.Should().Be(CharacterReferenceKind.Mention);
            mention.Location.Should().Be(new CharacterReferenceLocation(entry.Id, 0, 0));
            mention.Excerpt.Should().Be("Ivo");
            index.ForName("Ivo").Should().BeEmpty();

            var legacy = CharacterReferenceIndex.Build([entry]);
            legacy.ForName("Mira").Should().ContainSingle().Which.Excerpt.Should().Be("Mira(Ivo)");
        }

        [Fact]
        public void Should_IgnoreMalformedEmptyAliasOnlyWhenAliasesAreEnabled()
        {
            var entry = CreateEntry("1", paragraphs: [new Paragraph("@[Missing]()")]);

            CharacterReferenceIndex.Build([entry], MentionSyntax.Aliases).ForName("Missing").Should().BeEmpty();
            CharacterReferenceIndex.Build([entry]).ForName("Missing").Should().ContainSingle();
        }

        [Fact]
        public void Should_NotIndexMentionsInsideAMalformedAliasThatCrossesLines()
        {
            var entry = CreateEntry(
                "1",
                paragraphs: [new Paragraph("@[Ann](open\n@[Bob](captain)) and @[Mira](the captain)")]);

            var index = CharacterReferenceIndex.Build([entry], MentionSyntax.Aliases);

            index.ForName("Ann").Should().BeEmpty();
            index.ForName("Bob").Should().BeEmpty();
            index.ForName("Mira").Should().ContainSingle()
                .Which.Should().Be(new CharacterReference(
                    "Mira",
                    new CharacterReferenceLocation(entry.Id, 0, 1),
                    CharacterReferenceKind.Mention,
                    "@[Bob](captain)) and the captain"));
        }

        [Fact]
        public void Should_KeepAliasTextThatLooksLikeASpeakerTagInTheExcerpt()
        {
            var entry = CreateEntry("1", paragraphs: [new Paragraph("@[Mira]([Ann]: hi)")]);

            var reference = CharacterReferenceIndex.Build([entry], MentionSyntax.Aliases)
                .ForName("Mira")
                .Should().ContainSingle().Which;

            reference.Excerpt.Should().Be("[Ann]: hi");
        }

        [Fact]
        public void Should_MapTheSpeakerPrefixToTheRenderedExcerptWhenItContainsAMention()
        {
            var entry = CreateEntry("1", paragraphs: [new Paragraph("[@[Ann]: hi")]);

            var reference = CharacterReferenceIndex.Build([entry])
                .ForName("@[Ann")
                .Should().ContainSingle().Which;

            reference.Excerpt.Should().Be("hi");
        }

        [Theory]
        [InlineData("@[X](opening)\n[Ann]: hi @[Mira](the captain)", "hi the captain")]
        [InlineData("@@[X]\n[Ann]: hi @[Mira]", "hi Mira")]
        [InlineData("@[X](open\n[@[Ann]: hi) @[Mira]", "hi) Mira")]
        [InlineData("@[X](open\n[@[Ann]: hi) @[Mira](the captain)", "hi) the captain")]
        public void Should_KeepParagraphScannerContextWhenMappingRenderedSpeakerExcerpts(
            string text,
            string expectedExcerpt)
        {
            var entry = CreateEntry("1", paragraphs: [new Paragraph(text)]);

            var reference = CharacterReferenceIndex.Build([entry], MentionSyntax.Aliases)
                .ForName("Mira")
                .Should().ContainSingle().Which;

            reference.Location.Should().Be(new CharacterReferenceLocation(entry.Id, 0, 1));
            reference.Excerpt.Should().Be(expectedExcerpt);
        }
    }
}
