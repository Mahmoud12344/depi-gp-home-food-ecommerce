using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace depiR5gp.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_user_id' AND object_id = OBJECT_ID(N'[Notifications]'))
                    DROP INDEX [IX_Notifications_user_id] ON [Notifications];

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_user_id_is_read_created_at' AND object_id = OBJECT_ID(N'[Notifications]'))
                    CREATE INDEX [IX_Notifications_user_id_is_read_created_at] ON [Notifications] ([user_id], [is_read], [created_at]);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_user_id_is_read_created_at' AND object_id = OBJECT_ID(N'[Notifications]'))
                    DROP INDEX [IX_Notifications_user_id_is_read_created_at] ON [Notifications];

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Notifications_user_id' AND object_id = OBJECT_ID(N'[Notifications]'))
                    CREATE INDEX [IX_Notifications_user_id] ON [Notifications] ([user_id]);
            ");
        }
    }
}
