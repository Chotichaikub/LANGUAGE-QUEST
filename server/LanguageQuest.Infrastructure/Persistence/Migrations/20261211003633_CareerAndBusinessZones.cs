using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CareerAndBusinessZones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs");

            migrationBuilder.InsertData(
                table: "Zones",
                columns: new[] { "ZoneId", "Description", "IsActive", "RequiredLevel", "SortOrder", "ZoneCode", "ZoneName" },
                values: new object[,]
                {
                    { 6, "Skills, interviews and proposals for your career.", true, 1, 6, "CAREER", "Career Center" },
                    { 7, "Clients, vendors and customers: briefs, negotiation and complaints.", true, 1, 7, "BUSINESS", "Business District" }
                });

            migrationBuilder.InsertData(
                table: "Locations",
                columns: new[] { "LocationId", "AssetKey", "IsActive", "LocationCode", "LocationName", "SortOrder", "ZoneId" },
                values: new object[,]
                {
                    { 12, "Locations/Career/Center", true, "CAREER_CENTER", "Career Center", 1, 6 },
                    { 13, "Locations/Career/InterviewRoom", true, "CAREER_INTERVIEW_ROOM", "Interview Room", 2, 6 },
                    { 14, "Locations/Business/ClientOffice", true, "BUSINESS_CLIENT_OFFICE", "Client Office", 1, 7 },
                    { 15, "Locations/Business/VendorOffice", true, "BUSINESS_VENDOR_OFFICE", "Vendor Office", 2, 7 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer', N'Family', N'Roommate', N'Classmate', N'Waiter', N'Cashier', N'Receptionist', N'AirportStaff', N'Local', N'ServiceStaff', N'TourGuide', N'Recruiter', N'Interviewer', N'Stakeholder', N'Client', N'Vendor')");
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
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "Locations",
                keyColumn: "LocationId",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "Zones",
                keyColumn: "ZoneId",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "Zones",
                keyColumn: "ZoneId",
                keyValue: 7);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer', N'Family', N'Roommate', N'Classmate', N'Waiter', N'Cashier', N'Receptionist', N'AirportStaff', N'Local', N'ServiceStaff', N'TourGuide')");
        }
    }
}
