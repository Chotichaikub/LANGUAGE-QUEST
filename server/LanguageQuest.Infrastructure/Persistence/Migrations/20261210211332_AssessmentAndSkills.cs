using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AssessmentAndSkills : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerProgress_SkillType",
                table: "PlayerProgress");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerMistakes_SkillType",
                table: "PlayerMistakes");

            // MVP2 M2.3: the MVP1 skill "GrammarVocabulary" is split. Its records came mostly from vocabulary steps,
            // vocabulary reviews and multiple choice, so they continue as Vocabulary (hand-written; EF does not move data).
            migrationBuilder.Sql("UPDATE [PlayerProgress] SET [SkillType] = N'Vocabulary' WHERE [SkillType] = N'GrammarVocabulary';");
            migrationBuilder.Sql("UPDATE [PlayerMistakes] SET [SkillType] = N'Vocabulary' WHERE [SkillType] = N'GrammarVocabulary';");

            migrationBuilder.AddColumn<string>(
                name: "FirstDimensionsJson",
                table: "PlayerQuestSteps",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<int>(
                name: "FirstScore",
                table: "PlayerQuestSteps",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QuestAttempts",
                columns: table => new
                {
                    QuestAttemptId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerQuestId = table.Column<long>(type: "bigint", nullable: false),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestId = table.Column<int>(type: "int", nullable: false),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FinishedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    PassScore = table.Column<int>(type: "int", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    MistakeCount = table.Column<int>(type: "int", nullable: false),
                    DimensionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentVersion = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestAttempts", x => x.QuestAttemptId);
                    table.CheckConstraint("CK_QuestAttempts_AttemptNumber", "[AttemptNumber] >= 1");
                    table.CheckConstraint("CK_QuestAttempts_DimensionsJson", "ISJSON([DimensionsJson]) = 1");
                    table.CheckConstraint("CK_QuestAttempts_PassScore", "[PassScore] >= 0 AND [PassScore] <= 100");
                    table.CheckConstraint("CK_QuestAttempts_Score", "[Score] >= 0 AND [Score] <= 100");
                    table.ForeignKey(
                        name: "FK_QuestAttempts_PlayerQuests_PlayerQuestId",
                        column: x => x.PlayerQuestId,
                        principalTable: "PlayerQuests",
                        principalColumn: "PlayerQuestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerQuestSteps_FirstDimensionsJson",
                table: "PlayerQuestSteps",
                sql: "ISJSON([FirstDimensionsJson]) = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerQuestSteps_FirstScore",
                table: "PlayerQuestSteps",
                sql: "[FirstScore] IS NULL OR ([FirstScore] >= 0 AND [FirstScore] <= 100)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerProgress_SkillType",
                table: "PlayerProgress",
                sql: "[SkillType] IN (N'Listening', N'Speaking', N'Reading', N'Writing', N'Vocabulary', N'Grammar', N'Pragmatics')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerMistakes_SkillType",
                table: "PlayerMistakes",
                sql: "[SkillType] IN (N'Listening', N'Speaking', N'Reading', N'Writing', N'Vocabulary', N'Grammar', N'Pragmatics')");

            migrationBuilder.CreateIndex(
                name: "IX_QuestAttempts_PlayerId_FinishedAt",
                table: "QuestAttempts",
                columns: new[] { "PlayerId", "FinishedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestAttempts_PlayerQuestId_AttemptNumber",
                table: "QuestAttempts",
                columns: new[] { "PlayerQuestId", "AttemptNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuestAttempts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerQuestSteps_FirstDimensionsJson",
                table: "PlayerQuestSteps");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerQuestSteps_FirstScore",
                table: "PlayerQuestSteps");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerProgress_SkillType",
                table: "PlayerProgress");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerMistakes_SkillType",
                table: "PlayerMistakes");

            migrationBuilder.Sql("UPDATE [PlayerProgress] SET [SkillType] = N'GrammarVocabulary' WHERE [SkillType] IN (N'Vocabulary', N'Grammar', N'Pragmatics');");
            migrationBuilder.Sql("UPDATE [PlayerMistakes] SET [SkillType] = N'GrammarVocabulary' WHERE [SkillType] IN (N'Vocabulary', N'Grammar', N'Pragmatics');");

            migrationBuilder.DropColumn(
                name: "FirstDimensionsJson",
                table: "PlayerQuestSteps");

            migrationBuilder.DropColumn(
                name: "FirstScore",
                table: "PlayerQuestSteps");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerProgress_SkillType",
                table: "PlayerProgress",
                sql: "[SkillType] IN (N'Listening', N'Speaking', N'Reading', N'Writing', N'GrammarVocabulary')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerMistakes_SkillType",
                table: "PlayerMistakes",
                sql: "[SkillType] IN (N'Listening', N'Speaking', N'Reading', N'Writing', N'GrammarVocabulary')");
        }
    }
}
