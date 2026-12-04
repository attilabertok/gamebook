using System.Text.Json;
using AutoFixture;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Authoring;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.StartingEntry;
using Gamebook.Testing.Common;
using Microsoft.Data.Sqlite;

namespace Gamebook.UxFixtures;

internal sealed class ProbeBookBuilder
{
    private const int ChoiceCount = 20;
    private const int FirstChoiceOrdinal = 1;
    private const int LongPassageParagraphCount = 30;
    private readonly GamebookFixture fixture = new();

    public async Task WriteAsync(string outputDirectory, CancellationToken ct)
    {
        if (Directory.Exists(outputDirectory) || File.Exists(outputDirectory))
        {
            throw new IOException("Use a new directory; existing fixture output is never overwritten.");
        }

        Directory.CreateDirectory(outputDirectory);
        var characters = new[] { fixture.Create<Character>(), fixture.Create<Character>(), UnicodeCharacter() };
        var ending = fixture.Create<Entry>();
        var empty = fixture.Create<Entry>() with { Paragraphs = [] };
        var branch = LongEntry();
        var opening = LongEntry() with
        {
            Paragraphs =
            [
                new Paragraph($"[{characters[0].Name.Value}]: Ask @[{characters[1].Name.Value}] and @[{characters[2].Name.Value}]."),
                .. LongEntry().Paragraphs,
            ],
            Choices =
            [
                .. Enumerable.Range(0, ChoiceCount).Select(index => new Choice(
                    fixture.Data.Lorem.Sentences(3),
                    index switch { 1 => ending.Id, 2 => empty.Id, _ => branch.Id })),
            ],
        };
        branch = branch with
        {
            Choices = [new Choice(fixture.Data.Lorem.Sentence(), opening.Id), new Choice(fixture.Data.Lorem.Sentence(), ending.Id)],
        };
        Entry[] entries = [opening, branch, ending, empty];
        var firstBook = Path.Combine(outputDirectory, "first-book.db");
        var secondBook = Path.Combine(outputDirectory, "second-book.db");
        var brokenBook = Path.Combine(outputDirectory, "missing-target.db");
        var emptyBook = Path.Combine(outputDirectory, "empty-book.db");
        var secondCharacters = characters.Select(character => new Character(character.Name, fixture.Create<NameColor>())).ToArray();
        await WriteBookAsync(firstBook, entries, characters, opening.Id, ct);
        await WriteBookAsync(secondBook, entries, secondCharacters, opening.Id, ct);
        await CreateDatabaseAsync(emptyBook, ct);
        SqliteConnection.ClearAllPools();
        File.Copy(firstBook, brokenBook);
        await BreakFirstTargetAsync(brokenBook, opening.Id, ct);
        var invalidBook = Path.Combine(outputDirectory, "invalid-book.db");
        await File.WriteAllTextAsync(invalidBook, fixture.Data.Lorem.Paragraph(), ct);
        var manifest = new
        {
            firstBook,
            secondBook,
            brokenBook,
            emptyBook,
            invalidBook,
            opening = Describe(opening),
            branch = Describe(branch),
            ending = Describe(ending),
            empty = Describe(empty),
            firstCharacters = characters.Select(character => new { name = character.Name.Value, color = character.Color.Hex }),
            secondCharacters = secondCharacters.Select(character => new { name = character.Name.Value, color = character.Color.Hex }),
        };
        var manifestPath = Path.Combine(outputDirectory, "manifest.json");
        await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }), ct);
        Console.WriteLine(manifestPath);
    }

    private static object Describe(Entry entry) => new
    {
        code = entry.Id.Code.Value,
        identity = entry.Id.Format(),
        paragraph = entry.Paragraphs.FirstOrDefault()?.Text,
        choices = entry.Choices.Select(choice => new { text = choice.Text, target = choice.Target.Code.Value }),
    };

    private static T Require<T, TError>(Result<T, TError> result) =>
        result.Match(value => value, error => throw new InvalidOperationException($"{error}"));

    private static async Task CreateDatabaseAsync(string path, CancellationToken ct)
    {
        if (await new GamebookDatabaseCreator().Create(path, ct) is GamebookDatabaseCreationResultBase.Failed failure)
        {
            throw new InvalidOperationException($"{failure.Error}");
        }
    }

    private static async Task WriteBookAsync(string path, Entry[] entries, Character[] characters, EntryId start, CancellationToken ct)
    {
        await CreateDatabaseAsync(path, ct);
        var factory = new ProbeDbContextFactory(path);
        var store = new EfGamebookStore(factory);
        foreach (var entry in entries)
        {
            Require(await store.SaveEntry(entry with { Choices = [] }, ct));
        }

        foreach (var entry in entries)
        {
            Require(await store.SaveEntry(entry, ct));
        }

        foreach (var character in characters)
        {
            Require(await store.AddCharacter(character, ct));
        }

        Require(await new EfGamebookStartEntryStore(factory).SaveStartEntry(Option<EntryId>.Some(start), ct));
    }

    private async Task BreakFirstTargetAsync(string path, EntryId source, CancellationToken ct)
    {
        await using var connection = new SqliteConnection($"Data Source={path};Foreign Keys=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Choices SET TargetEntryCode = $missing
            WHERE SourceAct = $act AND SourceChapter = $chapter AND SourceScene = $scene
                AND SourceEntryCode = $source AND Ordinal = $ordinal
            """;
        command.Parameters.AddWithValue("$missing", fixture.Create<EntryCode>().Value);
        command.Parameters.AddWithValue("$act", source.Act.Value);
        command.Parameters.AddWithValue("$chapter", source.Chapter.Value);
        command.Parameters.AddWithValue("$scene", source.Scene.Value);
        command.Parameters.AddWithValue("$source", source.Code.Value);
        command.Parameters.AddWithValue("$ordinal", FirstChoiceOrdinal);
        if (await command.ExecuteNonQueryAsync(ct) != 1)
        {
            throw new InvalidOperationException("The missing-target fixture must corrupt exactly one choice.");
        }
    }

    private Entry LongEntry() => fixture.Create<Entry>() with
    {
        Paragraphs = [.. Enumerable.Range(0, LongPassageParagraphCount).Select(_ => new Paragraph(fixture.Data.Lorem.Paragraph()))],
    };

    private Character UnicodeCharacter() => new(
        CharacterName.Create("李 Éva").Match(name => name, error => throw new InvalidOperationException(error.Message)),
        fixture.Create<NameColor>());
}
