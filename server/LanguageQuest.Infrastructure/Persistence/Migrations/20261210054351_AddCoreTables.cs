using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCoreTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Languages",
                columns: table => new
                {
                    LanguageId = table.Column<int>(type: "int", nullable: false),
                    LanguageCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    LanguageName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Languages", x => x.LanguageId);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.UserId);
                    table.CheckConstraint("CK_Users_Email_NotBlank", "LEN([Email]) > 0");
                });

            migrationBuilder.CreateTable(
                name: "Zones",
                columns: table => new
                {
                    ZoneId = table.Column<int>(type: "int", nullable: false),
                    ZoneCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ZoneName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RequiredLevel = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Zones", x => x.ZoneId);
                    table.CheckConstraint("CK_Zones_RequiredLevel", "[RequiredLevel] >= 1");
                });

            migrationBuilder.CreateTable(
                name: "Players",
                columns: table => new
                {
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CharacterName = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AvatarConfig = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PlayerLevel = table.Column<int>(type: "int", nullable: false),
                    TotalExp = table.Column<long>(type: "bigint", nullable: false),
                    Coins = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Players", x => x.PlayerId);
                    table.CheckConstraint("CK_Players_AvatarConfig_Json", "[AvatarConfig] IS NULL OR ISJSON([AvatarConfig]) = 1");
                    table.CheckConstraint("CK_Players_Coins", "[Coins] >= 0");
                    table.CheckConstraint("CK_Players_PlayerLevel", "[PlayerLevel] >= 1");
                    table.CheckConstraint("CK_Players_TotalExp", "[TotalExp] >= 0");
                    table.ForeignKey(
                        name: "FK_Players_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Locations",
                columns: table => new
                {
                    LocationId = table.Column<int>(type: "int", nullable: false),
                    ZoneId = table.Column<int>(type: "int", nullable: false),
                    LocationCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LocationName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AssetKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Locations", x => x.LocationId);
                    table.ForeignKey(
                        name: "FK_Locations_Zones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "ZoneId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlayerLanguages",
                columns: table => new
                {
                    PlayerLanguageId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LanguageId = table.Column<int>(type: "int", nullable: false),
                    CurrentLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LearningXp = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerLanguages", x => x.PlayerLanguageId);
                    table.CheckConstraint("CK_PlayerLanguages_CurrentLevel", "[CurrentLevel] IN (N'A1', N'A2', N'B1', N'B2', N'C1')");
                    table.CheckConstraint("CK_PlayerLanguages_LearningXp", "[LearningXp] >= 0");
                    table.ForeignKey(
                        name: "FK_PlayerLanguages_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlayerLanguages_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Quests",
                columns: table => new
                {
                    QuestId = table.Column<int>(type: "int", nullable: false),
                    LocationId = table.Column<int>(type: "int", nullable: false),
                    QuestCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    LanguageId = table.Column<int>(type: "int", nullable: false),
                    LevelCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    QuestType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RewardExp = table.Column<int>(type: "int", nullable: false),
                    RewardCoins = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quests", x => x.QuestId);
                    table.CheckConstraint("CK_Quests_LevelCode", "[LevelCode] IN (N'A1', N'A2', N'B1', N'B2', N'C1')");
                    table.CheckConstraint("CK_Quests_QuestType", "[QuestType] IN (N'Story', N'Daily', N'Vocabulary', N'Listening', N'Speaking', N'Writing', N'ProblemSolving', N'Boss')");
                    table.CheckConstraint("CK_Quests_Rewards", "[RewardExp] >= 0 AND [RewardCoins] >= 0");
                    table.ForeignKey(
                        name: "FK_Quests_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Quests_Locations_LocationId",
                        column: x => x.LocationId,
                        principalTable: "Locations",
                        principalColumn: "LocationId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlayerQuests",
                columns: table => new
                {
                    PlayerQuestId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Score = table.Column<int>(type: "int", nullable: true),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayerQuests", x => x.PlayerQuestId);
                    table.CheckConstraint("CK_PlayerQuests_Score", "[Score] IS NULL OR ([Score] >= 0 AND [Score] <= 100)");
                    table.CheckConstraint("CK_PlayerQuests_Status", "[Status] IN (N'Locked', N'Available', N'InProgress', N'Completed', N'Failed')");
                    table.ForeignKey(
                        name: "FK_PlayerQuests_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlayerQuests_Quests_QuestId",
                        column: x => x.QuestId,
                        principalTable: "Quests",
                        principalColumn: "QuestId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuestSteps",
                columns: table => new
                {
                    QuestStepId = table.Column<int>(type: "int", nullable: false),
                    QuestId = table.Column<int>(type: "int", nullable: false),
                    StepOrder = table.Column<int>(type: "int", nullable: false),
                    StepType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Instruction = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestSteps", x => x.QuestStepId);
                    table.CheckConstraint("CK_QuestSteps_ContentJson", "ISJSON([ContentJson]) = 1");
                    table.CheckConstraint("CK_QuestSteps_StepOrder", "[StepOrder] >= 1");
                    table.CheckConstraint("CK_QuestSteps_StepType", "[StepType] IN (N'Dialogue', N'Vocabulary', N'MultipleChoice', N'Listening', N'Speaking', N'Writing')");
                    table.ForeignKey(
                        name: "FK_QuestSteps_Quests_QuestId",
                        column: x => x.QuestId,
                        principalTable: "Quests",
                        principalColumn: "QuestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Languages",
                columns: new[] { "LanguageId", "IsActive", "LanguageCode", "LanguageName" },
                values: new object[,]
                {
                    { 1, true, "en", "English" },
                    { 2, false, "ja", "Japanese" },
                    { 3, false, "ko", "Korean" }
                });

            migrationBuilder.InsertData(
                table: "Zones",
                columns: new[] { "ZoneId", "Description", "IsActive", "RequiredLevel", "SortOrder", "ZoneCode", "ZoneName" },
                values: new object[,]
                {
                    { 1, "Your home: introduce yourself and talk about your day.", true, 1, 1, "HOME", "Home" },
                    { 2, "Talk to teachers and classmates, ask for help.", true, 1, 2, "SCHOOL", "School" },
                    { 3, "Order coffee, go shopping and ask for directions.", true, 1, 3, "CITY", "City" },
                    { 4, "Workplace English: introductions, problems and meetings.", true, 3, 4, "OFFICE", "Office" }
                });

            migrationBuilder.InsertData(
                table: "Locations",
                columns: new[] { "LocationId", "AssetKey", "IsActive", "LocationCode", "LocationName", "SortOrder", "ZoneId" },
                values: new object[,]
                {
                    { 1, "Locations/Home/House", true, "HOME_HOUSE", "Player's House", 1, 1 },
                    { 2, "Locations/School/Classroom", true, "SCHOOL_CLASSROOM", "Classroom", 1, 2 },
                    { 3, "Locations/City/CoffeeShop", true, "CITY_COFFEE_SHOP", "Coffee Shop", 1, 3 },
                    { 4, "Locations/City/Store", true, "CITY_STORE", "Convenience Store", 2, 3 },
                    { 5, "Locations/City/Street", true, "CITY_STREET", "Main Street", 3, 3 },
                    { 6, "Locations/Office/Workspace", true, "OFFICE_WORKSPACE", "Office Workspace", 1, 4 },
                    { 7, "Locations/Office/MeetingRoom", true, "OFFICE_MEETING_ROOM", "Meeting Room", 2, 4 }
                });

            migrationBuilder.InsertData(
                table: "Quests",
                columns: new[] { "QuestId", "Description", "IsActive", "LanguageId", "LevelCode", "LocationId", "QuestCode", "QuestType", "RewardCoins", "RewardExp", "SortOrder", "Title" },
                values: new object[,]
                {
                    { 1, "Say hello and tell people your name, age and where you are from.", true, 1, "A1", 1, "HOME-001", "Story", 10, 50, 1, "Introduce Yourself" },
                    { 2, "Learn words for your day and describe what you do every morning.", true, 1, "A1", 1, "HOME-002", "Vocabulary", 10, 50, 2, "Daily Routine" },
                    { 3, "Greet your teacher and answer simple questions in class.", true, 1, "A1", 2, "SCHOOL-001", "Story", 10, 50, 3, "Talk to a Teacher" },
                    { 4, "Politely ask a teacher or classmate to help you.", true, 1, "A2", 2, "SCHOOL-002", "ProblemSolving", 15, 80, 4, "Ask for Help" },
                    { 5, "Order a drink at the coffee shop: size, type and to go or for here.", true, 1, "A1", 3, "CITY-001", "Story", 10, 50, 5, "Order Coffee" },
                    { 6, "Find items, ask about prices and pay at the store.", true, 1, "A2", 4, "CITY-002", "Vocabulary", 15, 80, 6, "Shopping" },
                    { 7, "Ask how to get somewhere and understand the answer.", true, 1, "A2", 5, "CITY-003", "Listening", 15, 80, 7, "Ask for Directions" },
                    { 8, "Introduce yourself and your role to new colleagues.", true, 1, "A2", 6, "OFFICE-001", "Story", 15, 80, 8, "Introduce Yourself at Work" },
                    { 9, "Explain a problem to your manager clearly and politely.", true, 1, "B1", 6, "OFFICE-002", "ProblemSolving", 25, 120, 9, "Report a Problem" },
                    { 10, "Follow a short meeting and give your opinion.", true, 1, "B1", 7, "OFFICE-003", "Speaking", 25, 120, 10, "Attend a Meeting" }
                });

            migrationBuilder.InsertData(
                table: "QuestSteps",
                columns: new[] { "QuestStepId", "ContentJson", "Instruction", "QuestId", "StepOrder", "StepType" },
                values: new object[,]
                {
                    { 1, "{\"npcCode\":\"BARISTA\",\"lines\":[{\"speaker\":\"BARISTA\",\"text\":\"Hi! Welcome to Bean There. What can I get for you?\",\"translationTh\":\"สวัสดีค่ะ ยินดีต้อนรับสู่ Bean There รับอะไรดีคะ\"}]}", "Listen to the barista greet you.", 5, 1, "Dialogue" },
                    { 2, "{\"words\":[{\"word\":\"latte\",\"meaningTh\":\"ลาเต้ (กาแฟใส่นม)\",\"example\":\"Can I have a latte, please?\"},{\"word\":\"small\",\"meaningTh\":\"เล็ก\",\"example\":\"A small coffee, please.\"},{\"word\":\"large\",\"meaningTh\":\"ใหญ่\",\"example\":\"I'd like a large tea.\"},{\"word\":\"to go\",\"meaningTh\":\"กลับบ้าน / ใส่แก้วกลับ\",\"example\":\"Is that for here or to go?\"},{\"word\":\"please\",\"meaningTh\":\"กรุณา (คำสุภาพ)\",\"example\":\"One coffee, please.\"}]}", "Learn the words you need to order a drink.", 5, 2, "Vocabulary" },
                    { 3, "{\"question\":\"The barista asks: \\\"What can I get for you?\\\" How do you order a small latte politely?\",\"options\":[{\"id\":\"a\",\"text\":\"Give me latte.\"},{\"id\":\"b\",\"text\":\"Can I have a small latte, please?\"},{\"id\":\"c\",\"text\":\"Latte small now.\"}],\"correctOptionId\":\"b\",\"hintTh\":\"ใช้ Can I have ... , please? เพื่อความสุภาพ\"}", "Choose the most polite way to order.", 5, 3, "MultipleChoice" },
                    { 4, "{\"prompt\":\"Order a large coffee to go.\",\"expectedPhrases\":[\"large coffee\",\"to go\",\"please\"],\"sampleAnswer\":\"Can I have a large coffee to go, please?\",\"allowTextFallback\":true}", "Say your order out loud (or type it).", 5, 4, "Speaking" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Languages_LanguageCode",
                table: "Languages",
                column: "LanguageCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Locations_LocationCode",
                table: "Locations",
                column: "LocationCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Locations_ZoneId",
                table: "Locations",
                column: "ZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerLanguages_LanguageId",
                table: "PlayerLanguages",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerLanguages_PlayerId_LanguageId",
                table: "PlayerLanguages",
                columns: new[] { "PlayerId", "LanguageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerQuests_PlayerId_QuestId",
                table: "PlayerQuests",
                columns: new[] { "PlayerId", "QuestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerQuests_QuestId",
                table: "PlayerQuests",
                column: "QuestId");

            migrationBuilder.CreateIndex(
                name: "IX_Players_UserId",
                table: "Players",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Quests_LanguageId_LevelCode",
                table: "Quests",
                columns: new[] { "LanguageId", "LevelCode" });

            migrationBuilder.CreateIndex(
                name: "IX_Quests_LocationId",
                table: "Quests",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_Quests_QuestCode",
                table: "Quests",
                column: "QuestCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestSteps_QuestId_StepOrder",
                table: "QuestSteps",
                columns: new[] { "QuestId", "StepOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Zones_ZoneCode",
                table: "Zones",
                column: "ZoneCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlayerLanguages");

            migrationBuilder.DropTable(
                name: "PlayerQuests");

            migrationBuilder.DropTable(
                name: "QuestSteps");

            migrationBuilder.DropTable(
                name: "Players");

            migrationBuilder.DropTable(
                name: "Quests");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Languages");

            migrationBuilder.DropTable(
                name: "Locations");

            migrationBuilder.DropTable(
                name: "Zones");
        }
    }
}
