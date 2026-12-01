using FluentAssertions;

namespace Gamebook.Domain.Tests;

public sealed class ParagraphTests
{
    [Fact]
    public void Should_RejectNullTextAtConstruction()
    {
        FluentActions.Invoking(() => new Paragraph(null!)).Should().ThrowExactly<ArgumentNullException>();
    }

    [Fact]
    public void Should_RejectNullText_When_CopyingAParagraph()
    {
        FluentActions.Invoking(() => new Paragraph("Valid") with { Text = null! }).Should().ThrowExactly<ArgumentNullException>();
    }
}
