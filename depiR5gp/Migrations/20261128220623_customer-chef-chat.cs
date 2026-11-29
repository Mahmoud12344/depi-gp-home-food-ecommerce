using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class customerchefchat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Messages_conversation_id",
                table: "Messages");

            migrationBuilder.AddColumn<DateTime>(
                name: "delivered_at",
                table: "Messages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "seen_at",
                table: "Messages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "last_message_at",
                table: "Conversations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MessageAttachments",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    message_id = table.Column<int>(type: "int", nullable: false),
                    file_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    stored_file_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    content_type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    is_image = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageAttachments", x => x.id);
                    table.ForeignKey(
                        name: "FK_MessageAttachments_Messages_message_id",
                        column: x => x.message_id,
                        principalTable: "Messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Messages_conversation_id_sender_user_id_seen_at",
                table: "Messages",
                columns: new[] { "conversation_id", "sender_user_id", "seen_at" });

            migrationBuilder.CreateIndex(
                name: "IX_Messages_conversation_id_sent_at",
                table: "Messages",
                columns: new[] { "conversation_id", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "IX_MessageAttachments_message_id",
                table: "MessageAttachments",
                column: "message_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MessageAttachments");

            migrationBuilder.DropIndex(
                name: "IX_Messages_conversation_id_sender_user_id_seen_at",
                table: "Messages");

            migrationBuilder.DropIndex(
                name: "IX_Messages_conversation_id_sent_at",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "delivered_at",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "seen_at",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "last_message_at",
                table: "Conversations");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_conversation_id",
                table: "Messages",
                column: "conversation_id");
        }
    }
}
