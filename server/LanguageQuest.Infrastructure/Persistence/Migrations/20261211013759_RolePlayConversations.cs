using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RolePlayConversations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps");

            migrationBuilder.CreateTable(
                name: "AiConversations",
                columns: table => new
                {
                    AiConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlayerQuestId = table.Column<long>(type: "bigint", nullable: false),
                    QuestId = table.Column<int>(type: "int", nullable: false),
                    StepOrder = table.Column<int>(type: "int", nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    TurnCount = table.Column<int>(type: "int", nullable: false),
                    TurnIndex = table.Column<int>(type: "int", nullable: false),
                    TurnTries = table.Column<int>(type: "int", nullable: false),
                    MessageCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ResultsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FirstTryJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastClientMessageId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    LastResponseJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Submitted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiConversations", x => x.AiConversationId);
                    table.CheckConstraint("CK_AiConversations_Counts", "[TurnTries] >= 0 AND [MessageCount] >= 0");
                    table.CheckConstraint("CK_AiConversations_Status", "[Status] IN (N'Active', N'Completed', N'Abandoned')");
                    table.CheckConstraint("CK_AiConversations_Turns", "[TurnCount] >= 1 AND [TurnIndex] >= 0 AND [TurnIndex] <= [TurnCount]");
                    table.ForeignKey(
                        name: "FK_AiConversations_PlayerQuests_PlayerQuestId",
                        column: x => x.PlayerQuestId,
                        principalTable: "PlayerQuests",
                        principalColumn: "PlayerQuestId");
                    table.ForeignKey(
                        name: "FK_AiConversations_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps",
                sql: "[StepType] IN (N'Dialogue', N'Vocabulary', N'MultipleChoice', N'Listening', N'Speaking', N'Writing', N'MatchVocabulary', N'ArrangeSentence', N'RolePlay')");

            migrationBuilder.CreateIndex(
                name: "IX_AiConversations_PlayerId",
                table: "AiConversations",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_AiConversations_PlayerQuestId_StepOrder_Status",
                table: "AiConversations",
                columns: new[] { "PlayerQuestId", "StepOrder", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiConversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps");

            migrationBuilder.AddCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps",
                sql: "[StepType] IN (N'Dialogue', N'Vocabulary', N'MultipleChoice', N'Listening', N'Speaking', N'Writing', N'MatchVocabulary', N'ArrangeSentence')");
        }
    }
}
