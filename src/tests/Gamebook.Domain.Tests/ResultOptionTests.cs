using FluentAssertions;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Tests;

public sealed class ResultOptionTests
{
    [Fact]
    public void Result_Success_MapBindAndMatch_UseSuccessBranch()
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
    public void Result_Failure_MapAndBind_PreserveFailure()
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
    public void Option_Some_MapBindAndMatch_UseContainedValue()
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
    public void Option_None_MapBindAndMatch_UseNoneBranch()
    {
        var option = Option<int>.None()
            .Map(value => value * 2)
            .Bind(value => Option<int>.Some(value + 1));

        var matched = option.Match(
            some => some.ToString(),
            () => "none");

        matched.Should().Be("none");
    }

    [Fact]
    public void DefaultResult_RejectsMatchingUntilInitialized()
    {
        var result = default(Result<int, string>);

        FluentActions.Invoking(() => result.Match(
            success => success.ToString(),
            error => error)).Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void Result_BindRejectsUninitializedReturnedResult()
    {
        var result = Result<int, string>.Success(1);

        FluentActions.Invoking(() => result.Bind<int>(_ => default)).Should().ThrowExactly<InvalidOperationException>();
    }
}
