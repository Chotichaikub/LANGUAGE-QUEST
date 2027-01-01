using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CommunityZoneAndLibrary : Migration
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
                values: new object[] { 16, "Locations/School/Library", true, "SCHOOL_LIBRARY", "Library", 2, 2 });

            migrationBuilder.InsertData(
                table: "Zones",
                columns: new[] { "ZoneId", "Description", "IsActive", "RequiredLevel", "SortOrder", "ZoneCode", "ZoneName" },
                values: new object[] { 8, "Clinic, bank and post office: everyday services.", true, 1, 8, "COMMUNITY", "Community Services" });

            migrationBuilder.InsertData(
                table: "Locations",
                columns: new[] { "LocationId", "AssetKey", "IsActive", "LocationCode", "LocationName", "SortOrder", "ZoneId" },
                values: new object[,]
                {
                    { 17, "Locations/Community/Clinic", true, "COMMUNITY_CLINIC", "Clinic", 1, 8 },
                    { 18, "Locations/Community/Bank", true, "COMMUNITY_BANK", "Bank", 2, 8 },
                    { 19, "Locations/Community/PostOffice", true, "COMMUNITY_POST_OFFICE", "Post Office", 3, 8 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer', N'Family', N'Roommate', N'Classmate', N'Waiter', N'Cashier', N'Receptionist', N'AirportStaff', N'Local', N'ServiceStaff', N'TourGuide', N'Recruiter', N'Interviewer', N'Stakeholder', N'Client', N'Vendor', N'Executive', N'Partner', N'Professor', N'Librarian', N'Doctor', N'BankClerk', N'PostalClerk')");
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
                keyValue: 16);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 17);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 18);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 19);

            migrationBuilder.DeleteData(
                table: "Zones",
                keyColumn: "ZoneId",
                keyValue: 8);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer', N'Family', N'Roommate', N'Classmate', N'Waiter', N'Cashier', N'Receptionist', N'AirportStaff', N'Local', N'ServiceStaff', N'TourGuide', N'Recruiter', N'Interviewer', N'Stakeholder', N'Client', N'Vendor', N'Executive', N'Partner', N'Professor')");
        }
    }
}
