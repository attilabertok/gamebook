using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Reading;
using Gamebook.Testing.Common;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Unit.StoryPresentation;

public partial class ReaderStoryProjectionTests
{
    public sealed class Build : ReaderStoryProjectionTests
    {
        [Fact]
        public void Should_LocateTheCurrentPassageByOccurrence_When_APathRevisitsAnEntry()
        {
            var fixture = new GamebookFixture();
            var first = fixture.Create<Entry>();
            var second = fixture.Create<Entry>();
            var frame = new ReadingFrame(
                [first, second, first],
                [new Choice(fixture.Data.Lorem.Sentence(), second.Id), new Choice(fixture.Data.Lorem.Sentence(), first.Id)]);
            var presentation = ReaderStoryProjection.Build(frame, CharacterPalette.Empty);
            presentation.CurrentPassageStartIndex.Match(index => index, () => throw new InvalidOperationException())
                .Should().Be(first.Paragraphs.Length + second.Paragraphs.Length + 4);
            presentation.Items.SelectMany(item => item.Lines.Select(line => line.Text))
                .Should().Equal(frame.Story.SelectMany(item => item.Lines.Select(line => line.Text)));
            new ReadingFrame([first]).Equals(frame).Should().BeFalse();
        }
    }
}
