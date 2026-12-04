using AutoFixture.Idioms;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common;

namespace Gamebook.Domain.Tests.Entries;

public partial class TypedIdentifierTests
{
    public sealed class Constructor : TypedIdentifierTests
    {
        [Theory]
        [InlineData(typeof(ActId))]
        [InlineData(typeof(ChapterId))]
        [InlineData(typeof(SceneId))]
        [InlineData(typeof(EntryCode))]
        public void Should_RejectNullText_When_ConstructingAnIdentifier(Type identifierType)
        {
            var constructor = identifierType.GetConstructor([typeof(string)])
                ?? throw new InvalidOperationException($"{identifierType.Name} must have a public text constructor.");

            new GuardClauseAssertion(new GamebookFixture()).Verify(constructor);
        }
    }
}
