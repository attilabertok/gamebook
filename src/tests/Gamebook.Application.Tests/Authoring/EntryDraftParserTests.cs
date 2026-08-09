using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Domain;

namespace Gamebook.Application.Tests.Authoring;

public sealed class EntryDraftParserTests
{
    [Fact]
    public void ParseParagraphs_EmptyInput_ReturnsNoParagraphs()
    {
        var paragraphs = EntryDraftParser.ParseParagraphs("");

        Assert.Empty(paragraphs);
    }

    [Fact]
    public void ParseParagraphs_OneParagraph_ReturnsSingleParagraph()
    {
        var paragraphs = EntryDraftParser.ParseParagraphs("You wake in a library.");

        Assert.Equal(["You wake in a library."], ParagraphTexts(paragraphs));
    }

    [Fact]
    public void ParseParagraphs_RepeatedBlankSeparators_DoNotCreateEmptyParagraphs()
    {
        var paragraphs = EntryDraftParser.ParseParagraphs("First paragraph.\n\n \n\t\nSecond paragraph.");

        Assert.Equal(["First paragraph.", "Second paragraph."], ParagraphTexts(paragraphs));
    }

    [Fact]
    public void ParseParagraphs_LfLineEndings_PreserveParagraphContent()
    {
        var paragraphs = EntryDraftParser.ParseParagraphs("First line\nstill first paragraph\n\nSecond paragraph");

        Assert.Equal(
            ["First line\nstill first paragraph", "Second paragraph"],
            ParagraphTexts(paragraphs));
    }

    [Fact]
    public void ParseParagraphs_CrlfLineEndings_AreNormalized()
    {
        var paragraphs = EntryDraftParser.ParseParagraphs("First line\r\nstill first paragraph\r\n\r\nSecond paragraph");

        Assert.Equal(
            ["First line\nstill first paragraph", "Second paragraph"],
            ParagraphTexts(paragraphs));
    }

    [Fact]
    public void ParseParagraphs_UnicodeText_IsPreserved()
    {
        var paragraphs = EntryDraftParser.ParseParagraphs("Árvíztűrő tükörfúrógép.\n\n魔法の本を開く。");

        Assert.Equal(["Árvíztűrő tükörfúrógép.", "魔法の本を開く。"], ParagraphTexts(paragraphs));
    }

    [Fact]
    public void ParseParagraphs_LeadingAndTrailingSeparators_AreIgnored()
    {
        var paragraphs = EntryDraftParser.ParseParagraphs("\n \nFirst paragraph.\n\nSecond paragraph.\n\t\n");

        Assert.Equal(["First paragraph.", "Second paragraph."], ParagraphTexts(paragraphs));
    }

    [Fact]
    public void FormatParagraphs_NormalizesToStableCanonicalText()
    {
        var parsed = EntryDraftParser.ParseParagraphs("\r\nFirst line\r\nstill first paragraph\r\n\r\n \r\nSecond paragraph\r\n\r\n");

        var formatted = EntryDraftParser.FormatParagraphs(parsed);
        var reparsed = EntryDraftParser.ParseParagraphs(formatted);

        Assert.Equal("First line\nstill first paragraph\n\nSecond paragraph", formatted);
        Assert.Equal(ParagraphTexts(parsed), ParagraphTexts(reparsed));
    }

    private static string[] ParagraphTexts(ImmutableArray<Paragraph> paragraphs) =>
        paragraphs.Select(paragraph => paragraph.Text).ToArray();
}
