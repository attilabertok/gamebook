namespace Gamebook.Infrastructure.BookFiles.Validation;

public sealed partial class GamebookDatabaseValidator
{
    private const string MigrationHistorySql =
        """
        CREATE TABLE "__EFMigrationsHistory" (
            "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
            "ProductVersion" TEXT NOT NULL
        )
        """;

    private const string EntriesSql =
        """
        CREATE TABLE "Entries" (
            "Act" TEXT NOT NULL,
            "Chapter" TEXT NOT NULL,
            "Scene" TEXT NOT NULL,
            "Code" TEXT NOT NULL,
            CONSTRAINT "PK_Entries" PRIMARY KEY ("Act", "Chapter", "Scene", "Code")
        )
        """;

    private const string ParagraphsSql =
        """
        CREATE TABLE "Paragraphs" (
            "Act" TEXT NOT NULL,
            "Chapter" TEXT NOT NULL,
            "Scene" TEXT NOT NULL,
            "EntryCode" TEXT NOT NULL,
            "Ordinal" INTEGER NOT NULL,
            "Text" TEXT NOT NULL,
            CONSTRAINT "PK_Paragraphs" PRIMARY KEY ("Act", "Chapter", "Scene", "EntryCode", "Ordinal"),
            CONSTRAINT "FK_Paragraphs_Entries_Act_Chapter_Scene_EntryCode" FOREIGN KEY ("Act", "Chapter", "Scene", "EntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code") ON DELETE CASCADE
        )
        """;

    private const string ChoicesSql =
        """
        CREATE TABLE "Choices" (
            "SourceAct" TEXT NOT NULL,
            "SourceChapter" TEXT NOT NULL,
            "SourceScene" TEXT NOT NULL,
            "SourceEntryCode" TEXT NOT NULL,
            "Ordinal" INTEGER NOT NULL,
            "Text" TEXT NOT NULL,
            "TargetAct" TEXT NOT NULL,
            "TargetChapter" TEXT NOT NULL,
            "TargetScene" TEXT NOT NULL,
            "TargetEntryCode" TEXT NOT NULL,
            CONSTRAINT "PK_Choices" PRIMARY KEY ("SourceAct", "SourceChapter", "SourceScene", "SourceEntryCode", "Ordinal"),
            CONSTRAINT "FK_Choices_Entries_SourceAct_SourceChapter_SourceScene_SourceEntryCode" FOREIGN KEY ("SourceAct", "SourceChapter", "SourceScene", "SourceEntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code") ON DELETE CASCADE,
            CONSTRAINT "FK_Choices_Entries_TargetAct_TargetChapter_TargetScene_TargetEntryCode" FOREIGN KEY ("TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code") ON DELETE RESTRICT
        )
        """;

    private const string GamebookConfigurationSql =
        """
        CREATE TABLE "GamebookConfiguration" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_GamebookConfiguration" PRIMARY KEY,
            "StartAct" TEXT NULL,
            "StartChapter" TEXT NULL,
            "StartEntryCode" TEXT NULL,
            "StartScene" TEXT NULL,
            CONSTRAINT "CK_GamebookConfiguration_Singleton" CHECK ("Id" = 1),
            CONSTRAINT "CK_GamebookConfiguration_StartEntry" CHECK (("StartAct" IS NULL AND "StartChapter" IS NULL AND "StartScene" IS NULL AND "StartEntryCode" IS NULL) OR ("StartAct" IS NOT NULL AND "StartChapter" IS NOT NULL AND "StartScene" IS NOT NULL AND "StartEntryCode" IS NOT NULL)),
            CONSTRAINT "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode" FOREIGN KEY ("StartAct", "StartChapter", "StartScene", "StartEntryCode") REFERENCES "Entries" ("Act", "Chapter", "Scene", "Code")
        )
        """;

