using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gamebook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProtectConfiguredStartDeleteBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode",
                table: "GamebookConfiguration");

            migrationBuilder.AddForeignKey(
                name: "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode",
                table: "GamebookConfiguration",
                columns: new[] { "StartAct", "StartChapter", "StartScene", "StartEntryCode" },
                principalTable: "Entries",
                principalColumns: new[] { "Act", "Chapter", "Scene", "Code" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode",
                table: "GamebookConfiguration");

            migrationBuilder.AddForeignKey(
                name: "FK_GamebookConfiguration_Entries_StartAct_StartChapter_StartScene_StartEntryCode",
                table: "GamebookConfiguration",
                columns: new[] { "StartAct", "StartChapter", "StartScene", "StartEntryCode" },
                principalTable: "Entries",
                principalColumns: new[] { "Act", "Chapter", "Scene", "Code" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
