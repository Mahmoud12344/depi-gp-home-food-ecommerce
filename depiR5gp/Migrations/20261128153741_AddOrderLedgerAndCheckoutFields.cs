using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderLedgerAndCheckoutFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "event_kind",
                table: "OrderStatusHistories",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OrderStatus");

            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "OrderStatusHistories",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "stripe_event_id",
                table: "OrderStatusHistories",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "customer_name",
                table: "Orders",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "customer_phone",
                table: "Orders",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "order_notes",
                table: "Orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pickup_slot",
                table: "Orders",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_stripe_event_id",
                table: "OrderStatusHistories",
                column: "stripe_event_id",
                unique: true,
                filter: "[stripe_event_id] IS NOT NULL");

            // Backfill an initial OrderStatus ledger row for any existing Orders without history
            migrationBuilder.Sql(@"
                INSERT INTO [OrderStatusHistories] ([order_id], [changed_by_user_id], [event_kind], [status], [changed_at], [note])
                SELECT o.[id], o.[user_id], N'OrderStatus', o.[status], o.[created_at], N'Backfilled initial status'
                FROM [Orders] o
                WHERE NOT EXISTS (
                    SELECT 1 FROM [OrderStatusHistories] h WHERE h.[order_id] = o.[id]
                );
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrderStatusHistories_stripe_event_id",
                table: "OrderStatusHistories");

            migrationBuilder.DropColumn(
                name: "event_kind",
                table: "OrderStatusHistories");

            migrationBuilder.DropColumn(
                name: "note",
                table: "OrderStatusHistories");

            migrationBuilder.DropColumn(
                name: "stripe_event_id",
                table: "OrderStatusHistories");

            migrationBuilder.DropColumn(
                name: "customer_name",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "customer_phone",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "order_notes",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "pickup_slot",
                table: "Orders");
        }
    }
}
