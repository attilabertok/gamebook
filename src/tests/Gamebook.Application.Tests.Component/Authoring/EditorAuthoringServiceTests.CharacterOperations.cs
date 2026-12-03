using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using static Gamebook.Application.Testing.Common.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Component.Authoring;

public sealed partial class EditorAuthoringServiceTests
{
    public sealed class CharacterOperations
    {
        [Fact]
        public async Task Should_PersistCharacterChangesAndCountAffectedLines()
        {
            var store = new FakeGamebookStore()
                .WithEntries(CreateEntry("1", paragraphs: [new Paragraph("[Ann]: hi\n[Ann]: yo")]));
            var service = new EditorAuthoringService(store, new FakeStartEntryStore());
            var ct = TestContext.Current.CancellationToken;

            AssertSuccess(await service.AddCharacterAsync(" Ann ", NameColor.Default, ct));
            AssertSuccess(await service.CountCharacterLinesAsync(CreateName("Ann"), ct)).Should().Be(2);
            AssertSuccess(await service.RenameCharacterAsync(CreateName("Ann"), "Anna", ct)).Should().Be(2);
            AssertSuccess(await service.LoadCharactersAsync(ct)).Single().Name.Value.Should().Be("Anna");
            AssertSuccess(await service.DeleteCharacterAsync(CreateName("Anna"), ct)).Should().Be(2);
            AssertSuccess(await service.LoadCharactersAsync(ct)).Should().BeEmpty();
        }

        [Fact]
        public async Task Should_ReportInvalidDuplicateAndMissingCharacters()
        {
            var store = new FakeGamebookStore();
            var service = new EditorAuthoringService(store, new FakeStartEntryStore());
            var ct = TestContext.Current.CancellationToken;
            AssertSuccess(await service.AddCharacterAsync("Ann", NameColor.Default, ct));

            AssertFailure(await service.AddCharacterAsync("[Bad]", NameColor.Default, ct)).Should().BeOfType<InvalidCharacter>();
            AssertFailure(await service.AddCharacterAsync("ANN", NameColor.Default, ct)).Should().BeOfType<CharacterAlreadyExists>();
            AssertFailure(await service.RenameCharacterAsync(CreateName("Ann"), string.Empty, ct)).Should().BeOfType<InvalidCharacter>();
            AssertFailure(await service.SetCharacterColorAsync(CreateName("Zed"), NameColor.Default, ct)).Should().BeOfType<CharacterDoesNotExist>();
        }
    }
}
