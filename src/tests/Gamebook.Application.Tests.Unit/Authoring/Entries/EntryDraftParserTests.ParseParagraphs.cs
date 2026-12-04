using FluentAssertions;
using Gamebook.Application.Authoring.Entries;

namespace Gamebook.Application.Tests.Unit.Authoring.Entries;

public partial class EntryDraftParserTests
{
    public sealed class ParseParagraphs : EntryDraftParserTests
    {
        [Fact]
        public void Should_ReturnNoParagraphs_When_InputIsEmpty()
        {
            var paragraphs = EntryDraftParser.ParseParagraphs(string.Empty);

            paragraphs.Should().BeEmpty();
        }

        [Fact]
        public void Should_ReturnOneParagraph_When_InputContainsASingleParagraph()
        {
            var paragraphs = EntryDraftParser.ParseParagraphs("You wake in a library.");

            ParagraphTexts(paragraphs).Should().Equal(["You wake in a library."]);
        }

        [Fact]
        public void Should_IgnoreRepeatedBlankSeparators()
        {
            var paragraphs = EntryDraftParser.ParseParagraphs("First paragraph.\n\n \n\t\nSecond paragraph.");

            ParagraphTexts(paragraphs).Should().Equal(["First paragraph.", "Second paragraph."]);
        }

        [Fact]
        public void Should_PreserveLineFeedsWithinParagraphs()
        {
            var paragraphs = EntryDraftParser.ParseParagraphs("First line\nstill first paragraph\n\nSecond paragraph");

            ParagraphTexts(paragraphs).Should().Equal(["First line\nstill first paragraph", "Second paragraph"]);
        }

        [Fact]
        public void Should_NormalizeCarriageReturnLineFeedPairs()
        {
            var paragraphs = EntryDraftParser.ParseParagraphs("First line\r\nstill first paragraph\r\n\r\nSecond paragraph");

            ParagraphTexts(paragraphs).Should().Equal(["First line\nstill first paragraph", "Second paragraph"]);
        }

        [Fact]
        public void Should_PreserveUnicodeParagraphText()
        {
            var paragraphs = EntryDraftParser.ParseParagraphs("Árvíztűrő tükörfúrógép.\n\n魔法の本を開く。");

            ParagraphTexts(paragraphs).Should().Equal(["Árvíztűrő tükörfúrógép.", "魔法の本を開く。"]);
        }

        [Fact]
        public void Should_IgnoreLeadingAndTrailingSeparators()
        {
            var paragraphs = EntryDraftParser.ParseParagraphs("\n \nFirst paragraph.\n\nSecond paragraph.\n\t\n");

            ParagraphTexts(paragraphs).Should().Equal(["First paragraph.", "Second paragraph."]);
        }
    }
}
