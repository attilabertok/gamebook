using FluentAssertions;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Tests.Foundation;

public partial class ResultTests
{
    public sealed class Bind : ResultTests
    {
        [Fact]
        public void Should_RejectBind_When_TheContinuationReturnsAnUninitializedResult()
        {
            var result = Result<int, string>.Success(1);

            FluentActions.Invoking(() => result.Bind<int>(_ => default)).Should().ThrowExactly<InvalidOperationException>();
        }
    }
}
