using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class AddRefundQueueAuditFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "decided_by_user_id",
                table: "RefundRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "result_log",
                table: "RefundRequests",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefundRequests_decided_by_user_id",
                table: "RefundRequests",
                column: "decided_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "FK_RefundRequests_AppUsers_decided_by_user_id",
                table: "RefundRequests",
                column: "decided_by_user_id",
                principalTable: "AppUsers",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RefundRequests_AppUsers_decided_by_user_id",
                table: "RefundRequests");

            migrationBuilder.DropIndex(
                name: "IX_RefundRequests_decided_by_user_id",
                table: "RefundRequests");

            migrationBuilder.DropColumn(
                name: "decided_by_user_id",
                table: "RefundRequests");

            migrationBuilder.DropColumn(
                name: "result_log",
                table: "RefundRequests");
        }
    }
}
