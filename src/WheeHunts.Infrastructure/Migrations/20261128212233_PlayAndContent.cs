using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlayAndContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Before this migration, removing a scene from a blueprint only detached it (its key was set to NULL)
            // and left the row behind. Such orphans belong to no blueprint and cannot be reached, so delete them
            // (and any connection that touches them) before the key becomes required. Without this the column
            // change below would give them an all-zero key and break the foreign key.
            migrationBuilder.Sql("""
                DELETE FROM connections
                WHERE "BlueprintId" IS NULL
                   OR "FromSceneId" IN (SELECT "Id" FROM scenes WHERE "BlueprintId" IS NULL)
                   OR "ToSceneId" IN (SELECT "Id" FROM scenes WHERE "BlueprintId" IS NULL);
                DELETE FROM scenes WHERE "BlueprintId" IS NULL;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "BlueprintId",
                table: "scenes",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlocksJson",
                table: "scenes",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]"); // existing rows get an empty layout ("" is not valid jsonb)

            migrationBuilder.AlterColumn<Guid>(
                name: "BlueprintId",
                table: "connections",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CharactersJson",
                table: "blueprints",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "RulesJson",
                table: "blueprints",
                type: "jsonb",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.CreateTable(
                name: "hunts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    BlueprintId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hunts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_hunts_blueprints_BlueprintId",
                        column: x => x.BlueprintId,
                        principalTable: "blueprints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "entry_points",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SceneId = table.Column<Guid>(type: "uuid", nullable: false),
                    Token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    HuntId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entry_points", x => x.Id);
                    table.ForeignKey(
                        name: "FK_entry_points_hunts_HuntId",
                        column: x => x.HuntId,
                        principalTable: "hunts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_entry_points_scenes_SceneId",
                        column: x => x.SceneId,
                        principalTable: "scenes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HuntId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinCode = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SnapshotJson = table.Column<string>(type: "jsonb", nullable: false),
                    StateJson = table.Column<string>(type: "jsonb", nullable: false),
                    JournalJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sessions_hunts_HuntId",
                        column: x => x.HuntId,
                        principalTable: "hunts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "session_devices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CharacterId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    JoinedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_session_devices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_session_devices_sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_entry_points_HuntId",
                table: "entry_points",
                column: "HuntId");

            migrationBuilder.CreateIndex(
                name: "IX_entry_points_SceneId",
                table: "entry_points",
                column: "SceneId");

            migrationBuilder.CreateIndex(
                name: "IX_entry_points_Token",
                table: "entry_points",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hunts_BlueprintId",
                table: "hunts",
                column: "BlueprintId");

            migrationBuilder.CreateIndex(
                name: "IX_hunts_OwnerId",
                table: "hunts",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_session_devices_SessionId",
                table: "session_devices",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_session_devices_TokenHash",
                table: "session_devices",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sessions_HuntId",
                table: "sessions",
                column: "HuntId");

            migrationBuilder.CreateIndex(
                name: "IX_sessions_JoinCode",
                table: "sessions",
                column: "JoinCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sessions_OwnerId",
                table: "sessions",
                column: "OwnerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entry_points");

            migrationBuilder.DropTable(
                name: "session_devices");

            migrationBuilder.DropTable(
                name: "sessions");

            migrationBuilder.DropTable(
                name: "hunts");

            migrationBuilder.DropColumn(
                name: "BlocksJson",
                table: "scenes");

            migrationBuilder.DropColumn(
                name: "CharactersJson",
                table: "blueprints");

            migrationBuilder.DropColumn(
                name: "RulesJson",
                table: "blueprints");

            migrationBuilder.AlterColumn<Guid>(
                name: "BlueprintId",
                table: "scenes",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "BlueprintId",
                table: "connections",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");
        }
    }
}
