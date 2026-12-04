using FluentAssertions;
using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Tests.Entries;

public partial class ParagraphTests
{
    public sealed class Constructor : ParagraphTests
    {
        [Fact]
        public void Should_RejectNullTextAtConstruction()
        {
            FluentActions.Invoking(() => new Paragraph(null!)).Should().ThrowExactly<ArgumentNullException>();
        }
    }
}
