using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "plans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Language = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true),
                    StartSceneId = table.Column<Guid>(type: "uuid", nullable: true),
                    lineage_source_blueprint_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lineage_source_author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lineage_license = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CharactersJson = table.Column<string>(type: "jsonb", nullable: false),
                    ItemsJson = table.Column<string>(type: "jsonb", nullable: false),
                    RulesJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EntrySceneId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExitSceneId = table.Column<Guid>(type: "uuid", nullable: true),
                    StartToken = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    MaxActiveSessions = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "scenes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Medium = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Place = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    BlocksJson = table.Column<string>(type: "jsonb", nullable: false),
                    SetupBlocksJson = table.Column<string>(type: "jsonb", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scenes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_scenes_plans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "plans",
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
                    LastActivityAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SnapshotJson = table.Column<string>(type: "jsonb", nullable: false),
                    StateJson = table.Column<string>(type: "jsonb", nullable: false),
                    JournalJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sessions_plans_HuntId",
                        column: x => x.HuntId,
                        principalTable: "plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "connections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FromSceneId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToSceneId = table.Column<Guid>(type: "uuid", nullable: false),
                    Enforced = table.Column<bool>(type: "boolean", nullable: false),
                    UnlockWhenJson = table.Column<string>(type: "jsonb", nullable: true),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_connections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_connections_plans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_connections_scenes_FromSceneId",
                        column: x => x.FromSceneId,
                        principalTable: "scenes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_connections_scenes_ToSceneId",
                        column: x => x.ToSceneId,
                        principalTable: "scenes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "entry_points",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SceneId = table.Column<Guid>(type: "uuid", nullable: false),
                    Token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    HuntId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entry_points", x => x.Id);
                    table.ForeignKey(
                        name: "FK_entry_points_plans_HuntId",
                        column: x => x.HuntId,
                        principalTable: "plans",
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
                name: "IX_connections_FromSceneId",
                table: "connections",
                column: "FromSceneId");

            migrationBuilder.CreateIndex(
                name: "IX_connections_PlanId_FromSceneId_ToSceneId",
                table: "connections",
                columns: new[] { "PlanId", "FromSceneId", "ToSceneId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_connections_ToSceneId",
                table: "connections",
                column: "ToSceneId");

            migrationBuilder.CreateIndex(
                name: "IX_entry_points_HuntId_Code",
                table: "entry_points",
                columns: new[] { "HuntId", "Code" },
                unique: true);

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
                name: "IX_plans_OwnerId",
                table: "plans",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_plans_StartToken",
                table: "plans",
                column: "StartToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_scenes_PlanId",
                table: "scenes",
                column: "PlanId");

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
                name: "connections");

            migrationBuilder.DropTable(
                name: "entry_points");

            migrationBuilder.DropTable(
                name: "session_devices");

            migrationBuilder.DropTable(
                name: "scenes");

            migrationBuilder.DropTable(
                name: "sessions");

            migrationBuilder.DropTable(
                name: "plans");
        }
    }
}
