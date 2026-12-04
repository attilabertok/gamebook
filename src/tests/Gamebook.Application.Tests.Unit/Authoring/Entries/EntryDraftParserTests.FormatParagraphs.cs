using FluentAssertions;
using Gamebook.Application.Authoring.Entries;

namespace Gamebook.Application.Tests.Unit.Authoring.Entries;

public partial class EntryDraftParserTests
{
    public sealed class FormatParagraphs : EntryDraftParserTests
    {
        [Fact]
        public void Should_ProduceStableTextForSubsequentParsing()
        {
            var parsed = EntryDraftParser.ParseParagraphs("\r\nFirst line\r\nstill first paragraph\r\n\r\n \r\nSecond paragraph\r\n\r\n");

            var formatted = EntryDraftParser.FormatParagraphs(parsed);
            var reparsed = EntryDraftParser.ParseParagraphs(formatted);

            formatted.Should().Be("First line\nstill first paragraph\n\nSecond paragraph");
            ParagraphTexts(reparsed).Should().Equal(ParagraphTexts(parsed));
        }
    }
}
