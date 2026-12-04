using FluentAssertions;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Tests.Foundation;

public partial class OptionTests
{
    public sealed class Match : OptionTests
    {
        [Fact]
        public void Should_MapBindAndMatchTheContainedValue_When_Present()
        {
            var option = Option<int>.Some(2)
                .Map(value => value * 2)
                .Bind(value => Option<int>.Some(value + 1));

            var matched = option.Match(
                some => some.ToString(),
                () => "none");

            matched.Should().Be("5");
        }

        [Fact]
        public void Should_MatchNoneAfterMapAndBind_When_TheOptionIsEmpty()
        {
            var option = Option<int>.None()
                .Map(value => value * 2)
                .Bind(value => Option<int>.Some(value + 1));

            var matched = option.Match(
                some => some.ToString(),
                () => "none");

            matched.Should().Be("none");
        }
    }
}
