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

        Assert.Equal("5", matched);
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

        Assert.Equal("missing", matched);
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

        Assert.Equal("5", matched);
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

        Assert.Equal("none", matched);
    }

    [Fact]
    public void DefaultResult_RejectsMatchingUntilInitialized()
    {
        var result = default(Result<int, string>);

        Assert.Throws<InvalidOperationException>(() => result.Match(
            success => success.ToString(),
            error => error));
    }

    [Fact]
    public void Result_BindRejectsUninitializedReturnedResult()
    {
        var result = Result<int, string>.Success(1);

        Assert.Throws<InvalidOperationException>(() => result.Bind<int>(_ => default));
    }
}
