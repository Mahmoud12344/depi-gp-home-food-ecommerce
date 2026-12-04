using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class AddSupportTicketWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "assigned_admin_id",
                table: "SupportCases",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "SupportCases",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "other");

            migrationBuilder.AddColumn<DateTime>(
                name: "decided_at",
                table: "SupportCases",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "decided_by_user_id",
                table: "SupportCases",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decision",
                table: "SupportCases",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decision_note",
                table: "SupportCases",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_internal_note",
                table: "CaseMessages",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "SupportCaseStatusHistories",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    support_case_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    changed_by_user_id = table.Column<int>(type: "int", nullable: true),
                    note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    changed_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportCaseStatusHistories", x => x.id);
                    table.ForeignKey(
                        name: "FK_SupportCaseStatusHistories_AppUsers_changed_by_user_id",
                        column: x => x.changed_by_user_id,
                        principalTable: "AppUsers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupportCaseStatusHistories_SupportCases_support_case_id",
                        column: x => x.support_case_id,
                        principalTable: "SupportCases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupportCases_assigned_admin_id",
                table: "SupportCases",
                column: "assigned_admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_SupportCases_decided_by_user_id",
                table: "SupportCases",
                column: "decided_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_SupportCases_status_created_at",
                table: "SupportCases",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportCaseStatusHistories_changed_by_user_id",
                table: "SupportCaseStatusHistories",
                column: "changed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_SupportCaseStatusHistories_support_case_id",
                table: "SupportCaseStatusHistories",
                column: "support_case_id");

            migrationBuilder.AddForeignKey(
                name: "FK_SupportCases_AppUsers_assigned_admin_id",
                table: "SupportCases",
                column: "assigned_admin_id",
                principalTable: "AppUsers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportCases_AppUsers_decided_by_user_id",
                table: "SupportCases",
                column: "decided_by_user_id",
                principalTable: "AppUsers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupportCases_AppUsers_assigned_admin_id",
                table: "SupportCases");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportCases_AppUsers_decided_by_user_id",
                table: "SupportCases");

            migrationBuilder.DropTable(
                name: "SupportCaseStatusHistories");

            migrationBuilder.DropIndex(
                name: "IX_SupportCases_assigned_admin_id",
                table: "SupportCases");

            migrationBuilder.DropIndex(
                name: "IX_SupportCases_decided_by_user_id",
                table: "SupportCases");

            migrationBuilder.DropIndex(
                name: "IX_SupportCases_status_created_at",
                table: "SupportCases");

            migrationBuilder.DropColumn(
                name: "assigned_admin_id",
                table: "SupportCases");

            migrationBuilder.DropColumn(
                name: "category",
                table: "SupportCases");

            migrationBuilder.DropColumn(
                name: "decided_at",
                table: "SupportCases");

            migrationBuilder.DropColumn(
                name: "decided_by_user_id",
                table: "SupportCases");

            migrationBuilder.DropColumn(
                name: "decision",
                table: "SupportCases");

            migrationBuilder.DropColumn(
                name: "decision_note",
                table: "SupportCases");

            migrationBuilder.DropColumn(
                name: "is_internal_note",
                table: "CaseMessages");
        }
    }
}
