using FluentAssertions;
using Gamebook.Application.Authoring.BookValidation;
using static Gamebook.Application.Testing.Common.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Unit.Authoring.BookValidation;

public partial class GamebookValidationTests
{
    public sealed class ReachableFrom : GamebookValidationTests
    {
        [Fact]
        public void Should_ReturnEveryConnectedEntry()
        {
            var reachable = GamebookValidation.ReachableFrom(
                CreateEntryId("1"),
                CreateEntryMap(
                    CreateEntry("1", choices: [CreateChoice("To 2", "2"), CreateChoice("To 3", "3")]),
                    CreateEntry("2", choices: [CreateChoice("To 4", "4")]),
                    CreateEntry("3", choices: [CreateChoice("To 4", "4")]),
                    CreateEntry("4", choices: [CreateChoice("Back to 2", "2")])));

            EntryCodes(reachable).Should().Equal(["1", "2", "3", "4"]);
        }

        [Fact]
        public void Should_VisitEachEntryOnce_When_ChoicesFormACycle()
        {
            var reachable = GamebookValidation.ReachableFrom(
                CreateEntryId("1"),
                CreateEntryMap(
                    CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                    CreateEntry("2", choices: [CreateChoice("To 3", "3")]),
                    CreateEntry("3", choices: [CreateChoice("Back to 1", "1")])));

            EntryCodes(reachable).Should().Equal(["1", "2", "3"]);
        }

        [Fact]
        public void Should_VisitTheEntryOnce_When_ItTargetsItself()
        {
            var reachable = GamebookValidation.ReachableFrom(
                CreateEntryId("1"),
                CreateEntryMap(
                    CreateEntry("1", choices: [CreateChoice("Wait", "1")])));

            EntryCodes(reachable).Should().Equal(["1"]);
        }
    }
}
