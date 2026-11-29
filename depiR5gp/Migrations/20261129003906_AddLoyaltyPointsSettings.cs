using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class AddLoyaltyPointsSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "egp_per_point_earned",
                table: "PlatformSettings",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<decimal>(
                name: "egp_value_per_point",
                table: "PlatformSettings",
                type: "decimal(10,4)",
                precision: 10,
                scale: 4,
                nullable: false,
                defaultValue: 0.2000m);

            migrationBuilder.AddColumn<int>(
                name: "points_cap_percent",
                table: "PlatformSettings",
                type: "int",
                nullable: false,
                defaultValue: 50);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "egp_per_point_earned",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "egp_value_per_point",
                table: "PlatformSettings");

            migrationBuilder.DropColumn(
                name: "points_cap_percent",
                table: "PlatformSettings");
        }
    }
}
