using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LingoHop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTutor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Learners who were here before the tutor start at the default level.
            migrationBuilder.AddColumn<string>(
                name: "english_level",
                schema: "lingohop",
                table: "users",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "A2");

            migrationBuilder.CreateTable(
                name: "tutor_sessions",
                schema: "lingohop",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    topic = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_turn_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tutor_sessions", x => x.id);
                    table.ForeignKey(
                        name: "FK_tutor_sessions_users_owner_user_id",
                        column: x => x.owner_user_id,
                        principalSchema: "lingohop",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tutor_usage",
                schema: "lingohop",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    seconds = table.Column<int>(type: "integer", nullable: false),
                    input_tokens = table.Column<long>(type: "bigint", nullable: false),
                    output_tokens = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tutor_usage", x => new { x.user_id, x.day });
                    table.ForeignKey(
                        name: "FK_tutor_usage_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "lingohop",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tutor_turns",
                schema: "lingohop",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    speaker = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    was_interrupted = table.Column<bool>(type: "boolean", nullable: false),
                    said_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    corrections = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tutor_turns", x => x.id);
                    table.ForeignKey(
                        name: "FK_tutor_turns_tutor_sessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "lingohop",
                        principalTable: "tutor_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tutor_sessions_owner_user_id_last_turn_at_utc",
                schema: "lingohop",
                table: "tutor_sessions",
                columns: new[] { "owner_user_id", "last_turn_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_tutor_turns_session_id_position",
                schema: "lingohop",
                table: "tutor_turns",
                columns: new[] { "session_id", "position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tutor_usage_day",
                schema: "lingohop",
                table: "tutor_usage",
                column: "day");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tutor_turns",
                schema: "lingohop");

            migrationBuilder.DropTable(
                name: "tutor_usage",
                schema: "lingohop");

            migrationBuilder.DropTable(
                name: "tutor_sessions",
                schema: "lingohop");

            migrationBuilder.DropColumn(
                name: "english_level",
                schema: "lingohop",
                table: "users");
        }
    }
}
