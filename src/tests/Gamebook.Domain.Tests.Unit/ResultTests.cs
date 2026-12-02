using FluentAssertions;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Tests;

public sealed class ResultTests
{
    [Fact]
    public void Should_MapBindAndMatchTheValue_When_TheResultIsSuccessful()
    {
        var result = Result<int, string>.Success(2)
            .Map(value => value * 2)
            .Bind(value => Result<int, string>.Success(value + 1));

        var matched = result.Match(
            success => success.ToString(),
            error => error);

        matched.Should().Be("5");
    }

    [Fact]
    public void Should_PreserveTheErrorThroughMapAndBind_When_TheResultIsAFailure()
    {
        var result = Result<int, string>.Failure("missing")
            .Map(value => value * 2)
            .Bind(value => Result<int, string>.Success(value + 1));

        var matched = result.Match(
            success => success.ToString(),
            error => error);

        matched.Should().Be("missing");
    }

    [Fact]
    public void Should_RejectMatch_When_TheResultIsUninitialized()
    {
        var result = default(Result<int, string>);

        FluentActions.Invoking(() => result.Match(
            success => success.ToString(),
            error => error)).Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void Should_RejectBind_When_TheContinuationReturnsAnUninitializedResult()
    {
        var result = Result<int, string>.Success(1);

        FluentActions.Invoking(() => result.Bind<int>(_ => default)).Should().ThrowExactly<InvalidOperationException>();
    }
}
