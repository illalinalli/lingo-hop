using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LingoHop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFriendships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "friendships",
                schema: "lingohop",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    requester_id = table.Column<Guid>(type: "uuid", nullable: false),
                    addressee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_friendships", x => x.id);
                    table.CheckConstraint("ck_friendships_distinct_users", "requester_id <> addressee_id");
                    table.ForeignKey(
                        name: "FK_friendships_users_addressee_id",
                        column: x => x.addressee_id,
                        principalSchema: "lingohop",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_friendships_users_requester_id",
                        column: x => x.requester_id,
                        principalSchema: "lingohop",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_friendships_addressee_id",
                schema: "lingohop",
                table: "friendships",
                column: "addressee_id");

            migrationBuilder.CreateIndex(
                name: "ix_friendships_requester_id_addressee_id",
                schema: "lingohop",
                table: "friendships",
                columns: new[] { "requester_id", "addressee_id" });

            // One friendship per pair whichever way round it was requested: A→B and B→A share
            // the same (least, greatest) key. EF Core cannot model an expression index, so it is
            // created here; it goes away with the table in Down.
            migrationBuilder.Sql(
                """
                CREATE UNIQUE INDEX ux_friendships_user_pair
                    ON lingohop.friendships (LEAST(requester_id, addressee_id), GREATEST(requester_id, addressee_id));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "friendships",
                schema: "lingohop");
        }
    }
}
