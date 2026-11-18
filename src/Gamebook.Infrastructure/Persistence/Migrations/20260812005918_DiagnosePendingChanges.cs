using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gamebook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DiagnosePendingChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_GamebookConfiguration_StartEntry",
                table: "GamebookConfiguration");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GamebookConfiguration_StartEntry",
                table: "GamebookConfiguration",
                sql: "(\"StartAct\" IS NULL AND \"StartChapter\" IS NULL AND \"StartScene\" IS NULL AND \"StartEntryCode\" IS NULL) OR (\"StartAct\" IS NOT NULL AND \"StartChapter\" IS NOT NULL AND \"StartScene\" IS NOT NULL AND \"StartEntryCode\" IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_GamebookConfiguration_StartEntry",
                table: "GamebookConfiguration");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GamebookConfiguration_StartEntry",
                table: "GamebookConfiguration",
                sql: "(\\\"StartAct\\\" IS NULL\r\n    AND \\\"StartChapter\\\" IS NULL\r\n    AND \\\"StartScene\\\" IS NULL \r\n    AND \\\"StartEntryCode\\\" IS NULL)\r\nOR\r\n(\\\"StartAct\\\" IS NOT NULL\r\n    AND \\\"StartChapter\\\" IS NOT NULL\r\n    AND \\\"StartScene\\\" IS NOT NULL\r\n    AND \\\"StartEntryCode\\\" IS NOT NULL)");
        }
    }
}
