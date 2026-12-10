using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TravelZoneAndNpcRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs");

            migrationBuilder.InsertData(
                table: "Locations",
                columns: new[] { "LocationId", "AssetKey", "IsActive", "LocationCode", "LocationName", "SortOrder", "ZoneId" },
                values: new object[] { 8, "Locations/City/Restaurant", true, "CITY_RESTAURANT", "Restaurant", 4, 3 });

            migrationBuilder.UpdateData(
                table: "Zones",
                keyColumn: "ZoneId",
                keyValue: 4,
                column: "SortOrder",
                value: 5);

            migrationBuilder.InsertData(
                table: "Zones",
                columns: new[] { "ZoneId", "Description", "IsActive", "RequiredLevel", "SortOrder", "ZoneCode", "ZoneName" },
                values: new object[] { 5, "Airports, hotels and day trips: polite requests and travel problems.", true, 1, 4, "TRAVEL", "Travel" });

            migrationBuilder.InsertData(
                table: "Locations",
                columns: new[] { "LocationId", "AssetKey", "IsActive", "LocationCode", "LocationName", "SortOrder", "ZoneId" },
                values: new object[,]
                {
                    { 9, "Locations/Travel/Airport", true, "TRAVEL_AIRPORT", "Airport", 1, 5 },
                    { 10, "Locations/Travel/Hotel", true, "TRAVEL_HOTEL", "Hotel", 2, 5 },
                    { 11, "Locations/Travel/TourDesk", true, "TRAVEL_TOUR_DESK", "Tour Desk", 3, 5 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer', N'Family', N'Roommate', N'Classmate', N'Waiter', N'Cashier', N'Receptionist', N'AirportStaff', N'Local', N'ServiceStaff', N'TourGuide')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs");

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "Zones",
                keyColumn: "ZoneId",
                keyValue: 5);

            migrationBuilder.UpdateData(
                table: "Zones",
                keyColumn: "ZoneId",
                keyValue: 4,
                column: "SortOrder",
                value: 4);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer')");
        }
    }
}
