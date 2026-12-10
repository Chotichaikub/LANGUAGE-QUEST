using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLearningEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlayerProgress",
                columns: table => new
                {
                    ProgressId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LanguageId = table.Column<int>(type: "int", nullable: false),
                    SkillType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerProgress", x => x.ProgressId);
                    table.CheckConstraint("CK_PlayerProgress_Score", "[Score] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_PlayerProgress_SkillType", "[SkillType] IN (N'Listening', N'Speaking', N'Reading', N'Writing', N'GrammarVocabulary')");
                    table.CheckConstraint("CK_PlayerProgress_Source", "[Source] IN (N'Quest', N'Review')");
                    table.ForeignKey(
                        name: "FK_PlayerProgress_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlayerProgress_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Vocabulary",
                columns: table => new
                {
                    VocabularyId = table.Column<int>(type: "int", nullable: false),
                    LanguageId = table.Column<int>(type: "int", nullable: false),
                    Word = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Pronunciation = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    MeaningTh = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ExampleSentence = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AudioUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    LevelCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vocabulary", x => x.VocabularyId);
                    table.CheckConstraint("CK_Vocabulary_LevelCode", "[LevelCode] IN (N'A1', N'A2', N'B1', N'B2', N'C1')");
                    table.ForeignKey(
                        name: "FK_Vocabulary_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlayerMistakes",
                columns: table => new
                {
                    PlayerMistakeId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MistakeType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SkillType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    QuestId = table.Column<int>(type: "int", nullable: true),
                    StepOrder = table.Column<int>(type: "int", nullable: true),
                    VocabularyId = table.Column<int>(type: "int", nullable: true),
                    Answer = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerMistakes", x => x.PlayerMistakeId);
                    table.CheckConstraint("CK_PlayerMistakes_MistakeType", "[MistakeType] IN (N'Grammar', N'Vocabulary', N'Comprehension', N'Politeness')");
                    table.CheckConstraint("CK_PlayerMistakes_SkillType", "[SkillType] IN (N'Listening', N'Speaking', N'Reading', N'Writing', N'GrammarVocabulary')");
                    table.CheckConstraint("CK_PlayerMistakes_Source", "[Source] IN (N'Quest', N'Review')");
                    table.ForeignKey(
                        name: "FK_PlayerMistakes_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlayerMistakes_Quests_QuestId",
                        column: x => x.QuestId,
                        principalTable: "Quests",
                        principalColumn: "QuestId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlayerMistakes_Vocabulary_VocabularyId",
                        column: x => x.VocabularyId,
                        principalTable: "Vocabulary",
                        principalColumn: "VocabularyId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlayerVocabulary",
                columns: table => new
                {
                    PlayerVocabularyId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VocabularyId = table.Column<int>(type: "int", nullable: false),
                    Box = table.Column<int>(type: "int", nullable: false),
                    CorrectCount = table.Column<int>(type: "int", nullable: false),
                    IncorrectCount = table.Column<int>(type: "int", nullable: false),
                    MasteryScore = table.Column<int>(type: "int", nullable: false),
                    NextReviewAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerVocabulary", x => x.PlayerVocabularyId);
                    table.CheckConstraint("CK_PlayerVocabulary_Box", "[Box] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_PlayerVocabulary_Counts", "[CorrectCount] >= 0 AND [IncorrectCount] >= 0");
                    table.CheckConstraint("CK_PlayerVocabulary_Mastery", "[MasteryScore] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_PlayerVocabulary_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlayerVocabulary_Vocabulary_VocabularyId",
                        column: x => x.VocabularyId,
                        principalTable: "Vocabulary",
                        principalColumn: "VocabularyId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "QuestSteps",
                keyColumn: "QuestStepId",
                keyValue: 3,
                column: "ContentJson",
                value: "{\"question\":\"The barista asks: \\\"What can I get for you?\\\" How do you order a small latte politely?\",\"options\":[{\"id\":\"a\",\"text\":\"Give me latte.\"},{\"id\":\"b\",\"text\":\"Can I have a small latte, please?\"},{\"id\":\"c\",\"text\":\"Latte small now.\"}],\"correctOptionId\":\"b\",\"mistakeType\":\"Politeness\",\"hintTh\":\"ใช้ Can I have ... , please? เพื่อความสุภาพ\"}");

            migrationBuilder.InsertData(
                table: "Vocabulary",
                columns: new[] { "VocabularyId", "AudioUrl", "Category", "ExampleSentence", "IsActive", "LanguageId", "LevelCode", "MeaningTh", "Pronunciation", "Word" },
                values: new object[,]
                {
                    { 1, null, "Cafe", "Can I have a latte, please?", true, 1, "A1", "ลาเต้ (กาแฟใส่นม)", "/ˈlɑːteɪ/", "latte" },
                    { 2, null, "Cafe", "A small coffee, please.", true, 1, "A1", "เล็ก", "/smɔːl/", "small" },
                    { 3, null, "Cafe", "I'd like a large tea.", true, 1, "A1", "ใหญ่", "/lɑːrdʒ/", "large" },
                    { 4, null, "Cafe", "Is that for here or to go?", true, 1, "A1", "ใส่แก้วกลับบ้าน", "/tə ɡoʊ/", "to go" },
                    { 5, null, "Polite", "One coffee, please.", true, 1, "A1", "กรุณา (คำสุภาพ)", "/pliːz/", "please" },
                    { 6, null, "Cafe", "For here, please.", true, 1, "A1", "ทานที่ร้าน", "/fər hɪr/", "for here" },
                    { 7, null, "Polite", "Here you are.", true, 1, "A1", "นี่ค่ะ/ครับ (ตอนยื่นของให้)", "/hɪr juː ɑːr/", "here you are" },
                    { 8, null, "Cafe", "I drink coffee every morning.", true, 1, "A1", "กาแฟ", "/ˈkɔːfi/", "coffee" },
                    { 9, null, "People", "Sam is my neighbor.", true, 1, "A1", "เพื่อนบ้าน", "/ˈneɪbər/", "neighbor" },
                    { 10, null, "Greetings", "Hi, I'm Oum. Nice to meet you!", true, 1, "A1", "ยินดีที่ได้รู้จัก", "/naɪs tə miːt juː/", "nice to meet you" },
                    { 11, null, "Greetings", "Where are you from? I'm from Thailand.", true, 1, "A1", "คุณมาจากที่ไหน", "/wer ɑːr juː frʌm/", "where are you from" },
                    { 12, null, "Greetings", "Welcome to the neighborhood!", true, 1, "A1", "ยินดีต้อนรับ", "/ˈwelkəm/", "welcome" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMistakes_PlayerId_CreatedAt",
                table: "PlayerMistakes",
                columns: new[] { "PlayerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMistakes_QuestId",
                table: "PlayerMistakes",
                column: "QuestId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerMistakes_VocabularyId",
                table: "PlayerMistakes",
                column: "VocabularyId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerProgress_LanguageId",
                table: "PlayerProgress",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerProgress_PlayerId_SkillType_RecordedAt",
                table: "PlayerProgress",
                columns: new[] { "PlayerId", "SkillType", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerVocabulary_PlayerId_NextReviewAt",
                table: "PlayerVocabulary",
                columns: new[] { "PlayerId", "NextReviewAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlayerVocabulary_PlayerId_VocabularyId",
                table: "PlayerVocabulary",
                columns: new[] { "PlayerId", "VocabularyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerVocabulary_VocabularyId",
                table: "PlayerVocabulary",
                column: "VocabularyId");

            migrationBuilder.CreateIndex(
                name: "IX_Vocabulary_LanguageId_LevelCode_Category",
                table: "Vocabulary",
                columns: new[] { "LanguageId", "LevelCode", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_Vocabulary_LanguageId_Word",
                table: "Vocabulary",
                columns: new[] { "LanguageId", "Word" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerMistakes");

            migrationBuilder.DropTable(
                name: "PlayerProgress");

            migrationBuilder.DropTable(
                name: "PlayerVocabulary");

            migrationBuilder.DropTable(
                name: "Vocabulary");

            migrationBuilder.UpdateData(
                table: "QuestSteps",
                keyColumn: "QuestStepId",
                keyValue: 3,
                column: "ContentJson",
                value: "{\"question\":\"The barista asks: \\\"What can I get for you?\\\" How do you order a small latte politely?\",\"options\":[{\"id\":\"a\",\"text\":\"Give me latte.\"},{\"id\":\"b\",\"text\":\"Can I have a small latte, please?\"},{\"id\":\"c\",\"text\":\"Latte small now.\"}],\"correctOptionId\":\"b\",\"hintTh\":\"ใช้ Can I have ... , please? เพื่อความสุภาพ\"}");
        }
    }
}
