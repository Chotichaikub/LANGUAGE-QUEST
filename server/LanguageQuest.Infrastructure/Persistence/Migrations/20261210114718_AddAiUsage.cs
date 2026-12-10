using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiUsage",
                columns: table => new
                {
                    AiUsageId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsageDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ChatMessages = table.Column<int>(type: "int", nullable: false),
                    SpeechToTextRequests = table.Column<int>(type: "int", nullable: false),
                    TextToSpeechCharacters = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUsage", x => x.AiUsageId);
                    table.CheckConstraint("CK_AiUsage_ChatMessages", "[ChatMessages] >= 0");
                    table.CheckConstraint("CK_AiUsage_SpeechToTextRequests", "[SpeechToTextRequests] >= 0");
                    table.CheckConstraint("CK_AiUsage_TextToSpeechCharacters", "[TextToSpeechCharacters] >= 0");
                    table.ForeignKey(
                        name: "FK_AiUsage_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsage_PlayerId_UsageDate",
                table: "AiUsage",
                columns: new[] { "PlayerId", "UsageDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiUsage");
        }
    }
}
