using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class ParagraphTests
{
    public sealed class Text : ParagraphTests
    {
        [Fact]
        public void Should_RejectNullText_When_CopyingAParagraph()
        {
            FluentActions.Invoking(() => new Paragraph("Valid") with { Text = null! }).Should().ThrowExactly<ArgumentNullException>();
        }
    }
}
