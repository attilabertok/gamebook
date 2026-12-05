using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Startup;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Testing.Common;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;
using Xunit.Sdk;

namespace Gamebook.Desktop.Testing.Common.FeatureFlags;

internal sealed class FeatureFlagCompositionFixture : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("FeatureFlagComposition-");

    public string Path => directory.FullName;

    public string SelectedBookPath => System.IO.Path.Combine(Path, "selected.db");

    public static ValueTask<bool> IsExampleEnabledAsync(IServiceProvider services) =>
        services.GetRequiredService<IVariantFeatureManager>().IsEnabledAsync("EXAMPLE", TestContext.Current.CancellationToken);

    public static ValueTask<bool> IsChoiceLayoutEnabledAsync(IServiceProvider services) =>
        services.GetRequiredService<IVariantFeatureManager>().IsEnabledAsync("CHOICE_LAYOUT", TestContext.Current.CancellationToken);

    public static ValueTask<bool> IsMentionAliasesEnabledAsync(IServiceProvider services) =>
        services.GetRequiredService<IVariantFeatureManager>().IsEnabledAsync("CHARACTER_MENTION_ALIASES", TestContext.Current.CancellationToken);

    public async Task<Entry> CreateMentionBookAsync(CancellationToken cancellationToken = default)
    {
        await using var services = await EditorComposition.CreateServiceProviderForDatabaseAsync(SelectedBookPath);
        var created = await services.GetRequiredService<GamebookDatabaseCreator>().Create(SelectedBookPath, cancellationToken);
        created.Should().BeOfType<GamebookDatabaseCreationResultBase.Created>();

        var store = services.GetRequiredService<IGamebookStore>();
        var characterName = CharacterName.Create("Mira").Match(
            static value => value,
            static _ => throw new InvalidOperationException("The test character name was invalid."));
        (await store.AddCharacter(new Character(characterName, NameColor.FromRgb(12, 34, 56)), cancellationToken))
            .Match(static _ => true, error => throw new XunitException(error.ToString()));

        var fixture = new GamebookFixture();
        var ending = fixture.Create<Entry>() with
        {
            Paragraphs = [new Paragraph("The journey ends.")],
            Choices = [],
        };
        var opening = fixture.Create<Entry>() with
        {
            Paragraphs =
            [
                new Paragraph("@[Mira](the captain)"),
                new Paragraph("@@[Mira](the captain)"),
                new Paragraph("@[Missing]()"),
            ],
            Choices = [new Choice("@[Mira](the captain)", ending.Id)],
        };

        foreach (var entry in new[] { ending, opening })
        {
            (await store.SaveEntry(entry, cancellationToken))
                .Match(static _ => true, error => throw new XunitException(error.ToString()));
        }

        var start = await services.GetRequiredService<IGamebookStartEntryStore>()
            .SaveStartEntry(Option<EntryId>.Some(opening.Id), cancellationToken);
        start.Match(static _ => true, error => throw new XunitException(error.ToString()));

        return opening;
    }

    public async Task<Entry> CreateSelectedBookAsync(CancellationToken cancellationToken = default)
    {
        await using var services = await EditorComposition.CreateServiceProviderForDatabaseAsync(SelectedBookPath);
        var created = await services.GetRequiredService<GamebookDatabaseCreator>().Create(SelectedBookPath, cancellationToken);
        created.Should().BeOfType<GamebookDatabaseCreationResultBase.Created>();

        var entry = new GamebookFixture().Create<Entry>();
        var saved = await services.GetRequiredService<IGamebookStore>().SaveEntry(entry, cancellationToken);
        saved.Match(value => value, error => throw new XunitException(error.ToString()));
        var start = await services.GetRequiredService<IGamebookStartEntryStore>().SaveStartEntry(Option<EntryId>.Some(entry.Id), cancellationToken);
        start.Match(value => value, error => throw new XunitException(error.ToString()));
        return entry;
    }

    public void Dispose()
    {
        foreach (var bookPath in new[] { System.IO.Path.Combine(Path, "data", "gamebook.db"), SelectedBookPath })
        {
            var settings = new SqliteConnectionStringBuilder { DataSource = bookPath };
            using var connection = new SqliteConnection(settings.ConnectionString);
            SqliteConnection.ClearPool(connection);
        }

        directory.Delete(recursive: true);
    }
}
