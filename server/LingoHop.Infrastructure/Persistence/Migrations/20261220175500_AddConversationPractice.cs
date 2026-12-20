using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LingoHop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddConversationPractice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "conversation_sessions",
                schema: "lingohop",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conversation_sessions", x => x.id);
                    table.ForeignKey(
                        name: "FK_conversation_sessions_users_owner_user_id",
                        column: x => x.owner_user_id,
                        principalSchema: "lingohop",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "conversation_participants",
                schema: "lingohop",
                columns: table => new
                {
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    speaker_label = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    joined_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conversation_participants", x => new { x.session_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_conversation_participants_conversation_sessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "lingohop",
                        principalTable: "conversation_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_conversation_participants_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "lingohop",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "transcript_segments",
                schema: "lingohop",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    speaker_label = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    start_ms = table.Column<int>(type: "integer", nullable: false),
                    end_ms = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transcript_segments", x => x.id);
                    table.CheckConstraint("ck_transcript_segments_time_range", "start_ms >= 0 AND end_ms >= start_ms");
                    table.ForeignKey(
                        name: "FK_transcript_segments_conversation_sessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "lingohop",
                        principalTable: "conversation_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_conversation_participants_user_id",
                schema: "lingohop",
                table: "conversation_participants",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_conversation_sessions_owner_user_id",
                schema: "lingohop",
                table: "conversation_sessions",
                column: "owner_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_transcript_segments_session_id_start_ms",
                schema: "lingohop",
                table: "transcript_segments",
                columns: new[] { "session_id", "start_ms" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "conversation_participants",
                schema: "lingohop");

            migrationBuilder.DropTable(
                name: "transcript_segments",
                schema: "lingohop");

            migrationBuilder.DropTable(
                name: "conversation_sessions",
                schema: "lingohop");
        }
    }
}
