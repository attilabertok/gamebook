using System.Collections.Immutable;
using FluentAssertions;
using FluentAssertions.Collections;
using Gamebook.Domain.Reading;

namespace Gamebook.Testing.Common.CustomAssertions;

public sealed class ReadingFrameStackAssertions(ImmutableStack<ReadingFrame> instance) : GenericCollectionAssertions<
    ImmutableStack<ReadingFrame>,
    ReadingFrame,
    ReadingFrameStackAssertions>(instance)
{
    protected override string Identifier => "reading frame stack";

    [CustomAssertion]
    public AndConstraint<ReadingFrameStackAssertions> HaveTrails(params string[][] expectedTrails)
    {
        Subject.Should().NotBeNull();

        var actualTrails = Subject
            .Select(frame => frame.Trail.Select(entry => entry.Id.Code.Value).ToArray())
            .ToArray();

        actualTrails.Should().Equal(
            expectedTrails,
            (actual, expected) => actual.SequenceEqual(expected));

        return new AndConstraint<ReadingFrameStackAssertions>(this);
    }
}
