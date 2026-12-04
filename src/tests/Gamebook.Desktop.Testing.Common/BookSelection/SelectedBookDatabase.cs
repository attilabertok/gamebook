using AutoFixture;
using FluentAssertions;
using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

internal class SelectedBookDatabase : IDisposable
{
    public const string InitialMigration = "20260809045256_InitialCreate";

    private readonly string directory = Path.Combine(AppContext.BaseDirectory, nameof(SelectedBookDatabase), Guid.NewGuid().ToString("N"));

    public string CandidatePath => Path.Combine(directory, "selected.db");

    public string ActivePath => Path.Combine(directory, "active.db");

    public string Paragraph { get; } = new Fixture().Create<string>();

    public static string[] MigrationHistory(string path)
    {
        using var context = CreateContext(path, SqliteOpenMode.ReadOnly);
        return [.. context.Database.GetAppliedMigrations()];
    }

    public static string[] Prose(string path)
    {
        using var connection = new SqliteConnection(ConnectionString(path, SqliteOpenMode.ReadOnly));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Text FROM Paragraphs";
        using var reader = command.ExecuteReader();
        var paragraphs = new List<string>();
        while (reader.Read())
        {
            paragraphs.Add(reader.GetString(0));
        }

        return [.. paragraphs];
    }

    public async Task<string[]> CreateAsync(string? migration)
    {
        Directory.CreateDirectory(directory);
        using (var context = CreateContext(CandidatePath, SqliteOpenMode.ReadWriteCreate))
        {
            await context.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);
        }

        Execute("""
            INSERT INTO Entries (Act, Chapter, Scene, Code) VALUES ('Act', 'Chapter', 'Scene', 'start');
            INSERT INTO Paragraphs (Act, Chapter, Scene, EntryCode, Ordinal, Text) VALUES ('Act', 'Chapter', 'Scene', 'start', 0, $prose);
            INSERT INTO GamebookConfiguration (Id, StartAct, StartChapter, StartScene, StartEntryCode) VALUES (1, 'Act', 'Chapter', 'Scene', 'start');
            """);
        return MigrationHistory(CandidatePath);
    }

    public string[] KnownMigrations()
    {
        using var context = CreateContext(CandidatePath, SqliteOpenMode.ReadOnly);
        return [.. context.Database.GetMigrations()];
    }

    public string[] Backups() => Directory.GetFiles(directory, "*.pre-upgrade*.bak");

    public string BackupPath() => Backups().Should().ContainSingle().Which;

    public void Execute(string statement)
    {
        using var connection = new SqliteConnection(ConnectionString(CandidatePath, SqliteOpenMode.ReadWrite));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = statement;
        command.Parameters.AddWithValue("$prose", Paragraph);
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static GamebookDbContext CreateContext(string path, SqliteOpenMode mode) => new(
        new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(ConnectionString(path, mode)).Options);

    private static string ConnectionString(string path, SqliteOpenMode mode) => new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Mode = mode,
        Pooling = false,
        ForeignKeys = true,
    }.ConnectionString;
}
