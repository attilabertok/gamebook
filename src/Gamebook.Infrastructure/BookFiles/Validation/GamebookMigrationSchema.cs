using System.Collections.Concurrent;
using System.Collections.Immutable;
using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gamebook.Infrastructure.BookFiles.Validation;

internal static class GamebookMigrationSchema
{
    private static readonly ConcurrentDictionary<string, ImmutableArray<SchemaObject>> ExpectedSchemas = new(StringComparer.Ordinal);

    internal static async Task<bool> MatchesAsync(SqliteConnection source, string migration, CancellationToken cancellationToken = default)
    {
        if (!ExpectedSchemas.TryGetValue(migration, out var expected))
        {
            await using var reference = new SqliteConnection("Data Source=:memory:;Pooling=False");
            await reference.OpenAsync(cancellationToken);
            var options = new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(reference).Options;
            await using var context = new GamebookDbContext(options);
            await context.GetService<IMigrator>().MigrateAsync(migration, cancellationToken);
            expected = await ReadSchemaAsync(reference, cancellationToken);
            ExpectedSchemas.TryAdd(migration, expected);
        }

        var actual = await ReadSchemaAsync(source, cancellationToken);
        return actual.SequenceEqual(expected);
    }

    internal static string NormalizeCatalogSql(string sql) => sql.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static async Task<ImmutableArray<SchemaObject>> ReadSchemaAsync(SqliteConnection connection, CancellationToken cancellationToken = default)
    {
        // SQLite records keys, constraints and collations in the CREATE statements. It also
        // records implicit indexes with a NULL statement. ANALYZE may add its own statistics
        // tables; accept only their built-in definitions. Every other catalog row must match.
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT type, name, tbl_name, sql
            FROM main.sqlite_schema
            WHERE NOT (
                type = 'table' AND name = tbl_name AND (
                    (name = 'sqlite_stat1' AND sql = 'CREATE TABLE sqlite_stat1(tbl,idx,stat)') OR
                    (name = 'sqlite_stat4' AND sql = 'CREATE TABLE sqlite_stat4(tbl,idx,neq,nlt,ndlt,sample)')
                )
            )
            ORDER BY type, name;
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var schema = ImmutableArray.CreateBuilder<SchemaObject>();
        while (await reader.ReadAsync(cancellationToken))
        {
            schema.Add(new SchemaObject(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : NormalizeCatalogSql(reader.GetString(3))));
        }

        return schema.ToImmutable();
    }

    private sealed record SchemaObject(string Type, string Name, string Table, string? Sql);
}
