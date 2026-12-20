using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LingoHop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserInviteCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "invite_code",
                schema: "lingohop",
                table: "users",
                type: "character varying(22)",
                maxLength: 22,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_users_invite_code",
                schema: "lingohop",
                table: "users",
                column: "invite_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_users_invite_code",
                schema: "lingohop",
                table: "users");

            migrationBuilder.DropColumn(
                name: "invite_code",
                schema: "lingohop",
                table: "users");
        }
    }
}
