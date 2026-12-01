using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Domain;

namespace Gamebook.Application.Tests.Authoring;

[Trait("Category", "Unit")]
public sealed class EntryDraftParserTests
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

    [Fact]
    public void Should_ProduceStableTextForSubsequentParsing()
    {
        var parsed = EntryDraftParser.ParseParagraphs("\r\nFirst line\r\nstill first paragraph\r\n\r\n \r\nSecond paragraph\r\n\r\n");

        var formatted = EntryDraftParser.FormatParagraphs(parsed);
        var reparsed = EntryDraftParser.ParseParagraphs(formatted);

        formatted.Should().Be("First line\nstill first paragraph\n\nSecond paragraph");
        ParagraphTexts(reparsed).Should().Equal(ParagraphTexts(parsed));
    }

    private static string[] ParagraphTexts(ImmutableArray<Paragraph> paragraphs) =>
        [.. paragraphs.Select(paragraph => paragraph.Text)];
}
