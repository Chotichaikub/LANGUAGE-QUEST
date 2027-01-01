using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageQuest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class C1NpcRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer', N'Family', N'Roommate', N'Classmate', N'Waiter', N'Cashier', N'Receptionist', N'AirportStaff', N'Local', N'ServiceStaff', N'TourGuide', N'Recruiter', N'Interviewer', N'Stakeholder', N'Client', N'Vendor', N'Executive', N'Partner', N'Professor')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Npcs_Role",
                table: "Npcs",
                sql: "[Role] IN (N'Teacher', N'Friend', N'Shopkeeper', N'Colleague', N'Manager', N'Customer', N'Family', N'Roommate', N'Classmate', N'Waiter', N'Cashier', N'Receptionist', N'AirportStaff', N'Local', N'ServiceStaff', N'TourGuide', N'Recruiter', N'Interviewer', N'Stakeholder', N'Client', N'Vendor')");
        }
    }
}
