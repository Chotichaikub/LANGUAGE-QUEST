using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VocabularyThaiReading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 1,
                column: "Pronunciation",
                value: "ลา-เต้");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 2,
                column: "Pronunciation",
                value: "สมอล");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 3,
                column: "Pronunciation",
                value: "ลาร์จ");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 4,
                column: "Pronunciation",
                value: "ทู โกว");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 5,
                column: "Pronunciation",
                value: "พลีซ");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 6,
                column: "Pronunciation",
                value: "ฟอร์ เฮียร์");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 7,
                column: "Pronunciation",
                value: "เฮียร์ ยู อาร์");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 8,
                column: "Pronunciation",
                value: "คอฟ-ฟี่");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 9,
                column: "Pronunciation",
                value: "เน-เบอร์");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 10,
                column: "Pronunciation",
                value: "ไนซ์ ทู มีท ยู");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 11,
                column: "Pronunciation",
                value: "แวร์ อาร์ ยู ฟรอม");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 12,
                column: "Pronunciation",
                value: "เวล-คัม");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 1,
                column: "Pronunciation",
                value: "/ˈlɑːteɪ/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 2,
                column: "Pronunciation",
                value: "/smɔːl/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 3,
                column: "Pronunciation",
                value: "/lɑːrdʒ/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 4,
                column: "Pronunciation",
                value: "/tə ɡoʊ/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 5,
                column: "Pronunciation",
                value: "/pliːz/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 6,
                column: "Pronunciation",
                value: "/fər hɪr/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 7,
                column: "Pronunciation",
                value: "/hɪr juː ɑːr/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 8,
                column: "Pronunciation",
                value: "/ˈkɔːfi/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 9,
                column: "Pronunciation",
                value: "/ˈneɪbər/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 10,
                column: "Pronunciation",
                value: "/naɪs tə miːt juː/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 11,
                column: "Pronunciation",
                value: "/wer ɑːr juː frʌm/");

            migrationBuilder.UpdateData(
                table: "Vocabulary",
                keyColumn: "VocabularyId",
                keyValue: 12,
                column: "Pronunciation",
                value: "/ˈwelkəm/");
        }
    }
}