    private static readonly IReadOnlyList<ExpectedTable> ExpectedTables =
    [
        new(
            "__EFMigrationsHistory",
            [
                new("MigrationId", "TEXT", true, 1),
                new("ProductVersion", "TEXT", true, 0)
            ],
            [],
            [],
            MigrationHistorySql),
        new(
            "Entries",
            [
                new("Act", "TEXT", true, 1),
                new("Chapter", "TEXT", true, 2),
                new("Scene", "TEXT", true, 3),
                new("Code", "TEXT", true, 4)
            ],
            [],
            [],
            EntriesSql),
        new(
            "Paragraphs",
            [
                new("Act", "TEXT", true, 1),
                new("Chapter", "TEXT", true, 2),
                new("Scene", "TEXT", true, 3),
                new("EntryCode", "TEXT", true, 4),
                new("Ordinal", "INTEGER", true, 5),
                new("Text", "TEXT", true, 0)
            ],
            [
                new(
                    "Entries",
                    ["Act", "Chapter", "Scene", "EntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "CASCADE",
                    "NONE")
            ],
            [],
            ParagraphsSql),
        new(
            "Choices",
            [
                new("SourceAct", "TEXT", true, 1),
                new("SourceChapter", "TEXT", true, 2),
                new("SourceScene", "TEXT", true, 3),
                new("SourceEntryCode", "TEXT", true, 4),
                new("Ordinal", "INTEGER", true, 5),
                new("Text", "TEXT", true, 0),
                new("TargetAct", "TEXT", true, 0),
                new("TargetChapter", "TEXT", true, 0),
                new("TargetScene", "TEXT", true, 0),
                new("TargetEntryCode", "TEXT", true, 0)
            ],
            [
                new(
                    "Entries",
                    ["SourceAct", "SourceChapter", "SourceScene", "SourceEntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "CASCADE",
                    "NONE"),
                new(
                    "Entries",
                    ["TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "RESTRICT",
                    "NONE")
            ],
            [
                new(
                    "IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode",
                    false,
                    ["TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode"],
                    """CREATE INDEX "IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode" ON "Choices" ("TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode")""")
            ],
            ChoicesSql),
        new(
            "GamebookConfiguration",
            [
                new("Id", "INTEGER", true, 1),
                new("StartAct", "TEXT", false, 0),
                new("StartChapter", "TEXT", false, 0),
                new("StartScene", "TEXT", false, 0),
                new("StartEntryCode", "TEXT", false, 0)
            ],
            [
                new(
                    "Entries",
                    ["StartAct", "StartChapter", "StartScene", "StartEntryCode"],
                    ["Act", "Chapter", "Scene", "Code"],
                    "NO ACTION",
                    "NO ACTION",
                    "NONE")
            ],
            [
                new(
                    "IX_GamebookConfiguration_StartAct_StartChapter_StartScene_StartEntryCode",
                    false,
                    ["StartAct", "StartChapter", "StartScene", "StartEntryCode"],
                    """CREATE INDEX "IX_GamebookConfiguration_StartAct_StartChapter_StartScene_StartEntryCode" ON "GamebookConfiguration" ("StartAct", "StartChapter", "StartScene", "StartEntryCode")""")
            ],
            GamebookConfigurationSql)
    ];

    private sealed record ExpectedTable(
        string Name,
        IReadOnlyList<ExpectedColumn> Columns,
        IReadOnlyList<ExpectedForeignKey> ForeignKeys,
        IReadOnlyList<ExpectedIndex> Indexes,
        string SchemaSql);

    private sealed record ExpectedColumn(
        string Name,
        string Type,
        bool IsRequired,
        int PrimaryKeyOrdinal);

    private sealed record ExpectedForeignKey(
        string PrincipalTable,
        IReadOnlyList<string> Columns,
        IReadOnlyList<string> PrincipalColumns,
        string OnUpdate,
        string OnDelete,
        string Match);

    private sealed record ExpectedIndex(
        string Name,
        bool IsUnique,
        IReadOnlyList<string> Columns,
        string SchemaSql);
}
