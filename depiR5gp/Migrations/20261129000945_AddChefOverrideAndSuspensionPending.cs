using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class AddChefOverrideAndSuspensionPending : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_UserStatusHistories_status",
                table: "UserStatusHistories");

            migrationBuilder.AddColumn<bool>(
                name: "manual_availability_override",
                table: "ChefProfiles",
                type: "bit",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserStatusHistories_status",
                table: "UserStatusHistories",
                sql: "status IN ('Active', 'Suspended', 'Deleted', 'SuspensionPending')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_UserStatusHistories_status",
                table: "UserStatusHistories");

            migrationBuilder.DropColumn(
                name: "manual_availability_override",
                table: "ChefProfiles");

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserStatusHistories_status",
                table: "UserStatusHistories",
                sql: "status IN ('Active', 'Suspended', 'Deleted')");
        }
    }
}
