using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuestEngineV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Quests and QuestSteps stop being seed data (MVP2 M2.1): the generated DeleteData calls were removed on
            // purpose, so existing rows and player progress stay. ContentImporter owns these rows from now on.
            migrationBuilder.DropCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps");














            migrationBuilder.AddColumn<string>(
                name: "StepKey",
                table: "QuestSteps",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContentHash",
                table: "Quests",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ContentVersion",
                table: "Quests",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "EstimatedMinutes",
                table: "Quests",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<bool>(
                name: "IsCheckpoint",
                table: "Quests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LegacyCode",
                table: "Quests",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ObjectivesJson",
                table: "Quests",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "PassScore",
                table: "Quests",
                type: "int",
                nullable: false,
                defaultValue: 70);

            migrationBuilder.AddColumn<string>(
                name: "ScenarioJson",
                table: "Quests",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "SkillsJson",
                table: "Quests",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "PlayerQuestSteps",
                columns: table => new
                {
                    PlayerQuestStepId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerQuestId = table.Column<long>(type: "bigint", nullable: false),
                    StepOrder = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    BestScore = table.Column<int>(type: "int", nullable: false),
                    DimensionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PassedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerQuestSteps", x => x.PlayerQuestStepId);
                    table.CheckConstraint("CK_PlayerQuestSteps_Attempts", "[Attempts] >= 0");
                    table.CheckConstraint("CK_PlayerQuestSteps_BestScore", "[BestScore] >= 0 AND [BestScore] <= 100");
                    table.CheckConstraint("CK_PlayerQuestSteps_DimensionsJson", "ISJSON([DimensionsJson]) = 1");
                    table.CheckConstraint("CK_PlayerQuestSteps_StepOrder", "[StepOrder] >= 1");
                    table.ForeignKey(
                        name: "FK_PlayerQuestSteps_PlayerQuests_PlayerQuestId",
                        column: x => x.PlayerQuestId,
                        principalTable: "PlayerQuests",
                        principalColumn: "PlayerQuestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuestPrerequisites",
                columns: table => new
                {
                    QuestId = table.Column<int>(type: "int", nullable: false),
                    RequiredQuestId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestPrerequisites", x => new { x.QuestId, x.RequiredQuestId });
                    table.CheckConstraint("CK_QuestPrerequisites_NotSelf", "[QuestId] <> [RequiredQuestId]");
                    table.ForeignKey(
                        name: "FK_QuestPrerequisites_Quests_QuestId",
                        column: x => x.QuestId,
                        principalTable: "Quests",
                        principalColumn: "QuestId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_QuestPrerequisites_Quests_RequiredQuestId",
                        column: x => x.RequiredQuestId,
                        principalTable: "Quests",
                        principalColumn: "QuestId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuestSteps_QuestId_StepKey",
                table: "QuestSteps",
                columns: new[] { "QuestId", "StepKey" },
                unique: true,
                filter: "[StepKey] <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps",
                sql: "[StepType] IN (N'Dialogue', N'Vocabulary', N'MultipleChoice', N'Listening', N'Speaking', N'Writing', N'MatchVocabulary', N'ArrangeSentence')");

            migrationBuilder.CreateIndex(
                name: "IX_Quests_LegacyCode",
                table: "Quests",
                column: "LegacyCode",
                unique: true,
                filter: "[LegacyCode] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Quests_ContentVersion",
                table: "Quests",
                sql: "[ContentVersion] >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Quests_EstimatedMinutes",
                table: "Quests",
                sql: "[EstimatedMinutes] >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Quests_Json",
                table: "Quests",
                sql: "ISJSON([ObjectivesJson]) = 1 AND ISJSON([SkillsJson]) = 1 AND ISJSON([ScenarioJson]) = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Quests_PassScore",
                table: "Quests",
                sql: "[PassScore] >= 0 AND [PassScore] <= 100");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerQuestSteps_PlayerQuestId_StepOrder",
                table: "PlayerQuestSteps",
                columns: new[] { "PlayerQuestId", "StepOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestPrerequisites_RequiredQuestId",
                table: "QuestPrerequisites",
                column: "RequiredQuestId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerQuestSteps");

            migrationBuilder.DropTable(
                name: "QuestPrerequisites");

            migrationBuilder.DropIndex(
                name: "IX_QuestSteps_QuestId_StepKey",
                table: "QuestSteps");

            migrationBuilder.DropCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps");

            migrationBuilder.DropIndex(
                name: "IX_Quests_LegacyCode",
                table: "Quests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Quests_ContentVersion",
                table: "Quests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Quests_EstimatedMinutes",
                table: "Quests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Quests_Json",
                table: "Quests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Quests_PassScore",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "StepKey",
                table: "QuestSteps");

            migrationBuilder.DropColumn(
                name: "ContentHash",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "ContentVersion",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "EstimatedMinutes",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "IsCheckpoint",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "LegacyCode",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "ObjectivesJson",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "PassScore",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "ScenarioJson",
                table: "Quests");

            migrationBuilder.DropColumn(
                name: "SkillsJson",
                table: "Quests");


            migrationBuilder.AddCheckConstraint(
                name: "CK_QuestSteps_StepType",
                table: "QuestSteps",
                sql: "[StepType] IN (N'Dialogue', N'Vocabulary', N'MultipleChoice', N'Listening', N'Speaking', N'Writing')");
        }
    }
}
