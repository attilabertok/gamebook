using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gamebook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Entries",
                columns: table => new
                {
                    Act = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Chapter = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Scene = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entries", x => new { x.Act, x.Chapter, x.Scene, x.Code });
                });

            migrationBuilder.CreateTable(
                name: "Choices",
                columns: table => new
                {
                    SourceAct = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceChapter = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceScene = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceEntryCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Ordinal = table.Column<int>(type: "INTEGER", nullable: false),
                    Text = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    TargetAct = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    TargetChapter = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    TargetScene = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    TargetEntryCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Choices", x => new { x.SourceAct, x.SourceChapter, x.SourceScene, x.SourceEntryCode, x.Ordinal });
                    table.ForeignKey(
                        name: "FK_Choices_Entries_SourceAct_SourceChapter_SourceScene_SourceEntryCode",
                        columns: x => new { x.SourceAct, x.SourceChapter, x.SourceScene, x.SourceEntryCode },
                        principalTable: "Entries",
                        principalColumns: new[] { "Act", "Chapter", "Scene", "Code" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Choices_Entries_TargetAct_TargetChapter_TargetScene_TargetEntryCode",
                        columns: x => new { x.TargetAct, x.TargetChapter, x.TargetScene, x.TargetEntryCode },
                        principalTable: "Entries",
                        principalColumns: new[] { "Act", "Chapter", "Scene", "Code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GamebookConfiguration",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    StartAct = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    StartChapter = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    StartScene = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    StartEntryCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GamebookConfiguration", x => x.Id);
                    table.CheckConstraint("CK_GamebookConfiguration_Singleton", "\"Id\" = 1");
                    table.CheckConstraint("CK_GamebookConfiguration_StartEntry", "(\"StartAct\" IS NULL AND \"StartChapter\" IS NULL AND \"StartScene\" IS NULL AND \"StartEntryCode\" IS NULL) OR (\"StartAct\" IS NOT NULL AND \"StartChapter\" IS NOT NULL AND \"StartScene\" IS NOT NULL AND \"StartEntryCode\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode",
                        columns: x => new { x.StartAct, x.StartChapter, x.StartScene, x.StartEntryCode },
                        principalTable: "Entries",
                        principalColumns: new[] { "Act", "Chapter", "Scene", "Code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Paragraphs",
                columns: table => new
                {
                    Act = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Chapter = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Scene = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    EntryCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Ordinal = table.Column<int>(type: "INTEGER", nullable: false),
                    Text = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Paragraphs", x => new { x.Act, x.Chapter, x.Scene, x.EntryCode, x.Ordinal });
                    table.ForeignKey(
                        name: "FK_Paragraphs_Entries_Act_Chapter_Scene_EntryCode",
                        columns: x => new { x.Act, x.Chapter, x.Scene, x.EntryCode },
                        principalTable: "Entries",
                        principalColumns: new[] { "Act", "Chapter", "Scene", "Code" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Choices_TargetAct_TargetChapter_TargetScene_TargetEntryCode",
                table: "Choices",
                columns: new[] { "TargetAct", "TargetChapter", "TargetScene", "TargetEntryCode" });

            migrationBuilder.CreateIndex(
                name: "IX_GamebookConfiguration_StartAct_StartChapter_StartScene_StartEntryCode",
                table: "GamebookConfiguration",
                columns: new[] { "StartAct", "StartChapter", "StartScene", "StartEntryCode" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Choices");

            migrationBuilder.DropTable(
                name: "GamebookConfiguration");

            migrationBuilder.DropTable(
                name: "Paragraphs");

            migrationBuilder.DropTable(
                name: "Entries");
        }
    }
}
