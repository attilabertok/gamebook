using AutoFixture;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FluentAssertions;
using Gamebook.Application.Reading;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Component.StoryPresentation;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderPaletteSnapshotTests
{
    [AvaloniaFact]
    public async Task Reader_snapshot_renders_a_mention_colour_and_refreshes_only_when_restarted()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var savedCharacters = new[] { character };
        var characters = new FakeCharacterSource(() => Result<System.Collections.Immutable.ImmutableArray<Character>, Domain.Errors.ReaderErrorBase>.Success([.. savedCharacters]));
        var entry = new Entry(fixture.Create<EntryId>(), [new Paragraph($"@[{character.Name.Value}]")], []);
        using var reader = new ReaderFixture(entry);
        reader.Inject<ICharacterSource>(characters);
        var model = reader.Create<MainWindowViewModel>();
        await model.InitializeAsync(entry.Id, TestContext.Current.CancellationToken);
        var before = model.Story.First();
        before.Palette.Resolve(character.Name.Value).Should().Be(character.Color);
        var block = new StoryTextBlock { Item = before };
        var mention = block.Inlines!.OfType<Run>().Single(run => run.Text == character.Name.Value);
        mention.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color.Should()
            .Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));

        var updated = new Character(character.Name, fixture.Create<NameColor>());
        savedCharacters = [updated];
        model.Story.First().Palette.Resolve(character.Name.Value).Should().Be(character.Color);
        await model.RestartAsync(TestContext.Current.CancellationToken);
        model.Story.First().Palette.Resolve(character.Name.Value).Should().Be(updated.Color);
        before.Palette.Resolve(character.Name.Value).Should().Be(character.Color);
    }

    [AvaloniaFact]
    public async Task Separate_books_with_the_same_character_name_keep_their_own_palette()
    {
        var data = new GamebookFixture();
        var character = data.Create<Character>();
        var otherCharacter = new Character(character.Name, data.Create<NameColor>());
        var entry = data.Create<Entry>() with { Paragraphs = [new Paragraph($"@[{character.Name.Value}]")] };
        using var firstBook = new ReaderFixture(entry);
        using var secondBook = new ReaderFixture(entry);
        var firstCharacters = new FakeCharacterSource(character);
        var secondCharacters = new FakeCharacterSource(otherCharacter);
        firstBook.Inject<ICharacterSource>(firstCharacters);
        secondBook.Inject<ICharacterSource>(secondCharacters);
        var first = firstBook.Create<MainWindowViewModel>();
        var second = secondBook.Create<MainWindowViewModel>();
        await first.InitializeAsync(entry.Id, TestContext.Current.CancellationToken);
        await second.InitializeAsync(entry.Id, TestContext.Current.CancellationToken);
        first.Story.First().Palette.Resolve(character.Name.Value).Should().Be(character.Color);
        second.Story.First().Palette.Resolve(character.Name.Value).Should().Be(otherCharacter.Color);
        character.Color.Should().NotBe(otherCharacter.Color);
        var firstBlock = new StoryTextBlock { Item = first.Story.First() };
        var secondBlock = new StoryTextBlock { Item = second.Story.First() };
        firstBlock.Inlines!.OfType<Run>().Single(run => run.Text == character.Name.Value).Foreground.Should()
            .BeOfType<SolidColorBrush>().Which.Color.Should().Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));
        secondBlock.Inlines!.OfType<Run>().Single(run => run.Text == character.Name.Value).Foreground.Should()
            .BeOfType<SolidColorBrush>().Which.Color.Should().Be(Color.FromRgb(otherCharacter.Color.R, otherCharacter.Color.G, otherCharacter.Color.B));
        firstCharacters.LoadCount.Should().Be(1);
        secondCharacters.LoadCount.Should().Be(1);
    }
}
