using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using static Gamebook.Application.Tests.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Authoring;

public sealed partial class EditorAuthoringServiceTests
{
    [Trait("Category", "Component")]
    public sealed class SaveEntryAsync
    {
        [Fact]
        public async Task Should_PersistTheBuiltEntryWithItsSelfTarget()
        {
            var operationLog = new List<string>();
            var externalTarget = CreateEntryId("4B");
            var store = new FakeGamebookStore(operationLog)
                .WithExistingEntry(externalTarget);
            var service = new EditorAuthoringService(store, new FakeStartEntryStore(operationLog));
            var command = CreateCommand(
                code: "4A",
                text: "Lantern light flickered.\n\nDust swirled near the door.",
                choices:
                [
                    new SaveChoiceCommand("Wait", CreateEntryId("4A")),
                    new SaveChoiceCommand("Open the door", externalTarget),
                ]);

            var savedEntry = AssertSuccess(
                await service.SaveEntryAsync(command, TestContext.Current.CancellationToken));

            savedEntry.Id.Should().Be(CreateEntryId("4A"));
            savedEntry.Paragraphs.Select(paragraph => paragraph.Text).ToArray().Should().Equal(["Lantern light flickered.", "Dust swirled near the door."]);
            savedEntry.Choices.Select(choice => choice.Text).ToArray().Should().Equal(["Wait", "Open the door"]);
            savedEntry.Choices.Select(choice => choice.Target).ToArray().Should().Equal([CreateEntryId("4A"), externalTarget]);
            store.SaveRequests.Should().ContainSingle().Which.Should().Be(savedEntry);
            store.CreateRequests.Should().BeEmpty();
            operationLog.Should().Equal(["save-entry:1/2/3/4A"]);
        }

        [Fact]
        public async Task Should_RejectAnInvalidDraftBeforeSaving()
        {
            var store = new FakeGamebookStore();
            var service = new EditorAuthoringService(store, new FakeStartEntryStore());
            var command = CreateCommand(
                chapter: " ",
                choices: [new SaveChoiceCommand("Open the door", CreateEntryId("4B"))]);

            var error = AssertFailure(
                await service.SaveEntryAsync(command, TestContext.Current.CancellationToken));

            error.Should().BeOfType<InvalidEntryDraft>();
            store.SaveRequests.Should().BeEmpty();
            store.CreateRequests.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_ReportAMissingChoiceTargetWithoutPersistingTheEntry()
        {
            var missingTarget = CreateEntryId("9Z");
            var store = new FakeGamebookStore();
            var service = new EditorAuthoringService(store, new FakeStartEntryStore());
            var command = CreateCommand(
                choices: [new SaveChoiceCommand("Open the hatch", missingTarget)]);

            var error = AssertFailure(
                await service.SaveEntryAsync(command, TestContext.Current.CancellationToken));

            var missing = error.Should().BeOfType<EntryDoesNotExist>().Which;
            missing.Id.Should().Be(missingTarget);
            store.SaveRequests.Should().ContainSingle();
            store.ContainsEntry(CreateEntryId("4A")).Should().BeFalse();
        }
    }
}
