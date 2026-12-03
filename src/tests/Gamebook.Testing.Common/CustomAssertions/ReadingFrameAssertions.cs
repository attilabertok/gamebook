using FluentAssertions;
using FluentAssertions.Primitives;
using Gamebook.Domain.Reading;

namespace Gamebook.Testing.Common.CustomAssertions;

public sealed class ReadingFrameAssertions(ReadingFrame instance)
    : ReferenceTypeAssertions<ReadingFrame, ReadingFrameAssertions>(instance)
{
    protected override string Identifier => "reading frame";

    [CustomAssertion]
    public AndConstraint<ReadingFrameAssertions> HaveTrail(params string[] expectedCodes)
    {
        Subject.Should().NotBeNull();
        Subject.Trail
            .Select(entry => entry.Id.Code.Value)
            .Should()
            .Equal(expectedCodes);

        return new AndConstraint<ReadingFrameAssertions>(this);
    }

    [CustomAssertion]
    public AndConstraint<ReadingFrameAssertions> HaveTranscript(params string[] expectedTexts)
    {
        Subject.Should().NotBeNull();
        Subject.Transcript
            .Select(paragraph => paragraph.Text)
            .Should()
            .Equal(expectedTexts);

        return new AndConstraint<ReadingFrameAssertions>(this);
    }

    [CustomAssertion]
    public AndConstraint<ReadingFrameAssertions> HaveChoices(params string[] expectedTexts)
    {
        Subject.Should().NotBeNull();
        Subject.CurrentChoices
            .Select(choice => choice.Text)
            .Should()
            .Equal(expectedTexts);

        return new AndConstraint<ReadingFrameAssertions>(this);
    }
}
