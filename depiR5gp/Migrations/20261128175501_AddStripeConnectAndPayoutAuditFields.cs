using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class AddStripeConnectAndPayoutAuditFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "decided_at",
                table: "Payouts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "Payouts",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "stripe_transfer_id",
                table: "Payouts",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_stripe_onboarded",
                table: "ChefProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "stripe_account_id",
                table: "ChefProfiles",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "decided_at",
                table: "Payouts");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "Payouts");

            migrationBuilder.DropColumn(
                name: "stripe_transfer_id",
                table: "Payouts");

            migrationBuilder.DropColumn(
                name: "is_stripe_onboarded",
                table: "ChefProfiles");

            migrationBuilder.DropColumn(
                name: "stripe_account_id",
                table: "ChefProfiles");
        }
    }
}
