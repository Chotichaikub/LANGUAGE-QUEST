using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestProgressAndRewards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Players",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CurrentStepOrder",
                table: "PlayerQuests",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "MistakeCount",
                table: "PlayerQuests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "PlayerQuests",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RewardTransactions",
                columns: table => new
                {
                    RewardTransactionId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestId = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Exp = table.Column<int>(type: "int", nullable: false),
                    Coins = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RewardTransactions", x => x.RewardTransactionId);
                    table.CheckConstraint("CK_RewardTransactions_Amounts", "[Exp] >= 0 AND [Coins] >= 0");
                    table.ForeignKey(
                        name: "FK_RewardTransactions_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "PlayerId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RewardTransactions_Quests_QuestId",
                        column: x => x.QuestId,
                        principalTable: "Quests",
                        principalColumn: "QuestId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "QuestSteps",
                keyColumn: "QuestStepId",
                keyValue: 1,
                columns: new[] { "ContentJson", "Instruction" },
                values: new object[] { "{\"npcCode\":\"BARISTA\",\"dialogueCode\":\"DLG-CITY-001-ORDER\",\"lines\":[{\"speaker\":\"BARISTA\",\"text\":\"Hi! Welcome to Bean There. What can I get for you?\",\"translationTh\":\"สวัสดีค่ะ ยินดีต้อนรับสู่ Bean There รับอะไรดีคะ\"}]}", "Talk to Mia the barista and order a drink." });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerQuests_CurrentStepOrder",
                table: "PlayerQuests",
                sql: "[CurrentStepOrder] >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlayerQuests_MistakeCount",
                table: "PlayerQuests",
                sql: "[MistakeCount] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_RewardTransactions_PlayerId_QuestId_Source",
                table: "RewardTransactions",
                columns: new[] { "PlayerId", "QuestId", "Source" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RewardTransactions_QuestId",
                table: "RewardTransactions",
                column: "QuestId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RewardTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerQuests_CurrentStepOrder",
                table: "PlayerQuests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlayerQuests_MistakeCount",
                table: "PlayerQuests");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Players");

            migrationBuilder.DropColumn(
                name: "CurrentStepOrder",
                table: "PlayerQuests");

            migrationBuilder.DropColumn(
                name: "MistakeCount",
                table: "PlayerQuests");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "PlayerQuests");

            migrationBuilder.UpdateData(
                table: "QuestSteps",
                keyColumn: "QuestStepId",
                keyValue: 1,
                columns: new[] { "ContentJson", "Instruction" },
                values: new object[] { "{\"npcCode\":\"BARISTA\",\"lines\":[{\"speaker\":\"BARISTA\",\"text\":\"Hi! Welcome to Bean There. What can I get for you?\",\"translationTh\":\"สวัสดีค่ะ ยินดีต้อนรับสู่ Bean There รับอะไรดีคะ\"}]}", "Listen to the barista greet you." });
        }
    }
}
