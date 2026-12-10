using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAchievements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FreeTalksCompleted",
                table: "AiUsage",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Achievements",
                columns: table => new
                {
                    AchievementId = table.Column<int>(type: "int", nullable: false),
                    AchievementCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AchievementName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    NameTh = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    DescriptionTh = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Criterion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Target = table.Column<int>(type: "int", nullable: false),
                    RewardExp = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Achievements", x => x.AchievementId);
                    table.CheckConstraint("CK_Achievements_Criterion", "[Criterion] IN (N'QuestsCompleted', N'PlayerLevel', N'WordsLearned', N'WordsMastered', N'ReviewsAnswered', N'FreeTalksCompleted')");
                    table.CheckConstraint("CK_Achievements_RewardExp", "[RewardExp] >= 0");
                    table.CheckConstraint("CK_Achievements_Target", "[Target] >= 1");
                });

            migrationBuilder.CreateTable(
                name: "PlayerAchievements",
                columns: table => new
                {
                    PlayerAchievementId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AchievementId = table.Column<int>(type: "int", nullable: false),
                    RewardExp = table.Column<int>(type: "int", nullable: false),
                    EarnedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerAchievements", x => x.PlayerAchievementId);
                    table.CheckConstraint("CK_PlayerAchievements_RewardExp", "[RewardExp] >= 0");
                    table.ForeignKey(
                        name: "FK_PlayerAchievements_Achievements_AchievementId",
                        column: x => x.AchievementId,
                        principalTable: "Achievements",
                        principalColumn: "AchievementId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlayerAchievements_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Achievements",
                columns: new[] { "AchievementId", "AchievementCode", "AchievementName", "Criterion", "DescriptionTh", "IsActive", "NameTh", "RewardExp", "SortOrder", "Target" },
                values: new object[,]
                {
                    { 1, "FIRST_QUEST", "First Quest", "QuestsCompleted", "ทำเควสต์สำเร็จ 1 เควสต์", true, "เควสต์แรก", 20, 1, 1 },
                    { 2, "WORDS_5", "Word Collector", "WordsLearned", "เรียนคำศัพท์ครบ 5 คำ", true, "นักสะสมคำศัพท์", 10, 2, 5 },
                    { 3, "REVIEW_10", "Review Habit", "ReviewsAnswered", "ทบทวนคำศัพท์ครบ 10 ครั้ง", true, "ขยันทบทวน", 20, 3, 10 },
                    { 4, "FREE_TALK_1", "Small Talk", "FreeTalksCompleted", "คุยอิสระกับ NPC จนจบบทสนทนา 1 ครั้ง", true, "คุยเก่ง", 20, 4, 1 },
                    { 5, "LEVEL_2", "Level Up", "PlayerLevel", "ถึงเลเวล 2", true, "เลเวลอัป", 10, 5, 2 },
                    { 6, "MASTER_1", "Word Master", "WordsMastered", "จำคำศัพท์ได้แม่นที่สุด (กล่อง 5) 1 คำ", true, "จำแม่น", 30, 6, 1 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_AiUsage_FreeTalksCompleted",
                table: "AiUsage",
                sql: "[FreeTalksCompleted] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Achievements_AchievementCode",
                table: "Achievements",
                column: "AchievementCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAchievements_AchievementId",
                table: "PlayerAchievements",
                column: "AchievementId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAchievements_PlayerId_AchievementId",
                table: "PlayerAchievements",
                columns: new[] { "PlayerId", "AchievementId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerAchievements");

            migrationBuilder.DropTable(
                name: "Achievements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AiUsage_FreeTalksCompleted",
                table: "AiUsage");

            migrationBuilder.DropColumn(
                name: "FreeTalksCompleted",
                table: "AiUsage");
        }
    }
}
