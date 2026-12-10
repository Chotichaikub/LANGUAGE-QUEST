using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNpcsAndDialogues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Npcs",
                columns: table => new
                {
                    NpcId = table.Column<int>(type: "int", nullable: false),
                    NpcCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LocationId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Npcs", x => x.NpcId);
                    table.CheckConstraint("CK_Npcs_Role", "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer')");
                    table.ForeignKey(
                        name: "FK_Npcs_Locations_LocationId",
                        column: x => x.LocationId,
                        principalTable: "Locations",
                        principalColumn: "LocationId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Dialogues",
                columns: table => new
                {
                    DialogueId = table.Column<int>(type: "int", nullable: false),
                    DialogueCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    NpcId = table.Column<int>(type: "int", nullable: false),
                    LanguageId = table.Column<int>(type: "int", nullable: false),
                    QuestId = table.Column<int>(type: "int", nullable: true),
                    LevelCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ContentJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dialogues", x => x.DialogueId);
                    table.CheckConstraint("CK_Dialogues_ContentJson", "ISJSON([ContentJson]) = 1");
                    table.CheckConstraint("CK_Dialogues_LevelCode", "[LevelCode] IN (N'A1', N'A2', N'B1', N'B2', N'C1')");
                    table.CheckConstraint("CK_Dialogues_Mode", "[Mode] IN (N'Guided', N'Free')");
                    table.ForeignKey(
                        name: "FK_Dialogues_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "LanguageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dialogues_Npcs_NpcId",
                        column: x => x.NpcId,
                        principalTable: "Npcs",
                        principalColumn: "NpcId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dialogues_Quests_QuestId",
                        column: x => x.QuestId,
                        principalTable: "Quests",
                        principalColumn: "QuestId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Npcs",
                columns: new[] { "NpcId", "DisplayName", "IsActive", "LocationId", "NpcCode", "Role", "SortOrder" },
                values: new object[,]
                {
                    { 1, "Sam", true, 1, "FRIEND_SAM", "Friend", 1 },
                    { 2, "Mia", true, 3, "BARISTA", "Shopkeeper", 1 }
                });

            migrationBuilder.InsertData(
                table: "Dialogues",
                columns: new[] { "DialogueId", "ContentJson", "DialogueCode", "IsActive", "LanguageId", "LevelCode", "Mode", "NpcId", "QuestId", "SortOrder", "Title" },
                values: new object[,]
                {
                    { 1, "{\"startNodeId\":\"hello\",\"nodes\":[{\"id\":\"hello\",\"text\":\"Hi! I'm Sam, your neighbor. Are you new here?\",\"translationTh\":\"สวัสดี! ฉันชื่อแซม เป็นเพื่อนบ้านของคุณ คุณเพิ่งย้ายมาใหม่หรือเปล่า\",\"hintTh\":\"แซมถามว่าคุณเพิ่งมาใหม่ไหม ตอบรับและทักทายกลับ\",\"choices\":[ {\"id\":\"a\",\"text\":\"Yes, I just moved in. Nice to meet you!\",\"translationTh\":\"ใช่ ฉันเพิ่งย้ายเข้ามา ยินดีที่ได้รู้จัก!\",\"quality\":\"best\",\"feedbackTh\":\"เยี่ยม! ตอบคำถามและทักทายอย่างเป็นมิตร\",\"next\":\"from\"}, {\"id\":\"b\",\"text\":\"Yes.\",\"translationTh\":\"ใช่\",\"quality\":\"ok\",\"feedbackTh\":\"ถูกต้อง แต่เพิ่ม Nice to meet you! จะฟังเป็นมิตรขึ้น\",\"next\":\"from\"}, {\"id\":\"c\",\"text\":\"I am fine, thank you.\",\"translationTh\":\"ฉันสบายดี ขอบคุณ\",\"quality\":\"poor\",\"feedbackTh\":\"แซมถามว่าคุณมาใหม่ไหม ไม่ได้ถามว่าสบายดีไหม ลองอีกครั้ง\",\"next\":\"hello\"}]},{\"id\":\"from\",\"text\":\"Nice to meet you too! Where are you from?\",\"translationTh\":\"ยินดีที่ได้รู้จักเช่นกัน! คุณมาจากที่ไหน\",\"hintTh\":\"ใช้ I'm from ... เพื่อบอกว่ามาจากที่ไหน\",\"choices\":[ {\"id\":\"a\",\"text\":\"I'm from Thailand.\",\"translationTh\":\"ฉันมาจากประเทศไทย\",\"quality\":\"best\",\"feedbackTh\":\"ถูกต้อง! I'm from + ประเทศ/เมือง\",\"next\":\"bye\"}, {\"id\":\"b\",\"text\":\"From Thailand.\",\"translationTh\":\"จากประเทศไทย\",\"quality\":\"ok\",\"feedbackTh\":\"เข้าใจได้ แต่ประโยคเต็มคือ I'm from Thailand.\",\"next\":\"bye\"}, {\"id\":\"c\",\"text\":\"I'm twenty years old.\",\"translationTh\":\"ฉันอายุยี่สิบปี\",\"quality\":\"poor\",\"feedbackTh\":\"แซมถามว่ามาจากที่ไหน ไม่ได้ถามอายุ ลองอีกครั้ง\",\"next\":\"from\"}]},{\"id\":\"bye\",\"text\":\"Welcome to the neighborhood! See you around.\",\"translationTh\":\"ยินดีต้อนรับสู่ละแวกนี้! แล้วเจอกันนะ\",\"end\":true}]}", "DLG-HOME-001-HELLO", true, 1, "A1", "Guided", 1, 1, 1, "Meet Your Neighbor" },
                    { 2, "{\"startNodeId\":\"greet\",\"nodes\":[{\"id\":\"greet\",\"text\":\"Hi! Welcome to Bean There. What can I get for you?\",\"translationTh\":\"สวัสดีค่ะ ยินดีต้อนรับสู่ Bean There รับอะไรดีคะ\",\"hintTh\":\"สั่งอย่างสุภาพด้วย Can I have ..., please? หรือ I'd like ..., please.\",\"choices\":[ {\"id\":\"a\",\"text\":\"Can I have a latte, please?\",\"translationTh\":\"ขอลาเต้หนึ่งแก้วได้ไหมคะ/ครับ\",\"quality\":\"best\",\"feedbackTh\":\"สุภาพและเป็นธรรมชาติมาก!\",\"next\":\"size\"}, {\"id\":\"b\",\"text\":\"Give me latte.\",\"translationTh\":\"เอาลาเต้มา\",\"quality\":\"poor\",\"feedbackTh\":\"ฟังดูห้วนไปหน่อย ลองใช้ Can I have ..., please?\",\"next\":\"greet\"}, {\"id\":\"c\",\"text\":\"I'd like a latte, please.\",\"translationTh\":\"ฉันอยากได้ลาเต้หนึ่งแก้ว\",\"quality\":\"best\",\"feedbackTh\":\"ดีมาก! I'd like ... เป็นวิธีสั่งที่สุภาพ\",\"next\":\"size\"}]},{\"id\":\"size\",\"text\":\"Sure! What size would you like? Small or large?\",\"translationTh\":\"ได้เลยค่ะ รับขนาดไหนคะ เล็กหรือใหญ่\",\"hintTh\":\"เลือกขนาด: small = เล็ก, large = ใหญ่\",\"choices\":[ {\"id\":\"a\",\"text\":\"Small, please.\",\"translationTh\":\"เล็กค่ะ/ครับ\",\"quality\":\"best\",\"feedbackTh\":\"ถูกต้องและสุภาพ!\",\"next\":\"place\"}, {\"id\":\"b\",\"text\":\"Small.\",\"translationTh\":\"เล็ก\",\"quality\":\"ok\",\"feedbackTh\":\"เข้าใจได้ เติม please จะสุภาพขึ้น\",\"next\":\"place\"}, {\"id\":\"c\",\"text\":\"Yes.\",\"translationTh\":\"ใช่\",\"quality\":\"poor\",\"feedbackTh\":\"คำถามนี้ให้เลือกขนาด ตอบ Small หรือ Large\",\"next\":\"size\"}]},{\"id\":\"place\",\"text\":\"Is that for here or to go?\",\"translationTh\":\"ทานที่นี่หรือรับกลับคะ\",\"hintTh\":\"for here = ทานที่ร้าน, to go = ใส่แก้วกลับ\",\"choices\":[ {\"id\":\"a\",\"text\":\"To go, please.\",\"translationTh\":\"รับกลับค่ะ/ครับ\",\"quality\":\"best\",\"feedbackTh\":\"ถูกต้อง! to go = รับกลับ\",\"next\":\"pay\"}, {\"id\":\"b\",\"text\":\"For here, please.\",\"translationTh\":\"ทานที่นี่ค่ะ/ครับ\",\"quality\":\"best\",\"feedbackTh\":\"ถูกต้อง! for here = ทานที่ร้าน\",\"next\":\"pay\"}, {\"id\":\"c\",\"text\":\"I go.\",\"translationTh\":\"ฉันไป\",\"quality\":\"poor\",\"feedbackTh\":\"ใช้ To go, please. เมื่ออยากรับกลับ\",\"next\":\"place\"}]},{\"id\":\"pay\",\"text\":\"That's three fifty, please.\",\"translationTh\":\"ทั้งหมด 3.50 ค่ะ\",\"hintTh\":\"ยื่นเงินพร้อมพูด Here you are.\",\"choices\":[ {\"id\":\"a\",\"text\":\"Here you are.\",\"translationTh\":\"นี่ค่ะ/ครับ\",\"quality\":\"best\",\"feedbackTh\":\"สมบูรณ์แบบ! Here you are. ใช้ตอนยื่นของให้\",\"next\":\"bye\"}, {\"id\":\"b\",\"text\":\"Here.\",\"translationTh\":\"นี่\",\"quality\":\"ok\",\"feedbackTh\":\"เข้าใจได้ แต่ Here you are. สุภาพกว่า\",\"next\":\"bye\"}, {\"id\":\"c\",\"text\":\"How much?\",\"translationTh\":\"เท่าไหร่\",\"quality\":\"poor\",\"feedbackTh\":\"พนักงานบอกราคาแล้ว: three fifty = 3.50\",\"next\":\"pay\"}]},{\"id\":\"bye\",\"text\":\"Thank you! Your latte will be ready in a minute. Have a nice day!\",\"translationTh\":\"ขอบคุณค่ะ ลาเต้จะได้ในอีกสักครู่ ขอให้เป็นวันที่ดีนะคะ\",\"end\":true}]}", "DLG-CITY-001-ORDER", true, 1, "A1", "Guided", 2, 5, 1, "Order Coffee" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Dialogues_DialogueCode",
                table: "Dialogues",
                column: "DialogueCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dialogues_LanguageId",
                table: "Dialogues",
                column: "LanguageId");

            migrationBuilder.CreateIndex(
                name: "IX_Dialogues_NpcId_LanguageId_SortOrder",
                table: "Dialogues",
                columns: new[] { "NpcId", "LanguageId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Dialogues_QuestId",
                table: "Dialogues",
                column: "QuestId");

            migrationBuilder.CreateIndex(
                name: "IX_Npcs_LocationId_SortOrder",
                table: "Npcs",
                columns: new[] { "LocationId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Npcs_NpcCode",
                table: "Npcs",
                column: "NpcCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Dialogues");

            migrationBuilder.DropTable(
                name: "Npcs");
        }
    }
}
